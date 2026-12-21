using LumosLIB.Kernel.Plugin;
using LumosProtobuf.Input;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System.Collections.Generic;
using System.Linq;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// The node type "Nanoleaf Panel" with the position, the touches and the color of a panel.
    /// Hover and Hold are on while they last, the other touches are beats.
    /// </summary>
    public sealed class PanelNodeType : NanoleafNodeType
    {
        public const string TYPE_ID = "Panel";
        public const string X_PORT_ID = "X";
        public const string Y_PORT_ID = "Y";
        public const string ORIENTATION_PORT_ID = "Orientation";
        public const string HOVER_PORT_ID = "Hover";
        public const string HOLD_PORT_ID = "Hold";
        public const string DOWN_PORT_ID = "Down";
        public const string UP_PORT_ID = "Up";
        public const string SWIPE_PORT_ID = "Swipe";
        public const string COLOR_PORT_ID = "Color";

        public PanelNodeType(IPlugin plugin) : base(CreateBuilder(plugin))
        {
        }

        protected override IEnumerable<PluginNodeElement> CreateElements(Controller controller)
        {
            var controllerName = GetControllerName(controller);
            return controller.Panels.OrderBy(panel => panel.ID)
                .Select(panel => new PluginNodeElement(CreateElementID(controller, panel.ID), $"{controllerName} Panel {panel.ID}"));
        }

        private static PluginNodeTypeBuilder CreateBuilder(IPlugin plugin)
        {
            return PluginNodeTypeBuilder.Create(plugin, TYPE_ID, "Nanoleaf Panel")
                .WithDescription("A panel of a Nanoleaf controller")
                .AddOutput(X_PORT_ID, "X", EWellKnownInputType.Numeric, 0.0, 50000.0)
                .AddOutput(Y_PORT_ID, "Y", EWellKnownInputType.Numeric, 0.0, 50000.0)
                .AddOutput(ORIENTATION_PORT_ID, "Orientation", EWellKnownInputType.Numeric, 0.0, 360.0)
                .AddOutput(HOVER_PORT_ID, "Hover", EWellKnownInputType.Bool)
                .AddOutput(HOLD_PORT_ID, "Hold", EWellKnownInputType.Bool)
                .AddOutput(DOWN_PORT_ID, "Down", EWellKnownInputType.Beat)
                .AddOutput(UP_PORT_ID, "Up", EWellKnownInputType.Beat)
                .AddOutput(SWIPE_PORT_ID, "Swipe", EWellKnownInputType.Beat)
                .AddInput(COLOR_PORT_ID, "Color", EWellKnownInputType.Color);
        }
    }
}
