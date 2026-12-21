using LumosLIB.Kernel.Plugin;
using LumosProtobuf.Input;
using NanoleafAPI;
using NanoleafAPI.API;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System.Collections.Generic;
using System.Linq;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// The node type "Nanoleaf Gestures" with the gestures on the panels of a controller. Each gesture is a beat.
    /// </summary>
    public sealed class GestureNodeType : NanoleafNodeType
    {
        public const string TYPE_ID = "Gestures";
        // The ports of the gestures have the names of the gestures
        public const string SINGLE_TAP_PORT_ID = nameof(EGesture.SingleTap);
        public const string DOUBLE_TAP_PORT_ID = nameof(EGesture.DoubleTap);
        public const string SWIPE_UP_PORT_ID = nameof(EGesture.SwipeUp);
        public const string SWIPE_DOWN_PORT_ID = nameof(EGesture.SwipeDown);
        public const string SWIPE_LEFT_PORT_ID = nameof(EGesture.SwipeLeft);
        public const string SWIPE_RIGHT_PORT_ID = nameof(EGesture.SwipeRight);
        public const string TOUCHED_PANELS_PORT_ID = "TouchedPanels";

        public GestureNodeType(IPlugin plugin) : base(CreateBuilder(plugin))
        {
        }

        protected override IEnumerable<PluginNodeElement> CreateElements(Controller controller)
        {
            return new[] { CreateControllerElement(controller) };
        }

        protected override void OnGestureEvent(Controller controller, GestureEvents gestureEvents)
        {
            var elementID = GetControllerElementID(controller);
            foreach (var gesture in gestureEvents.Events.Select(gestureEvent => gestureEvent.Gesture).Where(gesture => gesture != EGesture.UNKNOWN).Distinct())
                SetNextBeat(elementID, gesture.ToString());
        }

        protected override void OnTouchEvent(Controller controller, TouchEvent touchEvent)
        {
            SetOutputValue(GetControllerElementID(controller), TOUCHED_PANELS_PORT_ID, (double)touchEvent.TouchedPanelsNumber);
        }

        protected override IEnumerable<LegacyMapping> CreateLegacyMappings(Controller controller)
        {
            var elementID = GetControllerElementID(controller);
            var gesturePortIDs = new[] { SINGLE_TAP_PORT_ID, DOUBLE_TAP_PORT_ID, SWIPE_UP_PORT_ID, SWIPE_DOWN_PORT_ID, SWIPE_LEFT_PORT_ID, SWIPE_RIGHT_PORT_ID };
            return gesturePortIDs.Select(portID => new LegacyMapping(CreateLegacyID(controller, $"Gesture:{portID}"), false, elementID, portID))
                .Append(new LegacyMapping(CreateLegacyID(controller, "CurrentTouchedPanels"), false, elementID, TOUCHED_PANELS_PORT_ID));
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
