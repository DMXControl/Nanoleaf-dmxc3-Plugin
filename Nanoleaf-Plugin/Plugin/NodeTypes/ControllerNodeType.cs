using LumosLIB.Kernel.Plugin;
using LumosLIB.Tools;
using LumosProtobuf.Input;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Nanoleaf_Plugin.Plugin.NodeTypes
{
    /// <summary>
    /// The node type "Nanoleaf Controller" with the state of a controller. The values have the units of the Nanoleaf API.
    /// </summary>
    public sealed class ControllerNodeType : NanoleafNodeType
    {
        public const string TYPE_ID = "Controller";
        public const string POWER_PORT_ID = "Power";
        public const string BRIGHTNESS_PORT_ID = "Brightness";
        public const string COLOR_TEMPERATURE_PORT_ID = "ColorTemperature";
        public const string HUE_PORT_ID = "Hue";
        public const string SATURATION_PORT_ID = "Saturation";
        public const string EFFECT_PORT_ID = "Effect";
        public const string ORIENTATION_PORT_ID = "Orientation";
        public const string NUMBER_OF_PANELS_PORT_ID = "NumberOfPanels";
        public const string SET_BRIGHTNESS_PORT_ID = "SetBrightness";

        public ControllerNodeType(IPlugin plugin) : base(CreateBuilder(plugin))
        {
        }

        protected override IEnumerable<PluginNodeElement> CreateElements(Controller controller)
        {
            return new[] { CreateControllerElement(controller) };
        }

        protected override void SetCurrentValues(Controller controller)
        {
            var elementID = GetControllerElementID(controller);
            SetOutputValue(elementID, POWER_PORT_ID, controller.PowerOn);
            SetOutputValue(elementID, BRIGHTNESS_PORT_ID, (double)controller.Brightness);
            SetOutputValue(elementID, COLOR_TEMPERATURE_PORT_ID, (double)controller.ColorTemprature);
            SetOutputValue(elementID, HUE_PORT_ID, (double)controller.Hue);
            SetOutputValue(elementID, SATURATION_PORT_ID, (double)controller.Saturation);
            SetOutputValue(elementID, EFFECT_PORT_ID, controller.SelectedEffect ?? string.Empty);
            SetOutputValue(elementID, ORIENTATION_PORT_ID, (double)controller.GlobalOrientation);
            SetOutputValue(elementID, NUMBER_OF_PANELS_PORT_ID, (double)controller.NumberOfPanels);
        }

        protected override void OnStateEvent(Controller controller, StateEvents stateEvents)
        {
            var elementID = GetControllerElementID(controller);
            foreach (var stateEvent in stateEvents.Events)
            {
                if ((stateEvent.Attribute == StateEvent.EAttribute.On) && LumosTools.TryConvertToBool(stateEvent.Value, out var isOn))
                    SetOutputValue(elementID, POWER_PORT_ID, isOn);
                else if ((GetPortID(stateEvent.Attribute) is { } portID) && LumosTools.TryConvertToDouble(stateEvent.Value, out var value))
                    SetOutputValue(elementID, portID, value);
            }
        }

        protected override void OnEffectEvent(Controller controller, EffectEvents effectEvents)
        {
            if (effectEvents.Events.Count > 0)
                SetOutputValue(GetControllerElementID(controller), EFFECT_PORT_ID, effectEvents.Events.First().Value ?? string.Empty);
        }

        protected override void OnLayoutEvent(Controller controller, LayoutEvents layoutEvents)
        {
            var elementID = GetControllerElementID(controller);
            foreach (var layoutEvent in layoutEvents.Events)
            {
                if (layoutEvent.GlobalOrientation is { } orientation)
                    SetOutputValue(elementID, ORIENTATION_PORT_ID, (double)orientation);
                if (layoutEvent.Layout is { } layout)
                    SetOutputValue(elementID, NUMBER_OF_PANELS_PORT_ID, (double)layout.NumberOfPanels);
            }
        }

        protected override void ApplyInput(Controller controller, string elementID, string portID)
        {
            if ((portID == SET_BRIGHTNESS_PORT_ID) && TryGetInput(elementID, portID, out var value) && LumosTools.TryConvertToDouble(value, out var brightness))
                controller.Brightness = (float)Math.Clamp(brightness, 0.0, 100.0);
        }

        protected override IEnumerable<LegacyMapping> CreateLegacyMappings(Controller controller)
        {
            var elementID = GetControllerElementID(controller);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentPowerstate"), false, elementID, POWER_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentBrightness"), false, elementID, BRIGHTNESS_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentCT"), false, elementID, COLOR_TEMPERATURE_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentHue"), false, elementID, HUE_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentSaturation"), false, elementID, SATURATION_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentEffect"), false, elementID, EFFECT_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentOrientation"), false, elementID, ORIENTATION_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "CurrentNumberOfPanels"), false, elementID, NUMBER_OF_PANELS_PORT_ID);
            yield return new LegacyMapping(CreateLegacyID(controller, "SetBrightness"), true, elementID, SET_BRIGHTNESS_PORT_ID);
        }

        /// <returns>The port of a numeric attribute, null for the others</returns>
        private static string GetPortID(StateEvent.EAttribute attribute)
        {
            switch (attribute)
            {
                case StateEvent.EAttribute.Brightness:
                    return BRIGHTNESS_PORT_ID;
                case StateEvent.EAttribute.Hue:
                    return HUE_PORT_ID;
                case StateEvent.EAttribute.Saturation:
                    return SATURATION_PORT_ID;
                case StateEvent.EAttribute.CCT:
                    return COLOR_TEMPERATURE_PORT_ID;
                default:
                    return null;
            }
        }

        private static PluginNodeTypeBuilder CreateBuilder(IPlugin plugin)
        {
            return PluginNodeTypeBuilder.Create(plugin, TYPE_ID, "Nanoleaf Controller")
                .WithDescription("The state of a Nanoleaf controller")
                .AddOutput(POWER_PORT_ID, "Power", EWellKnownInputType.Bool)
                .AddOutput(BRIGHTNESS_PORT_ID, "Brightness", EWellKnownInputType.Numeric, 0.0, 100.0)
                .AddOutput(COLOR_TEMPERATURE_PORT_ID, "Color Temperature", EWellKnownInputType.Numeric, 1200.0, 6500.0)
                .AddOutput(HUE_PORT_ID, "Hue", EWellKnownInputType.Numeric, 0.0, 360.0)
                .AddOutput(SATURATION_PORT_ID, "Saturation", EWellKnownInputType.Numeric, 0.0, 100.0)
                .AddOutput(EFFECT_PORT_ID, "Effect", EWellKnownInputType.String)
                .AddOutput(ORIENTATION_PORT_ID, "Orientation", EWellKnownInputType.Numeric, 0.0, 360.0)
                .AddOutput(NUMBER_OF_PANELS_PORT_ID, "Number of Panels", EWellKnownInputType.Numeric, 0.0)
                .AddInput(SET_BRIGHTNESS_PORT_ID, "Set Brightness", EWellKnownInputType.Numeric, 0.0, 100.0);
        }
    }
}
