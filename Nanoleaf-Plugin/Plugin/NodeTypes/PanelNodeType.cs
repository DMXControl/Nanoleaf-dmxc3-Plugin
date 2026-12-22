using LumosLIB.Kernel.Plugin;
using LumosLIB.Tools;
using LumosProtobuf.Input;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using org.dmxc.lumos.Kernel.PropertyType;
using System;
using System.Collections.Generic;
using System.Linq;
using T = LumosLIB.Tools.I18n.DummyT;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// The node type "Nanoleaf Panel" with the position, the touches and the color of a panel. The user selects the controller and then one of its panels.
    /// Hover and Hold are on while they last, the other touches are beats.
    /// </summary>
    public sealed class PanelNodeType : NanoleafNodeType
    {
        public const string TYPE_ID = "Panel";
        public const string X_PORT_ID = "X";
        public const string Y_PORT_ID = "Y";
        public const string ORIENTATION_PORT_ID = "Orientation";
        // The ports of the touches have the names of the touches
        public const string HOVER_PORT_ID = nameof(ETouch.Hover);
        public const string HOLD_PORT_ID = nameof(ETouch.Hold);
        public const string DOWN_PORT_ID = nameof(ETouch.Down);
        public const string UP_PORT_ID = nameof(ETouch.Up);
        public const string SWIPE_PORT_ID = nameof(ETouch.Swipe);
        public const string COLOR_PORT_ID = "Color";

        public PanelNodeType(IPlugin plugin) : base(CreateBuilder(plugin))
        {
        }

        protected override IEnumerable<PluginNodeElement> CreateElements(Controller controller)
        {
            var containerID = GetContainerID(controller);
            return controller.Panels.OrderBy(panel => panel.ID)
                .Select(panel => new PluginNodeElement(CreateElementID(controller, panel.ID), $"Panel {panel.ID}", containerID: containerID));
        }

        protected override void SetCurrentValues(Controller controller)
        {
            foreach (var panel in controller.Panels)
                SetPosition(CreateElementID(controller, panel.ID), panel.X, panel.Y, panel.Orientation);
        }

        protected override void OnLayoutEvent(Controller controller, LayoutEvents layoutEvents)
        {
            foreach (var layout in layoutEvents.Events.Where(layoutEvent => layoutEvent.Layout.HasValue).Select(layoutEvent => layoutEvent.Layout.Value))
            {
                foreach (var position in layout.PanelPositions)
                    SetPosition(CreateElementID(controller, position.PanelId), position.X, position.Y, position.Orientation);
            }
        }

        protected override void OnTouchEvent(Controller controller, TouchEvent touchEvent)
        {
            foreach (var touch in touchEvent.TouchPanelEvents)
            {
                var elementID = CreateElementID(controller, touch.PanelId);
                SetOutputValue(elementID, HOVER_PORT_ID, touch.Type == ETouch.Hover);
                SetOutputValue(elementID, HOLD_PORT_ID, touch.Type == ETouch.Hold);
                if (touch.Type is ETouch.Down or ETouch.Up or ETouch.Swipe)
                    SetNextBeat(elementID, touch.Type.ToString());
            }
        }

        protected override void ApplyInput(Controller controller, string elementID, string portID)
        {
            if ((portID == COLOR_PORT_ID) && TryGetInput(elementID, portID, out var value) && TryConvertToRGBW(value, out var color))
                controller.SetPanelColor(GetPartID(elementID), color);
        }

        protected override IEnumerable<LegacyMapping> CreateLegacyMappings(Controller controller)
        {
            var positionPortIDs = new[] { X_PORT_ID, Y_PORT_ID, ORIENTATION_PORT_ID };
            var touchPortIDs = new[] { HOVER_PORT_ID, DOWN_PORT_ID, HOLD_PORT_ID, UP_PORT_ID, SWIPE_PORT_ID };
            foreach (var panel in controller.Panels)
            {
                var elementID = CreateElementID(controller, panel.ID);
                foreach (var portID in positionPortIDs)
                    yield return new LegacyMapping(CreateLegacyID(controller, $"Canvas:{panel.ID}-Position:{portID}"), false, elementID, portID);
                foreach (var portID in touchPortIDs)
                    yield return new LegacyMapping(CreateLegacyID(controller, $"Canvas:{panel.ID}-Touch:{portID}"), false, elementID, portID);

                yield return new LegacyMapping(CreateLegacyID(controller, $"PanelID:{panel.ID}"), true, elementID, COLOR_PORT_ID);
                yield return new LegacyMapping(CreateLegacyID(controller, GetCoordinatesID(panel)), true, elementID, COLOR_PORT_ID);
            }
        }

        /// <summary>
        /// The panel in the unit of its side length, formatted with the current culture like in older projects
        /// </summary>
        private static string GetCoordinatesID(Panel panel)
        {
            double x = panel.X / panel.SideLength;
            double y = panel.Y / panel.SideLength;
            return string.Format("Coordinates:{0}:{1}", x, y);
        }

        private void SetPosition(string elementID, float x, float y, float orientation)
        {
            SetOutputValue(elementID, X_PORT_ID, (double)x);
            SetOutputValue(elementID, Y_PORT_ID, (double)y);
            SetOutputValue(elementID, ORIENTATION_PORT_ID, (double)orientation);
        }

        private static bool TryConvertToRGBW(object value, out RGBW color)
        {
            if (value is RGBW rgbw)
            {
                color = rgbw;
                return true;
            }

            if (ColorTools.TryConvertToLumosColor(value, out LumosColor lumosColor))
            {
                color = new RGBW(ToByte(lumosColor.Red), ToByte(lumosColor.Green), ToByte(lumosColor.Blue));
                return true;
            }

            color = default;
            return false;
        }

        private static byte ToByte(double colorPart) => (byte)Math.Round(Math.Clamp(colorPart, 0.0, 1.0) * byte.MaxValue);

        private static PluginNodeTypeBuilder CreateBuilder(IPlugin plugin)
        {
            return PluginNodeTypeBuilder.Create(plugin, TYPE_ID, "Nanoleaf Panel")
                .WithDescription("A panel of a Nanoleaf controller")
                .WithContainer(T._("Controller"))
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
