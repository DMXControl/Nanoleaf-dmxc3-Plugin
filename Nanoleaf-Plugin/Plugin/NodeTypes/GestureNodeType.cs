using LumosLIB.Kernel.Plugin;
using LumosProtobuf.Input;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System.Collections.Generic;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// The node type "Nanoleaf Gestures" with the gestures on the panels of a controller. Each gesture is a beat.
    /// </summary>
    public sealed class GestureNodeType : NanoleafNodeType
    {
        public const string TYPE_ID = "Gestures";
        public const string SINGLE_TAP_PORT_ID = "SingleTap";
        public const string DOUBLE_TAP_PORT_ID = "DoubleTap";
        public const string SWIPE_UP_PORT_ID = "SwipeUp";
        public const string SWIPE_DOWN_PORT_ID = "SwipeDown";
        public const string SWIPE_LEFT_PORT_ID = "SwipeLeft";
        public const string SWIPE_RIGHT_PORT_ID = "SwipeRight";
        public const string TOUCHED_PANELS_PORT_ID = "TouchedPanels";

        public GestureNodeType(IPlugin plugin) : base(CreateBuilder(plugin))
        {
        }

        protected override IEnumerable<PluginNodeElement> CreateElements(Controller controller)
        {
            return new[] { CreateControllerElement(controller) };
        }

        private static PluginNodeTypeBuilder CreateBuilder(IPlugin plugin)
        {
            return PluginNodeTypeBuilder.Create(plugin, TYPE_ID, "Nanoleaf Gestures")
                .WithDescription("The gestures on the panels of a Nanoleaf controller")
                .AddOutput(SINGLE_TAP_PORT_ID, "Single Tap", EWellKnownInputType.Beat)
                .AddOutput(DOUBLE_TAP_PORT_ID, "Double Tap", EWellKnownInputType.Beat)
                .AddOutput(SWIPE_UP_PORT_ID, "Swipe Up", EWellKnownInputType.Beat)
                .AddOutput(SWIPE_DOWN_PORT_ID, "Swipe Down", EWellKnownInputType.Beat)
                .AddOutput(SWIPE_LEFT_PORT_ID, "Swipe Left", EWellKnownInputType.Beat)
                .AddOutput(SWIPE_RIGHT_PORT_ID, "Swipe Right", EWellKnownInputType.Beat)
                .AddOutput(TOUCHED_PANELS_PORT_ID, "Touched Panels", EWellKnownInputType.Numeric, 0.0);
        }
    }
}
