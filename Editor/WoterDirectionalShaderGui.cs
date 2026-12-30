using System.Collections.Generic;
using UnityEditor;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/DirectionalTint,
    /// organizing surface optics, LUT, wind, optional wave animation, and underwater sync into accordions.
    /// </summary>
    public sealed class WoterDirectionalShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] Sections =
        {
            WoterFeatureSectionSpec.Standard(
                "tinting_volume",
                "Directional Tinting & Volume",
                "_DownColor",
                "_OutColor",
                "_OpticalDepth",
                "_CrestScatterColor",
                "_CrestScatterStrength"),
            WoterFeatureSectionSpec.Standard(
                "lut_wind",
                "Distortion LUT & Wind",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
                "_RippleStrength",
                "_WindAngleDeg",
                "_BasinDepth"),
            WoterFeatureSectionSpec.OptionalToggle(
                "wave_animation",
                "Wave Animation (Optional)",
                "_EnableAnimation",
                "_WaveSpeed",
                "_OrbitalWarp"),
            WoterFeatureSectionSpec.Standard(
                "optics_sky",
                "Dielectric Optics & Sky Reflection",
                "_WaterIOR",
                "_SunGlintIntensity",
                "_SunRoughness",
                "_HorizonSkyColor",
                "_ZenithSkyColor",
                "_MinAmbientFloor"),
            WoterFeatureSectionSpec.Pipeline(
                "Rendering Pipeline & Instancing",
                "_Cull",
                "_SrcBlend",
                "_DstBlend")
        };

        public static IReadOnlyList<WoterFeatureSectionSpec> GetFeatureSections()
        {
            return Sections;
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            WoterSyncAccordionSection.DrawInspector(materialEditor, properties, "Surface", Sections);
        }
    }
}
