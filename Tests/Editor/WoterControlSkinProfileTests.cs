using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterControlSkinProfileTests
    {
        [Test]
        public void ResolvePrefab_UsesCustomOverrideWhenProvidedAndFallsBackToDefaultPigUiAtom()
        {
            WoterControlSkinProfile skin = ScriptableObject.CreateInstance<WoterControlSkinProfile>();
            GameObject defaultAtom = new GameObject("DefaultPigUiSlider");
            GameObject customAtom = new GameObject("CustomReskinnedSlider");
            try
            {
                Assert.AreSame(defaultAtom, skin.ResolvePrefab(skin.SliderAtomOverride, defaultAtom));
                skin.SliderAtomOverride = customAtom;
                Assert.AreSame(customAtom, skin.ResolvePrefab(skin.SliderAtomOverride, defaultAtom));
                Assert.Greater(skin.LedTextAccent.b, 0.8f);
            }
            finally
            {
                Object.DestroyImmediate(skin);
                Object.DestroyImmediate(defaultAtom);
                Object.DestroyImmediate(customAtom);
            }
        }
    }
}
