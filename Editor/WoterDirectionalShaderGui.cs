using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/WaterSurface,
    /// organizing friendly non-physicist water controls, hover toasts, auto-baked environment colors,
    /// liquid refraction & viscosity, reflections, shadows, and companion sync into accordions.
    /// </summary>
    public sealed class WoterDirectionalShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] CoreSections =
        {
            WoterFeatureSectionSpec.Standard(
                "tinting_volume",
                "Water Colors & Clarity",
                "_AutoEnvironmentColors",
                "_DownColor",
                "_OutColor",
                "_OpticalDepth",
                "_CrestScatterColor",
                "_CrestScatterStrength"),
            WoterFeatureSectionSpec.Standard(
                "lut_basin",
                "Wave Pattern & Pool Depth",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
                "_RippleStrength",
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
                "_WaveSpeed",
                "_OrbitalWarp"),
            WoterFeatureSectionSpec.OptionalToggle(
                "dynamic_waves",
                "Interactive Ripples & Wakes (Optional)",
                "_EnableDynamicWaves",
                "_DynamicWaveStrength",
                "_DynamicVertexHeight"),
            WoterFeatureSectionSpec.Standard(
                "dielectric_optics",
                "Liquid Physics & Sun Sparkles",
                "_WaterIOR",
                "_Viscosity",
                "_SunGlintIntensity",
                "_SunRoughness"),
            WoterFeatureSectionSpec.Pipeline(
                "Advanced Rendering & Blending",
                "_Cull",
                "_SrcBlend",
                "_DstBlend")
        };

        private static readonly WoterFeatureSectionSpec ReflectionSectionSpec =
            WoterFeatureSectionSpec.Standard(
                "reflections",
                "Reflections (Probes & VRChat Mirror)",
                "_ReflectionMode",
                "_EnableBoxProjection",
                "_ReflectionIntensity",
                "_MirrorDistortion",
                "_HorizonSkyColor",
                "_ZenithSkyColor",
                "_MinAmbientFloor");

        private static readonly WoterFeatureSectionSpec ShadowSectionSpec =
            WoterFeatureSectionSpec.Standard(
                "shadows_baked",
                "Shadows & Baked Lighting",
                "_ShadowMode",
                "_ShadowStrength",
                "_ShadowSpecSuppression",
                "_BakedShadowMap");

        public static IReadOnlyList<WoterFeatureSectionSpec> GetFeatureSections()
        {
            List<WoterFeatureSectionSpec> all = new List<WoterFeatureSectionSpec>(CoreSections.Length + 2);
            all.AddRange(CoreSections);
            all.Insert(3, ReflectionSectionSpec);
            all.Insert(4, ShadowSectionSpec);
            return all;
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material activeMat = materialEditor.target as Material;
            materialEditor.SetDefaultGUIWidths();

            bool autoBefore = WoterEnvironmentColorBaker.IsAutoBakeEnabled(activeMat);
            WoterEnvironmentColorBaker.AutoRefreshIfEnvironmentChanged(activeMat);

            WoterSyncAccordionSection.DrawSyncCard("Surface", activeMat);
            bool reflChanged = WoterReflectionsAccordionSection.Draw(materialEditor, properties, "Surface");
            bool shadChanged = WoterShadowsAccordionSection.Draw(materialEditor, properties, "Surface");
            bool featChanged = WoterAccordionDrawer.DrawFeatureSections(
                materialEditor, properties, "Surface", CoreSections);

            if (activeMat == null || (!reflChanged && !shadChanged && !featChanged)) return;

            bool autoAfter = WoterEnvironmentColorBaker.IsAutoBakeEnabled(activeMat);
            if (!autoBefore && autoAfter)
            {
                WoterEnvironmentColorBaker.BakeFromActiveScene(activeMat, recordUndo: true);
            }

            WoterMaterialSyncService.PropagateIfLocked(activeMat);
        }
    }
}
