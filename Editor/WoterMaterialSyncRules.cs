using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Declarative property & keyword-toggle synchronization rules shared across
    /// Surface, Underwater Caustic Floor, and Indoor Pool Pattern Projector materials.
    /// </summary>
    public static class WoterMaterialSyncRules
    {
        public readonly struct KeywordToggleSpec
        {
            public readonly string Prop;
            public readonly string Keyword;

            public KeywordToggleSpec(string prop, string keyword)
            {
                Prop = prop;
                Keyword = keyword;
            }
        }

        public static readonly KeywordToggleSpec[] SharedKeywordToggles =
        {
            new KeywordToggleSpec(WoterMaterialSyncService.EnableAnimationProp, WoterMaterialSyncService.AnimationKeyword),
            new KeywordToggleSpec(WoterMaterialSyncService.EnableDynamicWavesProp, WoterMaterialSyncService.DynamicWavesKeyword)
        };

        public static readonly string[] SharedTextureProperties =
        {
            WoterMaterialSyncService.LutTextureProp,
            WoterShadowsAccordionSection.BakedShadowMapProp
        };

        public static readonly string[] SharedVectorProperties =
        {
            WoterShadowsAccordionSection.BakedShadowBoundsProp
        };

        public static readonly string[] SharedFloatProperties =
        {
            "_LutMaxSlope",
            "_WaveTiling",
            "_RippleStrength",
            "_EnableWind",
            "_WindAngleDeg",
            "_BasinDepth",
            "_WaterIOR",
            "_Viscosity",
            "_WaveSpeed",
            "_DynamicWaveStrength",
            "_ShadowStrength"
        };

        public static bool BothHave(Material a, Material b, string prop)
        {
            return a.HasProperty(prop) && b.HasProperty(prop);
        }

        public static void CopySharedTexturesAndVectors(Material source, Material target)
        {
            for (int i = 0; i < SharedTextureProperties.Length; i++)
            {
                string prop = SharedTextureProperties[i];
                if (BothHave(source, target, prop)) target.SetTexture(prop, source.GetTexture(prop));
            }

            for (int i = 0; i < SharedVectorProperties.Length; i++)
            {
                string prop = SharedVectorProperties[i];
                if (BothHave(source, target, prop)) target.SetVector(prop, source.GetVector(prop));
            }

            if (BothHave(source, target, WoterShadowsAccordionSection.ShadowModeProp))
            {
                WoterShadowsAccordionSection.SetShadowMode(target, WoterShadowsAccordionSection.GetShadowMode(source));
            }
        }

        public static bool AreTexturesVectorsAndShadowsEqual(Material first, Material second)
        {
            for (int i = 0; i < SharedTextureProperties.Length; i++)
            {
                string p = SharedTextureProperties[i];
                if (BothHave(first, second, p) && first.GetTexture(p) != second.GetTexture(p)) return false;
            }

            for (int i = 0; i < SharedVectorProperties.Length; i++)
            {
                string p = SharedVectorProperties[i];
                if (BothHave(first, second, p) && Vector4.Distance(first.GetVector(p), second.GetVector(p)) > 1e-3f) return false;
            }

            if (BothHave(first, second, WoterShadowsAccordionSection.ShadowModeProp)
                && WoterShadowsAccordionSection.GetShadowMode(first) != WoterShadowsAccordionSection.GetShadowMode(second))
            {
                return false;
            }

            return true;
        }

        public static bool AreKeywordTogglesEqual(Material first, Material second)
        {
            for (int i = 0; i < SharedKeywordToggles.Length; i++)
            {
                KeywordToggleSpec toggle = SharedKeywordToggles[i];
                if (!BothHave(first, second, toggle.Prop)) continue;
                bool a = WoterMaterialSyncService.IsKeywordToggleEnabled(first, toggle.Prop, toggle.Keyword);
                bool b = WoterMaterialSyncService.IsKeywordToggleEnabled(second, toggle.Prop, toggle.Keyword);
                if (a != b) return false;
            }

            return true;
        }

        public static bool AreSharedFloatsEqual(Material first, Material second)
        {
            for (int i = 0; i < SharedFloatProperties.Length; i++)
            {
                string prop = SharedFloatProperties[i];
                if (!BothHave(first, second, prop)) continue;
                if (Mathf.Abs(first.GetFloat(prop) - second.GetFloat(prop)) > 1e-4f) return false;
            }

            return true;
        }

        public static void SyncActiveWaveFieldViscosity(Material surface)
        {
            WoterDynamicWaveField field = WoterDynamicWaveField.ActiveField;
            if (field == null || surface == null || !surface.HasProperty("_Viscosity")) return;
            DynamicWaveParams cfg = field.WaveParams;
            cfg.Viscosity = surface.GetFloat("_Viscosity");
            field.WaveParams = cfg;
            UnityEditor.EditorUtility.SetDirty(field);
        }
    }
}
