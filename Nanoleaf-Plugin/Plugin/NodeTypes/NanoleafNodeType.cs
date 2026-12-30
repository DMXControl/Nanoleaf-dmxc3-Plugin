using LumosLIB.Tools;
using Nanoleaf_Plugin.Plugin.MainSwitch;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2;
using org.dmxc.lumos.Kernel.Input.v2.Nodes;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// A node type of the plugin, whose elements are the available controllers or their panels. For panels the user selects the controller (container) first.
    /// The elements of a controller, which cannot be used, are not offered, so its nodes show that the values are missing.
    /// While the main switch is off, the outputs keep their values and the inputs are only kept. When it is switched on, the outputs get the current values
    /// and the controllers the kept input values. The input values are written one after another, each with the latest values of all ports.
    /// The legacy mappings contain the serial number and the panels, so they are added for each available controller and its old nodes are converted then.
    /// </summary>
    public abstract class NanoleafNodeType : IDisposable
    {
        public const string CATEGORY = "Nanoleaf";
        private const char ELEMENT_ID_SEPARATOR = ':';

        /// <summary>
        /// Converts the input source (IsSink false) or sink with the old ID into the port of the element
        /// </summary>
        protected readonly record struct LegacyMapping(string OldID, bool IsSink, string ElementID, string PortID);

        private readonly NodeTypeBuilder _builder;
        private readonly IPluginNodeType _type;
        private readonly HashSet<(string OldID, bool IsSink)> _mappedLegacyIDs = new HashSet<(string, bool)>();
        private readonly object _controllersSync = new object();
        private readonly object _applySync = new object();
        private readonly ConcurrentDictionary<(string ElementID, string PortID), object> _inputValues = new ConcurrentDictionary<(string, string), object>();
        private readonly ConcurrentDictionary<(string ElementID, string PortID), long> _beatCounts = new ConcurrentDictionary<(string, string), long>();
        private volatile IReadOnlyList<Controller> _controllers = Array.Empty<Controller>();
        private HashSet<string> _offeredElementIDs = new HashSet<string>();

        protected NanoleafNodeType(NodeTypeBuilder builder)
        {
            _builder = builder.WithCategory(CATEGORY);
            _type = InputManager.getInstance().RegisterPluginNodeType(_builder);
            _type.InputChanged += Type_InputChanged;
            NanoleafMainSwitch.getInstance().EnabledChanged += MainSwitch_EnabledChanged;
            Communication.StaticOnStateEvent += Communication_StaticOnStateEvent;
            Communication.StaticOnEffectEvent += Communication_StaticOnEffectEvent;
            Communication.StaticOnLayoutEvent += Communication_StaticOnLayoutEvent;
            Communication.StaticOnTouchEvent += Communication_StaticOnTouchEvent;
            Communication.StaticOnGestureEvent += Communication_StaticOnGestureEvent;
        }

        public void Dispose()
        {
            Communication.StaticOnStateEvent -= Communication_StaticOnStateEvent;
            Communication.StaticOnEffectEvent -= Communication_StaticOnEffectEvent;
            Communication.StaticOnLayoutEvent -= Communication_StaticOnLayoutEvent;
            Communication.StaticOnTouchEvent -= Communication_StaticOnTouchEvent;
            Communication.StaticOnGestureEvent -= Communication_StaticOnGestureEvent;
            NanoleafMainSwitch.getInstance().EnabledChanged -= MainSwitch_EnabledChanged;
            _type.InputChanged -= Type_InputChanged;
            _type.Dispose();
        }

        /// <summary>
        /// Offers the elements of the controllers. A controller, which is new or has new elements, is synchronized,
        /// because it can be available before its panels are known.
        /// </summary>
        /// <param name="controllers">The available controllers, all with a serial number</param>
        public void SetControllers(IReadOnlyCollection<Controller> controllers)
        {
            lock (_controllersSync)
            {
                var elements = controllers.SelectMany(CreateElements).ToList();
                var changedSerialNumbers = elements.Where(element => !_offeredElementIDs.Contains(element.ID))
                    .Select(element => GetSerialNumber(element.ID))
                    .ToHashSet();
                var changedControllers = controllers.Where(controller => !_controllers.Contains(controller) || changedSerialNumbers.Contains(controller.SerialNumber))
                    .ToList();
                _controllers = controllers.ToList();
                _offeredElementIDs = elements.Select(element => element.ID).ToHashSet();
                OfferElements(controllers, elements);
                AddLegacyMappings(controllers);
                if (IsMainSwitchOn)
                    changedControllers.ForEach(SynchronizeController);
            }
        }

        private void OfferElements(IReadOnlyCollection<Controller> controllers, IReadOnlyCollection<NodeElement> elements)
        {
            // Before the elements, which are only offered in a known container. A controller without elements could be selected, but has nothing to offer.
            if (_builder.HasContainer)
            {
                var usedContainerIDs = elements.Select(element => element.ContainerID).ToHashSet();
                _type.SetContainers(controllers.Select(CreateContainer).Where(container => usedContainerIDs.Contains(container.ID)));
            }

            _type.SetElements(elements);
        }

        private static bool IsMainSwitchOn => NanoleafMainSwitch.getInstance().Enabled;

        /// <summary>
        /// The element of a whole controller. Its ID is the serial number, which does not change.
        /// </summary>
        protected static NodeElement CreateControllerElement(Controller controller)
        {
            return new NodeElement(GetControllerElementID(controller), GetControllerName(controller));
        }

        protected static string GetControllerElementID(Controller controller) => controller.SerialNumber;

        /// <summary>
        /// The controller as container of its parts, e.g. its panels
        /// </summary>
        private static NodeElementContainer CreateContainer(Controller controller) => new NodeElementContainer(GetContainerID(controller), GetControllerName(controller));

        protected static string GetContainerID(Controller controller) => controller.SerialNumber;

        /// <summary>
        /// The ID of the element of a part of a controller, e.g. a panel
        /// </summary>
        protected static string CreateElementID(Controller controller, int partID) => $"{controller.SerialNumber}{ELEMENT_ID_SEPARATOR}{partID}";

        /// <returns>The ID of the part of the element, which <see cref="CreateElementID"/> has created</returns>
        protected static int GetPartID(string elementID) => int.Parse(elementID.Split(ELEMENT_ID_SEPARATOR)[1]);

        protected static string GetControllerName(Controller controller) => $"{controller.Name} ({controller.SerialNumber})";

        protected abstract IEnumerable<NodeElement> CreateElements(Controller controller);

        /// <summary>
        /// The mappings of the input sources and sinks of older projects, which belong to the controller and its current panels
        /// </summary>
        protected abstract IEnumerable<LegacyMapping> CreateLegacyMappings(Controller controller);

        /// <summary>
        /// The ID of an input source or sink of older projects
        /// </summary>
        protected static string CreateLegacyID(Controller controller, string partID) => $"Nanoleaf-{controller.SerialNumber}-{partID}";

        /// <summary>
        /// Sets the outputs to the current values of the controller, e.g. when it is available again
        /// </summary>
        protected virtual void SetCurrentValues(Controller controller)
        {
        }

        /// <summary>
        /// Writes the value of the input of the element into the controller. Called for each change and for the kept values.
        /// </summary>
        protected virtual void ApplyInput(Controller controller, string elementID, string portID)
        {
        }

        protected virtual void OnStateEvent(Controller controller, StateEvents stateEvents)
        {
        }

        protected virtual void OnEffectEvent(Controller controller, EffectEvents effectEvents)
        {
        }

        protected virtual void OnLayoutEvent(Controller controller, LayoutEvents layoutEvents)
        {
        }

        protected virtual void OnTouchEvent(Controller controller, TouchEvent touchEvent)
        {
        }

        protected virtual void OnGestureEvent(Controller controller, GestureEvents gestureEvents)
        {
        }

        protected void SetOutputValue(string elementID, string portID, object value) => _type.SetOutputValue(elementID, portID, value);

        /// <summary>
        /// Counts the beat of the output up, so the nodes see each beat
        /// </summary>
        protected void SetNextBeat(string elementID, string portID)
        {
            var beat = _beatCounts.AddOrUpdate((elementID, portID), 1, (key, count) => count + 1);
            SetOutputValue(elementID, portID, (ulong)beat);
        }

        protected bool TryGetInput(string elementID, string portID, out object value) => _inputValues.TryGetValue((elementID, portID), out value);

        private void AddLegacyMappings(IEnumerable<Controller> controllers)
        {
            var newMappings = controllers.SelectMany(CreateLegacyMappings).Where(mapping => _mappedLegacyIDs.Add((mapping.OldID, mapping.IsSink))).ToList();
            if (newMappings.Count == 0)
                return;

            newMappings.ForEach(mapping => _builder.AddLegacyMapping(mapping.OldID, mapping.IsSink, mapping.ElementID, mapping.PortID));
            _type.UpdateDescription(_builder);
        }

        private static string GetSerialNumber(string elementID) => elementID.Split(ELEMENT_ID_SEPARATOR)[0];

        private Controller FindController(Func<Controller, bool> predicate) => _controllers.FirstOrDefault(predicate);

        private void SynchronizeController(Controller controller)
        {
            HandleSafely(() => SetCurrentValues(controller));
            var serialNumber = controller.SerialNumber;
            foreach (var (elementID, portID) in _inputValues.Keys.Where(key => GetSerialNumber(key.ElementID) == serialNumber))
                ApplyInputSafely(controller, elementID, portID);
        }

        private void MainSwitch_EnabledChanged(object sender, EventArgs args)
        {
            if (!IsMainSwitchOn)
                return;

            lock (_controllersSync)
            {
                foreach (var controller in _controllers)
                    SynchronizeController(controller);
            }
        }

        private void Type_InputChanged(object sender, PluginNodeInputEventArgs args)
        {
            _inputValues[(args.ElementID, args.PortID)] = args.Value;
            var serialNumber = GetSerialNumber(args.ElementID);
            if (IsMainSwitchOn && (FindController(controller => controller.SerialNumber == serialNumber) is { } controller))
                ApplyInputSafely(controller, args.ElementID, args.PortID);
        }

        private void Communication_StaticOnStateEvent(object sender, StateEventArgs args)
        {
            HandleEvent(args.IP, controller => OnStateEvent(controller, args.StateEvents));
        }

        private void Communication_StaticOnEffectEvent(object sender, EffectEventArgs args)
        {
            HandleEvent(args.IP, controller => OnEffectEvent(controller, args.EffectEvents));
        }

        private void Communication_StaticOnLayoutEvent(object sender, LayoutEventArgs args)
        {
            HandleEvent(args.IP, controller => OnLayoutEvent(controller, args.LayoutEvents));
        }

        private void Communication_StaticOnTouchEvent(object sender, TouchEventArgs args)
        {
            HandleEvent(args.IP, controller => OnTouchEvent(controller, args.TouchEvent));
        }

        private void Communication_StaticOnGestureEvent(object sender, GestureEventArgs args)
        {
            HandleEvent(args.IP, controller => OnGestureEvent(controller, args.GestureEvents));
        }

        /// <summary>
        /// Passes the event of the controller with the IP to the type, while the main switch is on
        /// </summary>
        private void HandleEvent(string ip, Action<Controller> handleEvent)
        {
            if (IsMainSwitchOn && (FindController(controller => controller.IP == ip) is { } controller))
                HandleSafely(() => handleEvent(controller));
        }

        private void ApplyInputSafely(Controller controller, string elementID, string portID)
        {
            lock (_applySync)
                HandleSafely(() => ApplyInput(controller, elementID, portID));
        }

        private static void HandleSafely(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                NanoleafPlugin.Log.ErrorOrDebug(ex);
            }
        }
    }
}
