using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/WaterPatternProjector,
    /// organizing indoor pool projection volume controls, surface LUT sync, optional wind, and animation into accordions.
    /// </summary>
    public sealed class WoterPatternProjectorShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] FeatureSections =
        {
            WoterFeatureSectionSpec.Standard(
                "projection_volume",
                "Projection Volume & Realism",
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
                "Surface Distortion LUT & Basin Depth",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
                "_LutMaxCaustic",
                "_RippleStrength",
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
                "Rendering Pipeline & Instancing",
                "_Cull",
                "_ZTest")
        };

        public static IReadOnlyList<WoterFeatureSectionSpec> GetFeatureSections()
        {
            return FeatureSections;
        }

        public static string DescribeProjectorMode(WoterProjectorMode mode)
        {
            if (mode == WoterProjectorMode.SurfaceOverlay)
            {
                return "Surface Overlay Mode: Apply this material to wall/ceiling quads with zero _CameraDepthTexture reads (ideal for baked Quest worlds with no realtime shadows).";
            }

            return "Depth Volume Mode: Place WoterPatternProjector.prefab over any indoor pool room (1 draw call). Automatically projects animated water caustics onto all walls, columns, and ceilings above _WaterSurfaceY.";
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

            bool featChanged = WoterAccordionDrawer.DrawFeatureSections(
                materialEditor, properties, "Projector", FeatureSections);

            if (!featChanged || activeMat == null) return;
            WoterProjectorMode modeAfter = WoterProjectorPrefabBuilder.GetProjectorMode(activeMat);
            if (modeAfter != modeBefore)
            {
                WoterProjectorPrefabBuilder.SetProjectorMode(activeMat, modeAfter);
            }

            WoterMaterialSyncService.PropagateIfLocked(activeMat);
        }
    }
}
