using LumosLIB.Kernel.Plugin;
using LumosProtobuf.Input;
using NanoleafAPI;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using System.Collections.Generic;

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
