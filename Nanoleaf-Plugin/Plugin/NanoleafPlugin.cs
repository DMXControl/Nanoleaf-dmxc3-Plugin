using LumosLIB.Kernel.Log;
using LumosLIB.Tools;
using LumosProtobuf.Resource;
using Microsoft.Extensions.Logging;
using Nanoleaf_Plugin.Plugin.Logging;
using Nanoleaf_Plugin.Plugin.MainSwitch;
using Nanoleaf_Plugin.Plugin.NodeTypes;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.HAL.Handler;
using org.dmxc.lumos.Kernel.MainSwitch;
using org.dmxc.lumos.Kernel.Plugin;
using org.dmxc.lumos.Kernel.Project;
using org.dmxc.lumos.Kernel.Resource;
using org.dmxc.lumos.Kernel.Settings;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading.Tasks;
using T = LumosLIB.Tools.I18n.DummyT;

namespace Nanoleaf_Plugin
{
    public class NanoleafPlugin : KernelPluginBase, IResourceProvider
    {
        internal static readonly ILumosLog Log = LumosLogger.getInstance(nameof(NanoleafPlugin));
        private static List<Controller> clients = new List<Controller>();

        private const string SETTINGS_CATEGORY_ID = "Settings:Nanoleaf";

        internal const string NANOLEAF_DISCOVER = "NANOLEAF.DISCOVER";
        internal const string NANOLEAF_AUTOREQUEST_TOKEN = "NANOLEAF.AUTOREQUEST_TOKEN";
        internal const string NANOLEAF_AUTOCONNECT = "NANOLEAF.AUTOCONNECT";
        internal const string NANOLEAF_REFRESH_RATE = "NANOLEAF.REFRESH_RATE";

        internal const string NANOLEAF_DISCOVER_STATE = "NANOLEAF.DISCOVER_STATE";
        internal const string NANOLEAF_DISCOVERED_CONTROLLERS = "NANOLEAF.DISCOVERED_CONTROLLERS";
        internal const string NANOLEAF_CONTROLLERS = "NANOLEAF.CONTROLLERS";

        internal const string NANOLEAF_REQUEST_TOKEN = "NANOLEAF.REQUEST_TOKEN";
        internal const string NANOLEAF_ADD_CONTROLLER = "NANOLEAF.ADD_CONTROLLER";
        internal const string NANOLEAF_REMOVE_CONTROLLER = "NANOLEAF.REMOVE_CONTROLLER";

        private bool isDisposed = false;
        private bool isStarted = false;

        private readonly object _nodeTypesSync = new object();
        private readonly List<NanoleafNodeType> _nodeTypes = new List<NanoleafNodeType>();

        public static event EventHandler ControllerAdded;

        internal static bool Discover = true, AutoConnect = true, AutoRequestToken = true;

        private static int refreshRate = 44;
        internal static int RefreshRate
        {
            get => refreshRate;
            set
            {
                refreshRate = value;
                clients.ForEach(c => c.RefreshRate = value);
            }
        }

        private static string discoverState = "Stopped";
        public static string DiscoverState
        {
            get { return discoverState; }
            internal set
            {
                discoverState = value;
                sm?.SetKernelSetting(ESettingsType.APPLICATION, NANOLEAF_DISCOVER_STATE, value);
            }
        }

        private static SettingsManager sm;
        internal static Controller getClient(string serialNumber)
        {
            if (serialNumber == null)
                return null;
            return clients?.FirstOrDefault(c => serialNumber.Equals(c.SerialNumber));
        }

        internal static IReadOnlyCollection<Panel> getAllPanels(EDeviceType deviceType)
        {
            List<Panel> panels = new List<Panel>();
            foreach (var controller in clients.Where(c => c.DeviceType == deviceType || deviceType == EDeviceType.UNKNOWN))
                panels.AddRange(controller.Panels);
            return panels.AsReadOnly();
        }
        internal static Controller getControllerFromPanel(int id)
        {
            return clients?.FirstOrDefault(c => c.Panels.Any(p => p.ID.Equals(id)));
        }
        internal static IReadOnlyCollection<Controller> getControllers()
        {
            return clients.AsReadOnly();
        }
        public NanoleafPlugin() : base("{25a96576-fda7-4297-bc59-6c4f2256ab6e}", "Nanoleaf-Plugin")
        {
            //Special LoggerWrapper is needed because Lumos uses the LumosLog class for logging, the NanoleafAPI uses MEL. 
            Tools.LoggerFactory = new LoggerFactory();
            Tools.LoggerFactory.AddProvider(new LumosLogWrapperProvider(nameof(NanoleafPlugin)));

            Communication.DeviceDiscovered += Communication_DeviceDiscovered;
        }

        private void Communication_DeviceDiscovered(object sender, DiscoveredEventArgs e)
        {
            Log.Info($"Device Discovered: {e.DiscoveredDevice.ToString()}");
            string ip = e.DiscoveredDevice.IP;
            string port = e.DiscoveredDevice.Port;
            if (string.Equals("6517", port))
            {
                Log?.Info($"Port is: {port}, falback to 16021");
                port = "16021";
            }
            string json = JsonSerializer.Serialize(Communication.DiscoveredDevices);
            sm.SetKernelSetting(ESettingsType.APPLICATION, NANOLEAF_DISCOVERED_CONTROLLERS, json);
            _ = addControllerAsync(Controller.CreateFromIPPort(ip, port));
        }
        private async Task addControllerAsync(Controller controller, bool setSettings = true)
        {
            try
            {
                var connectedController = clients.FirstOrDefault(c => c.IP.Equals(controller.IP));
                if (connectedController is not null)
                {
                    if (Tools.IsTokenValid(connectedController.Auth_token) || !Tools.IsTokenValid(controller.Auth_token))
                    {
                        Log.Info(string.Format("Controller already Connected! IP: {0}", controller.IP));
                        controller.Dispose();
                        return;
                    }

                    Log.Info(string.Format("Replace the Controller without Token by the one with Token. IP: {0}", controller.IP));
                    DetachController(connectedController);
                }
                if (!(controller.IsInitializing || controller.IsInitialized))
                    await controller.Initialize();
                controller.AuthTokenReceived += Controller_AuthTokenReceived;
                controller.UpdatedInfos += Controller_UpdatedInfos;
                controller.PanelLayoutChanged += Controller_PanelLayoutChanged;
                controller.ReachableChanged += Controller_ReachableChanged;
                clients.Add(controller);
                ControllerAdded?.Invoke(this, EventArgs.Empty);
                if (NanoleafMainSwitch.getInstance().Enabled)
                    _ = Task.Run(async () =>
                    {
                        for (int i = 0; i < 100; i++)
                            if (!controller.IsInitialized)
                                await Task.Delay(5000);
                        controller?.StartStreaming();
                    });

                if (setSettings)
                    saveClients();

                await Task.Delay(100);
                Log.Info($"Controller Added: {controller.ToString()}");
                UpdateElements();
            }
            catch (Exception e)
            {
                Log.Warn(string.Empty, e);
            }
        }

        private async Task removeControllerAsync(Controller controller)
        {
            try
            {
                if (controller == null)
                    return;

                var controllerVita = controller.ToString();

                await Communication.DeleteUser(controller.IP, controller.Port, controller.Auth_token);

                DetachController(controller);
                UpdateElements();

                saveClients();
                sm.SetKernelSetting(ESettingsType.APPLICATION, NANOLEAF_REMOVE_CONTROLLER, "");

                await Task.Delay(100);
                Log.Info("Controller removed: {0}", controllerVita);
            }
            catch (Exception e)
            {
                Log.Warn(string.Empty, e);
            }
        }


        /// <summary>
        /// Removes the controller from the connected ones and stops it
        /// </summary>
        private void DetachController(Controller controller)
        {
            controller.AuthTokenReceived -= Controller_AuthTokenReceived;
            controller.UpdatedInfos -= Controller_UpdatedInfos;
            controller.PanelLayoutChanged -= Controller_PanelLayoutChanged;
            controller.ReachableChanged -= Controller_ReachableChanged;
            controller.Dispose();
            clients.Remove(controller);
        }

        private static void saveClients()
        {
            string json = JsonSerializer.Serialize(clients.Where(c => Tools.IsTokenValid(c.Auth_token) && c.DeviceType != EDeviceType.UNKNOWN));
            sm.SetKernelSetting(ESettingsType.APPLICATION, NANOLEAF_CONTROLLERS, json);
        }

        private void Controller_PanelLayoutChanged(object sender, EventArgs e)
        {
            saveClients();
            UpdateElements();
        }

        private void Controller_UpdatedInfos(object sender, EventArgs e)
        {
            saveClients();
            UpdateElements();
        }

        private void Controller_AuthTokenReceived(object sender, EventArgs e)
        {
            saveClients();
            UpdateElements();
        }

        /// <summary>
        /// Connects the saved controllers, which are not connected yet
        /// </summary>
        private void ConnectSavedControllers()
        {
            string jsonControllers = sm.GetKernelSetting<string>(ESettingsType.APPLICATION, NANOLEAF_CONTROLLERS);
            if (string.IsNullOrWhiteSpace(jsonControllers))
                return;

            var savedControllers = JsonSerializer.Deserialize<IReadOnlyList<Controller>>(jsonControllers);
            foreach (var controller in savedControllers ?? Array.Empty<Controller>())
                _ = addControllerAsync(controller, false);
        }

        private void Controller_ReachableChanged(object sender, EventArgs e)
        {
            UpdateElements();
        }

        private void UpdateElements()
        {
            lock (_nodeTypesSync)
            {
                var availableControllers = clients.ToArray().Where(IsAvailable).ToList();
                _nodeTypes.ForEach(nodeType => nodeType.SetControllers(availableControllers));
            }
        }

        /// <summary>
        /// The controller can be used: it has given a token, which it accepts, and has sent its serial number
        /// </summary>
        private static bool IsAvailable(Controller controller)
        {
            return controller.IsInitialized && controller.Reachable && Tools.IsTokenValid(controller.Auth_token) && !string.IsNullOrEmpty(controller.SerialNumber);
        }

        protected override void initializePlugin()
        {
            Log.Info("Initialize");
            sm = SettingsManager.getInstance();
            ResourceManager.getInstance().registerResourceProvider(this);
            HandlerFactory.getInstance().registerHandlerNode<NanoleafHandlerNode>("nanoleaf");
            HandlerFactory.getInstance().registerHandlerNode<NanoleafControllerHandlerNode>("nanoleaf-controller");
            DeviceManager.getInstance().registerDeviceFactory(new NanoleafDeviceFactory());

            NanoleafMainSwitch.getInstance().EnabledChanged += NanoleafMainSwitch_EnabledChanged;
            MainSwitchManager.getInstance().RegisterMainSwitch(NanoleafMainSwitch.getInstance());
            Log.Info("Version: {0}, NanolaefAPI Version: {1}", Assembly.GetExecutingAssembly().GetName().Version, Assembly.GetAssembly(typeof(Communication)).GetName().Version);
        }

        private void NanoleafMainSwitch_EnabledChanged(object sender, EventArgs e)
        {
            if (NanoleafMainSwitch.getInstance().Enabled)
            {
                clients.ForEach(client =>
                {
                    _ = client.StartStreaming();
                });
            }
            else
            {
                clients.ForEach(client =>
                {
                    _ = client.StopStreaming();
                });
            }
        }

        protected override void shutdownPlugin()
        {
            Communication.StopDiscoverySSDPTask();
            Communication.StopDiscoverymDNSTask();
            clients.ForEach(c => c.SelfDestruction());

            try
            {
                Communication.StopEventListener();
            }
            catch (Exception)
            {
                //Needed to prevent exception when stopping the Nanoleaf plugin
            }
            clients.Clear();
            lock (_nodeTypesSync)
            {
                _nodeTypes.ForEach(nodeType => nodeType.Dispose());
                _nodeTypes.Clear();
            }

            Log.Info("Shutdown");
            isStarted = false;
        }

        protected override void startupPlugin()
        {
            Log.Info("Start");
            try
            {
                registerSettings();
                sm.SettingChanged += SettingChanged;
                lock (_nodeTypesSync)
                {
                    _nodeTypes.Add(new ControllerNodeType(this));
                    _nodeTypes.Add(new GestureNodeType(this));
                    _nodeTypes.Add(new PanelNodeType(this));
                }

                Discover = sm.GetKernelSetting<bool>(ESettingsType.APPLICATION, NANOLEAF_DISCOVER);
                AutoRequestToken = sm.GetKernelSetting<bool>(ESettingsType.APPLICATION, NANOLEAF_AUTOREQUEST_TOKEN);
                AutoConnect = sm.GetKernelSetting<bool>(ESettingsType.APPLICATION, NANOLEAF_AUTOCONNECT);
                RefreshRate = sm.GetKernelSetting<int>(ESettingsType.APPLICATION, NANOLEAF_REFRESH_RATE);

                if (AutoConnect)
                    ConnectSavedControllers();


                Communication.RegisterIPAddress(IPAddress.Any);// KernelNetManager.getInstance().IPAddresses.Select(s=> IPAddress.Parse(s)).ToArray();
                if (Discover)
                {
                    try
                    {
                        Communication.StartDiscoverymDNSTask();
                        Communication.StartDiscoverySSDPTask();
                    }
                    catch (Exception e)
                    {
                        Log.ErrorOrDebug(e);
                    }
                }

                Communication.StartEventListener();
            }
            catch (Exception e)
            {
                Log.Error(string.Empty, e);
            }
            isStarted = true;
        }

        private void SettingChanged(object sender, SettingChangedEventArgs args)
        {
            string ip = null;
            Controller controller;
            switch (args.SettingsPath)
            {
                case NANOLEAF_DISCOVER:
                    Discover = (bool)args.NewValue;
                    try
                    {
                        if (Discover)
                        {
                            Communication.StartDiscoverymDNSTask();
                            Communication.StartDiscoverySSDPTask();
                        }
                        else
                        {
                            Communication.StartDiscoverySSDPTask();
                            Communication.StopDiscoverymDNSTask();
                        }
                    }
                    catch (Exception e)
                    {
                        Log.ErrorOrDebug(e);
                    }
                    break;

                case NANOLEAF_AUTOREQUEST_TOKEN:
                    AutoRequestToken = (bool)args.NewValue;
                    break;
                case NANOLEAF_AUTOCONNECT:
                    AutoConnect = (bool)args.NewValue;
                    if (AutoConnect)
                        ConnectSavedControllers();
                    break;

                case NANOLEAF_REFRESH_RATE:
                    RefreshRate = (int)args.NewValue;
                    break;

                case NANOLEAF_REQUEST_TOKEN:
                    ip = (string)args.NewValue;
                    if (string.IsNullOrWhiteSpace(ip))
                        break;
                    controller = clients.FirstOrDefault(c => ip.Equals(c.IP));
                    if (controller != null)
                        controller.RequestToken();
                    break;

                case NANOLEAF_ADD_CONTROLLER:
                    string jsonController = (string)args.NewValue;
                    if (string.IsNullOrWhiteSpace(jsonController))
                        break;
                    Controller objController = JsonSerializer.Deserialize<Controller>(jsonController);
                    _ = addControllerAsync(objController);
                    break;
                case NANOLEAF_REMOVE_CONTROLLER:
                    ip = (string)args.NewValue;
                    if (string.IsNullOrWhiteSpace(ip))
                        break;
                    controller = clients.FirstOrDefault(c => ip.Equals(c.IP));

                    if (controller == null)
                    {
                        Log.Info(string.Format("Controller with IP {0} could not be found", ip));
                        return;
                    }

                    _ = removeControllerAsync(controller);
                    break;
            }
        }

        protected override void DisposePlugin(bool disposing)
        {
            clients.ForEach(c =>
            {
                c.AuthTokenReceived -= Controller_AuthTokenReceived;
                c.UpdatedInfos -= Controller_UpdatedInfos;
                c.PanelLayoutChanged -= Controller_PanelLayoutChanged;
                c.ReachableChanged -= Controller_ReachableChanged;
                c.SelfDestruction();
            });
            base.DisposePlugin(disposing);
            isDisposed = true;
        }

        private void registerSettings()
        {
            if (!sm.RegisteredKernelSettings.Any(s => s.Path.Equals(NANOLEAF_DISCOVER)))
            {
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Discover"), NANOLEAF_DISCOVER, String.Empty,
                    options: ESettingsOptions.AutoFlush), Discover);
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Autorequest Token"), NANOLEAF_AUTOREQUEST_TOKEN, String.Empty,
                    options: ESettingsOptions.AutoFlush), AutoRequestToken);
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Autoconnect"), NANOLEAF_AUTOCONNECT, String.Empty,
                    options: ESettingsOptions.AutoFlush), AutoConnect);
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Refresh Rate"), NANOLEAF_REFRESH_RATE, String.Empty,
                    options: ESettingsOptions.AutoFlush), RefreshRate);

                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Discover State"), NANOLEAF_DISCOVER_STATE, String.Empty), DiscoverState);
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Discovered Controllers"), NANOLEAF_DISCOVERED_CONTROLLERS, String.Empty), string.Empty);
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Controllers"), NANOLEAF_CONTROLLERS, String.Empty,
                    options: ESettingsOptions.AutoFlush), string.Empty);

                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Request Token"), NANOLEAF_REQUEST_TOKEN, String.Empty), string.Empty);
                sm.RegisterKernelSetting(new SettingsMetadata(ESettingsRegisterType.APPLICATION, SETTINGS_CATEGORY_ID, T._("Add Controller"), NANOLEAF_ADD_CONTROLLER, String.Empty), string.Empty);
            }
        }


        public bool existsResource(EResourceDataType type, string name)
        {
            if (type == EResourceDataType.DeviceImage)
            {
                if (name.Equals("Canvas")
                    || name.Equals("LightPanles")
                    || name.Equals("Shapes")
                    || name.Equals("Shapes-Black")
                    || name.Equals("Elements")
                    || name.Equals("Lines")
                    || name.Equals("Essentials"))
                    return true;
            }
            return false;
        }

        IReadOnlyList<LumosDataMetadata> IResourceProvider.allResources(EResourceDataType type)
        {
            if (type == EResourceDataType.DeviceImage)
            {
                List<LumosDataMetadata> ret = new List<LumosDataMetadata>()
                {
                    new LumosDataMetadata("Canvas"),
                    new LumosDataMetadata("LightPanles"),
                    new LumosDataMetadata("Shapes"),
                    new LumosDataMetadata("Shapes-Black"),
                    new LumosDataMetadata("Elements"),
                    new LumosDataMetadata("Lines"),
                    new LumosDataMetadata("Essentials"),
                };
                return ret.AsReadOnly();
            }

            return null;
        }

        [SupportedOSPlatform("windows")]
        public Stream loadResource(EResourceDataType type, string name)
        {
            if (type == EResourceDataType.DeviceImage)
            {
                if (name.Equals("Canvas"))
                    return toByteArray(Properties.Resources.NanoleafCanvas);

                else if (name.Equals("LightPanles"))
                    return toByteArray(Properties.Resources.NanoleafLightPanles);

                else if (name.Equals("Shapes"))
                    return toByteArray(Properties.Resources.NanoleafShapes);
                else if (name.Equals("Shapes-Black"))
                    return toByteArray(Properties.Resources.NanoleafShapesBlack);

                else if (name.Equals("Elements"))
                    return toByteArray(Properties.Resources.NanoleafElements);

                else if (name.Equals("Lines"))
                    return toByteArray(Properties.Resources.NanoleafLines);

                else if (name.Equals("Essentials"))
                    return toByteArray(Properties.Resources.NanoleafEssentials);
            }

            return null;
        }

        [SupportedOSPlatform("windows")]
        private Stream toByteArray(Bitmap i)
        {
            var m = new System.IO.MemoryStream();
            if (i != null)
            {
                i.Save(m, ImageFormat.Png);
                m.Position = 0;
                return m;
            }
            return null;
        }
    }
}
