using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/UnderwaterCaustics,
    /// organizing pool floor colors, underwater fog, shimmering light patterns, liquid physics,
    /// shadows, wind, and wave motion into friendly accordions with hover toasts.
    /// </summary>
    public sealed class WoterCausticFloorShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] CoreSections =
        {
            WoterFeatureSectionSpec.Standard(
                "seabed_absorption",
                "Pool Floor Colors & Underwater Fog",
                "_BaseColor",
                "_AltColor",
                "_CheckerScale",
                "_WaterSurfaceY",
                "_AbsorptionTint",
                "_DeepFogColor"),
            WoterFeatureSectionSpec.Standard(
                "caustic_lut_basin",
                "Underwater Light Patterns & Liquid Physics",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
                "_LutMaxCaustic",
                "_RippleStrength",
                "_WaterIOR",
                "_Viscosity",
                "_CausticIntensity",
                "_ChromaticDispersion",
                "_BasinDepth"),
            WoterFeatureSectionSpec.OptionalToggle(
                "directional_wind",
                "Wind Direction (Optional)",
                "_EnableWind",
                "_WindAngleDeg"),
            WoterFeatureSectionSpec.OptionalToggle(
                "wave_animation",
                "Wave Motion (Optional)",
                "_EnableAnimation",
                "_WaveSpeed"),
            WoterFeatureSectionSpec.OptionalToggle(
                "dynamic_waves",
                "Interactive Ripples & Wakes (Optional)",
                "_EnableDynamicWaves",
                "_DynamicWaveStrength"),
            WoterFeatureSectionSpec.Pipeline(
                "Advanced Rendering & Instancing")
        };

        private static readonly WoterFeatureSectionSpec ShadowSectionSpec =
            WoterFeatureSectionSpec.Standard(
                "shadows_baked",
                "Shadows & Baked Lighting",
                "_ShadowMode",
                "_ShadowStrength",
                "_BakedShadowMap");

        public static IReadOnlyList<WoterFeatureSectionSpec> GetFeatureSections()
        {
            List<WoterFeatureSectionSpec> all = new List<WoterFeatureSectionSpec>(CoreSections.Length + 1);
            all.AddRange(CoreSections);
            all.Insert(2, ShadowSectionSpec);
            return all;
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material activeMat = materialEditor.target as Material;
            materialEditor.SetDefaultGUIWidths();

            WoterSyncAccordionSection.DrawSyncCard("CausticFloor", activeMat);
            bool shadChanged = WoterShadowsAccordionSection.Draw(materialEditor, properties, "CausticFloor");
            bool featChanged = WoterAccordionDrawer.DrawFeatureSections(
                materialEditor, properties, "CausticFloor", CoreSections);

            if ((shadChanged || featChanged) && activeMat != null)
            {
                WoterMaterialSyncService.PropagateIfLocked(activeMat);
            }
        }
    }
}
