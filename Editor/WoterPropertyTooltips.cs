using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Central registry of plain-English hover toast explanations for every visible property
    /// and accordion section across WaterSurface, UnderwaterCaustics, and WallAndCeilingLightProjector.
    /// </summary>
    public static class WoterPropertyTooltips
    {
        private static readonly Dictionary<string, string> PropertyExplanations = new Dictionary<string, string>
        {
            ["_AutoEnvironmentColors"] = "Automatically samples your scene's Skybox, Reflection Probes, Ambient Lighting, and Sun to harmonize water, sky fallback, underwater fog, and bounced caustic colors. Turn off if you want manual stylized colors.",
            ["_DownColor"] = "Tint and base transparency seen when looking straight down into shallow water. Lower alpha lets you see the pool floor clearly; higher alpha makes shallow water milkier or more opaque.",
            ["_OutColor"] = "Deep water body color and opacity seen when looking across the water toward the horizon, where light travels a long path through the liquid.",
            ["_OpticalDepth"] = "Controls how quickly water shifts from the Shallow color to the Deep color with viewing angle (clarity vs murkiness). Low (0.08-0.25) = crystal-clear pool; high (0.60-1.20) = murky lake or sea.",
            ["_CrestScatterColor"] = "Warm turquoise/aqua glow color shining through thin wave peaks when backlit by the Sun (subsurface light scattering).",
            ["_CrestScatterStrength"] = "How brightly wave peaks glow when sunlight passes through them. Set to 0 for thick opaque liquids like mud or oil.",
            ["_ReflectionMode"] = "Chooses how reflections are rendered. Probes (fastest, 0 extra draw calls) uses Reflection Probes + Skybox; FullMirror uses VRChat's stereo planar mirror to reflect avatars and world 1:1.",
            ["_EnableBoxProjection"] = "Aligns indoor Reflection Probe reflections to the actual room wall positions so indoor pool reflections don't look infinitely far away.",
            ["_ReflectionIntensity"] = "Overall brightness multiplier for sky, room probe, and mirror reflections on the water surface (1.0 = natural physical reflection).",
            ["_MirrorDistortion"] = "How much waves wobble and bend the VRChat Full Mirror reflection image (0 = flat glass mirror, 0.03 = natural water ripples).",
            ["_HorizonSkyColor"] = "Sky reflection tint near the horizon when outside Reflection Probes (auto-baked from your scene's Skybox by default).",
            ["_ZenithSkyColor"] = "Sky reflection tint directly overhead when outside Reflection Probes (auto-baked from your scene's Skybox by default).",
            ["_MinAmbientFloor"] = "Minimum unlit ambient light floor so water never turns into pitch-black dead pixels in completely dark night worlds.",
            ["_DistortionLUT"] = "Pre-baked seamless 4-channel wave slope, height, and light-focusing texture shared across the water surface, pool floor, and wall projector.",
            ["_WaveTiling"] = "How many times the wave pattern repeats per meter. Smaller values (0.10-0.20) create wide ocean swells; larger values (0.35-0.80) create small tight pool ripples.",
            ["_LutMaxSlope"] = "Calibration constant matching the baked wave texture's maximum steepness (default 0.45). Keep synced across linked materials.",
            ["_LutMaxCaustic"] = "Calibration constant matching the baked wave texture's peak light-focusing brightness (default 4.0).",
            ["_RippleStrength"] = "Overall height and steepness of surface ripples. Increase for choppy water; lower toward 0 for calm glass-like water.",
            ["_EnableAnimation"] = "Turns wave motion on or off. Disabling compiles out animation math for completely frozen or static water.",
            ["_WaveSpeed"] = "Playback speed of traveling waves and shimmering light patterns (1.0 = real-time natural gravity waves).",
            ["_BasinDepth"] = "Physical depth of the pool, pond, or lake in meters. Shallow water slows long waves down; deeper water lets swells travel faster.",
            ["_EnableWind"] = "When enabled, waves travel along the Wind Direction Angle. When disabled, waves bob gently in place with no directional current.",
            ["_WindAngleDeg"] = "Compass direction in degrees (0-360) toward which wind-driven waves travel across the world XZ plane.",
            ["_OrbitalWarp"] = "Adds natural swirling chop riding atop larger swells (Stokes orbital motion). Lower for smooth laminar waves; raise for lively intersecting ripples.",
            ["_EnableDynamicWaves"] = "Enables live interactive bow waves, wakes, and mesh-edge bounces from players, avatars, and floating objects.",
            ["_DynamicWaveStrength"] = "How strongly player and object wakes bend reflections, surface normals, and underwater/ceiling light patterns.",
            ["_DynamicVertexHeight"] = "Actual 3D mesh crest height (in meters) pushed up by interactive wakes on the water surface.",
            ["_WaterIOR"] = "Refraction Index controlling how strongly light bends entering the liquid, shallow-angle mirror reflection (Fresnel), and underwater Snell's Window size. Pure water = 1.3333, ice = 1.31, oil = 1.47, glass = 1.52.",
            ["_Viscosity"] = "Liquid thickness (dynamic viscosity). 1.00 = pure water at 20 C; lower (0.3-0.7) = extra crisp fine ripples; higher (2.0-5.0 = oil, syrup, honey) smooths tiny ripples, slows swells, and damps wakes faster.",
            ["_SunGlintIntensity"] = "Brightness of the sparkling sun or moon highlight dancing across wave facets.",
            ["_SunRoughness"] = "Spread of sun sparkles across the water. Small values (0.03-0.08) give tight crisp sparkles; larger values (0.15-0.35) give a soft wide sheen.",
            ["_ShadowMode"] = "Controls how shadows affect water reflections, floor caustics, and ceiling patterns. Baked mode gives soft shadows + baked lights in 1 texture tap at 0 ms shadow-camera cost.",
            ["_ShadowStrength"] = "How dark shadows cast by roofs, arches, pillars, and avatars appear on water sparkles and caustic light patterns.",
            ["_ShadowSpecSuppression"] = "Dims sky reflections and sun sparkles inside shadowed areas so indoor or shaded water doesn't glow unnaturally with bright outdoor sky.",
            ["_BakedShadowMap"] = "Baked 4-channel soft sun shadow, sky roof occlusion, sun direction, and local baked light texture generated by the Bake button below.",
            ["_Cull"] = "Controls which side of the mesh renders. Keep WaterSurface on Off so swimming players looking up from underwater see Snell's Window!",
            ["_SrcBlend"] = "Advanced GPU source transparency blend factor (default SrcAlpha = 5). Usually no need to change.",
            ["_DstBlend"] = "Advanced GPU destination transparency blend factor (default OneMinusSrcAlpha = 10). Usually no need to change.",
            ["_BaseColor"] = "Lighter tile color on the procedural pool/seabed checkerboard floor.",
            ["_AltColor"] = "Darker tile color on the procedural pool/seabed checkerboard floor.",
            ["_CheckerScale"] = "Number of floor checkerboard tiles per meter in world space.",
            ["_AbsorptionTint"] = "Underwater color filter applied to submerged floors and props as depth below the water surface increases (auto-matched to scene by default).",
            ["_DeepFogColor"] = "Underwater distance fog color seen when the camera swims below the water surface (auto-matched to scene by default).",
            ["_WaterSurfaceY"] = "World-space Y height of the water surface plane so underwater depth tinting and ceiling bounce cutoff start at the exact waterline.",
            ["_CausticIntensity"] = "Brightness of the shimmering focused water light patterns cast onto the pool floor or bounced onto indoor walls and ceilings.",
            ["_ChromaticDispersion"] = "Subtle prism-like rainbow color split along the edges of bright water light patterns (0 = pure monochrome light).",
            ["_ProjectorMode"] = "DepthVolume projects onto any walls/ceilings inside a 3D room box in 1 draw call; SurfaceOverlay applies directly onto wall/ceiling quads with 0 depth-buffer reads (Quest friendly).",
            ["_CausticColor"] = "Color tint of the shimmering water light bounced onto indoor pool walls and ceilings (auto-matched to scene by default).",
            ["_HeightAttenuation"] = "How quickly bounced light patterns fade out and soften higher up toward tall ceilings.",
            ["_EdgeSoftness"] = "Smooth fade margin near the outer walls of the 3D projector box so light patterns never cut off with a sharp line.",
            ["_NormalCutoff"] = "Prevents bounced ceiling/wall light patterns from projecting onto flat upward-facing dry floors around the pool deck.",
            ["_IndoorBounceStrength"] = "Base brightness of reflected pool light patterns driven by indoor ambient lighting even without direct sunlight.",
            ["_SunInfluence"] = "Extra boost to wall and ceiling water patterns when direct sunlight hits the pool surface.",
            ["_ZTest"] = "Advanced GPU depth test mode (managed automatically when switching Projector Placement Mode)."
        };

        private static readonly Dictionary<string, string> SectionExplanations = new Dictionary<string, string>
        {
            ["tinting_volume"] = "Controls shallow vs deep water colors, water clarity, wave peak sun-glow, and automatic color matching from your scene's Skybox and probes.",
            ["reflections"] = "Choose between fast Box-Projected Reflection Probes (best FPS) or VRChat's Full Planar Mirror (reflects avatars and world 1:1).",
            ["shadows_baked"] = "Dims water sparkles, floor caustics, and ceiling light patterns inside shadows, with 1-click baking for low-end PCs.",
            ["lut_basin"] = "Controls wave pattern scale, ripple height, and pool/lake water depth.",
            ["caustic_lut_basin"] = "Controls shimmering underwater floor light patterns, rainbow edge fringe, refraction bending, viscosity, and pool depth.",
            ["seabed_absorption"] = "Controls pool floor tile colors, waterline height, and underwater depth tint & distance fog.",
            ["projection_volume"] = "Controls how shimmering pool light bounces onto indoor walls, pillars, and ceilings above the waterline.",
            ["directional_wind"] = "Optional wind current direction. Turn off to keep water animated in place without drifting sideways.",
            ["wave_animation"] = "Optional wave motion speed and swirling chop detail. Turn off for completely still or frozen water.",
            ["dynamic_waves"] = "Optional interactive ripples, bow waves, and wakes from players, avatars, and moving objects.",
            ["dielectric_optics"] = "Physical liquid settings (Refraction Index and Viscosity defaulting to pure water) plus sun sparkle brightness and spread.",
            ["pipeline"] = "Advanced GPU culling, blending, render queue, and instancing controls."
        };

        public static bool TryGetExplanation(string propertyName, out string explanation)
        {
            if (string.IsNullOrEmpty(propertyName))
            {
                explanation = string.Empty;
                return false;
            }

            return PropertyExplanations.TryGetValue(propertyName, out explanation);
        }

        public static GUIContent GetContent(MaterialProperty prop)
        {
            if (prop == null) return GUIContent.none;
            string label = string.IsNullOrEmpty(prop.displayName) ? prop.name : prop.displayName;
            if (TryGetExplanation(prop.name, out string tip))
            {
                return new GUIContent(label, tip);
            }

            return new GUIContent(label, label);
        }

        public static GUIContent GetSectionContent(string sectionIdOrKey, string title)
        {
            if (!string.IsNullOrEmpty(sectionIdOrKey))
            {
                int dot = sectionIdOrKey.LastIndexOf('.');
                string id = dot >= 0 ? sectionIdOrKey.Substring(dot + 1) : sectionIdOrKey;
                if (SectionExplanations.TryGetValue(id, out string tip))
                {
                    return new GUIContent(title, tip);
                }
            }

            return new GUIContent(title, title);
        }
    }
}
