using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPigUiConsoleBuilderTests
    {
        [Test]
        public void BuildConsolePrefab_CreatesReskinnableConsoleWithPerformanceSliderAutoFpsAndFineControls()
        {
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            GameObject prefab = WoterPigUiConsoleBuilder.BuildConsolePrefab(pkgRoot, null);
            Assert.IsNotNull(prefab);

            StringAssert.EndsWith("Prefabs/WoterControlConsole.prefab", AssetDatabase.GetAssetPath(prefab));
            Assert.IsNotNull(prefab.GetComponent<WoterAdaptiveQualityController>());

            Transform deck = prefab.transform.Find("ControlDeck");
            if (deck == null) deck = prefab.transform.Find("ConsoleChassis/ControlDeck");
            Assert.IsNotNull(deck);
            Assert.IsNotNull(deck.Find("Slider_PerformanceProfile"));
            Assert.IsNotNull(deck.Find("Switch_Auto40Fps"));
            Assert.IsNotNull(deck.Find("Slider_RefractionIOR"));
            Assert.IsNotNull(deck.Find("Slider_LiquidViscosity"));
        }
    }
}
