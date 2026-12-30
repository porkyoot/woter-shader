using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Single-responsibility Material Inspector for Etoile/WoterShoder/DirectionalTint,
    /// organizing surface optics, LUT, wind, optional wave animation, reflections, and underwater sync into accordions.
    /// </summary>
    public sealed class WoterDirectionalShaderGui : ShaderGUI
    {
        private static readonly WoterFeatureSectionSpec[] NonReflectionSections =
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
                "lut_basin",
                "Distortion LUT & Basin Depth",
                "_DistortionLUT",
                "_WaveTiling",
                "_LutMaxSlope",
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
                "_WaveSpeed",
                "_OrbitalWarp"),
            WoterFeatureSectionSpec.OptionalToggle(
                "dynamic_waves",
                "Dynamic Waves & Wakes (Optional)",
                "_EnableDynamicWaves",
                "_DynamicWaveStrength",
                "_DynamicVertexHeight"),
            WoterFeatureSectionSpec.Standard(
                "dielectric_optics",
                "Dielectric Fresnel & Solar Glint",
                "_WaterIOR",
                "_SunGlintIntensity",
                "_SunRoughness"),
            WoterFeatureSectionSpec.Pipeline(
                "Rendering Pipeline & Instancing",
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

        public static IReadOnlyList<WoterFeatureSectionSpec> GetFeatureSections()
        {
            List<WoterFeatureSectionSpec> all = new List<WoterFeatureSectionSpec>(NonReflectionSections.Length + 1);
            all.AddRange(NonReflectionSections);
            all.Insert(3, ReflectionSectionSpec);
            return all;
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material activeMat = materialEditor.target as Material;
            materialEditor.SetDefaultGUIWidths();

            WoterSyncAccordionSection.DrawSyncCard("Surface", activeMat);
            bool reflChanged = WoterReflectionsAccordionSection.Draw(materialEditor, properties, "Surface");
            bool featChanged = WoterAccordionDrawer.DrawFeatureSections(
                materialEditor, properties, "Surface", NonReflectionSections);

            if ((reflChanged || featChanged) && activeMat != null)
            {
                WoterMaterialSyncService.PropagateIfLocked(activeMat);
            }
        }
    }
}
