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

        public static readonly string[] SharedFloatProperties =
        {
            "_LutMaxSlope",
            "_WaveTiling",
            "_RippleStrength",
            "_EnableWind",
            "_WindAngleDeg",
            "_BasinDepth",
            "_WaterIOR",
            "_WaveSpeed",
            "_DynamicWaveStrength"
        };

        public static bool BothHave(Material a, Material b, string prop)
        {
            return a.HasProperty(prop) && b.HasProperty(prop);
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
    }
}
