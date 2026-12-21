using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// A node type of the plugin, whose elements are the available controllers or their panels.
    /// The elements of a controller, which cannot be used, are not offered, so its nodes show that the values are missing.
    /// </summary>
    public abstract class NanoleafNodeType : IDisposable
    {
        public const string CATEGORY = "Nanoleaf";
        private const char ELEMENT_ID_SEPARATOR = ':';

        private readonly IPluginNodeType _type;

        protected NanoleafNodeType(PluginNodeTypeBuilder builder)
        {
            _type = InputManager.getInstance().RegisterPluginNodeType(builder.WithCategory(CATEGORY));
        }

        public void Dispose() => _type.Dispose();

        /// <param name="controllers">The available controllers, all with a serial number</param>
        public void SetControllers(IReadOnlyCollection<Controller> controllers)
        {
            _type.SetElements(controllers.SelectMany(CreateElements).ToList());
        }

        /// <summary>
        /// The element of a whole controller. Its ID is the serial number, which does not change.
        /// </summary>
        protected static PluginNodeElement CreateControllerElement(Controller controller)
        {
            return new PluginNodeElement(GetControllerElementID(controller), GetControllerName(controller));
        }

        protected static string GetControllerElementID(Controller controller) => controller.SerialNumber;

        /// <summary>
        /// The ID of the element of a part of a controller, e.g. a panel
        /// </summary>
        protected static string CreateElementID(Controller controller, int partID) => $"{controller.SerialNumber}{ELEMENT_ID_SEPARATOR}{partID}";

        protected static string GetControllerName(Controller controller) => $"{controller.Name} ({controller.SerialNumber})";

        protected abstract IEnumerable<PluginNodeElement> CreateElements(Controller controller);
    }
}
