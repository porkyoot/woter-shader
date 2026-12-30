using System.Collections.Generic;
using UnityEditor;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/UnderwaterCausticFloor,
    /// organizing seabed absorption, Snell caustic LUT, wind, optional animation, and surface sync into accordions.
    /// </summary>
    public sealed class WoterCausticFloorShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] Sections =
        {
            WoterFeatureSectionSpec.Standard(
                "seabed_absorption",
                "Seabed Albedo & Depth Extinction",
                "_BaseColor",
                "_AltColor",
                "_CheckerScale",
                "_WaterSurfaceY",
                "_AbsorptionTint",
                "_DeepFogColor"),
            WoterFeatureSectionSpec.Standard(
                "caustic_lut_basin",
                "Snell Caustic LUT & Basin Depth",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
                "_LutMaxCaustic",
                "_RippleStrength",
                "_WaterIOR",
                "_CausticIntensity",
                "_ChromaticDispersion",
                "_BasinDepth"),
            WoterFeatureSectionSpec.OptionalToggle(
                "directional_wind",
                "Directional Wind (Optional)",
                "_EnableWind",
                "_WindAngleDeg"),
            WoterFeatureSectionSpec.OptionalToggle(
                "wave_animation",
                "Wave Animation (Optional)",
                "_EnableAnimation",
                "_WaveSpeed"),
            WoterFeatureSectionSpec.OptionalToggle(
                "dynamic_waves",
                "Dynamic Waves & Wakes (Optional)",
                "_EnableDynamicWaves",
                "_DynamicWaveStrength"),
            WoterFeatureSectionSpec.Pipeline(
                "Rendering Pipeline & Instancing")
        };

        public static IReadOnlyList<WoterFeatureSectionSpec> GetFeatureSections()
        {
            return Sections;
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            WoterSyncAccordionSection.DrawInspector(materialEditor, properties, "CausticFloor", Sections);
        }
    }
}
