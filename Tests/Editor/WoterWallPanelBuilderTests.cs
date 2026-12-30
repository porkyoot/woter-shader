using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterWallPanelBuilderTests
    {
        [Test]
        public void BuildWallPanelPrefab_CreatesWallMountableCanvasWithPerformanceSliderAndFineControls()
        {
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            GameObject prefab = WoterWallPanelBuilder.BuildWallPanelPrefab(pkgRoot, null);
            Assert.IsNotNull(prefab);

            StringAssert.EndsWith("Prefabs/WoterWallControlPanel.prefab", AssetDatabase.GetAssetPath(prefab));
            Assert.IsNotNull(prefab.GetComponentInChildren<Canvas>());
            Assert.IsNotNull(prefab.GetComponentInChildren<MeshRenderer>());
            Assert.GreaterOrEqual(prefab.GetComponentsInChildren<Slider>(true).Length, 5);
            Assert.GreaterOrEqual(prefab.GetComponentsInChildren<Toggle>(true).Length, 6);
            Assert.GreaterOrEqual(prefab.GetComponentsInChildren<Button>(true).Length, 1);
        }
    }
}
