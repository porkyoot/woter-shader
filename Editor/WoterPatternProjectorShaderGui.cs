using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/WallAndCeilingLightProjector,
    /// organizing indoor pool wall/ceiling light bounce controls, liquid physics, shadows, wind,
    /// and wave motion into friendly accordions with hover toasts.
    /// </summary>
    public sealed class WoterPatternProjectorShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] CoreSections =
        {
            WoterFeatureSectionSpec.Standard(
                "projection_volume",
                "Wall & Ceiling Bounce Settings",
                "_ProjectorMode",
                "_WaterSurfaceY",
                "_CausticColor",
                "_CausticIntensity",
                "_ChromaticDispersion",
                "_HeightAttenuation",
                "_EdgeSoftness",
                "_NormalCutoff",
                "_IndoorBounceStrength",
                "_SunInfluence"),
            WoterFeatureSectionSpec.Standard(
                "lut_basin",
                "Wave Pattern & Liquid Physics",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
                "_LutMaxCaustic",
                "_RippleStrength",
                "_WaterIOR",
                "_Viscosity",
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
                "Advanced Rendering & Instancing",
                "_Cull",
                "_ZTest")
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

        public static string DescribeProjectorMode(WoterProjectorMode mode)
        {
            if (mode == WoterProjectorMode.SurfaceOverlay)
            {
                return "Surface Overlay Mode: Apply this material to wall/ceiling quads with zero _CameraDepthTexture reads (ideal for baked low-end PC & Quest worlds).";
            }

            return "Depth Volume Mode: Place WoterPatternProjector.prefab over any indoor pool room (1 draw call). Automatically projects animated water light patterns onto all walls, columns, and ceilings above _WaterSurfaceY.";
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material activeMat = materialEditor.target as Material;
            materialEditor.SetDefaultGUIWidths();

            WoterSyncAccordionSection.DrawSyncCard("Projector", activeMat);
            WoterProjectorMode modeBefore = WoterProjectorPrefabBuilder.GetProjectorMode(activeMat);
            if (activeMat != null)
            {
                EditorGUILayout.HelpBox(DescribeProjectorMode(modeBefore), MessageType.Info);
            }

            bool shadChanged = WoterShadowsAccordionSection.Draw(materialEditor, properties, "Projector");
            bool featChanged = WoterAccordionDrawer.DrawFeatureSections(
                materialEditor, properties, "Projector", CoreSections);

            if ((!shadChanged && !featChanged) || activeMat == null) return;
            WoterProjectorMode modeAfter = WoterProjectorPrefabBuilder.GetProjectorMode(activeMat);
            if (modeAfter != modeBefore)
            {
                WoterProjectorPrefabBuilder.SetProjectorMode(activeMat, modeAfter);
            }

            WoterMaterialSyncService.PropagateIfLocked(activeMat);
        }
    }
}
