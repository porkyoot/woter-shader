using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDynamicWaveDemoBuilderTests
    {
        [Test]
        public void SpawnShowcaseWaveSystem_CreatesBoundedFieldAndOrbitingInteractorBuoy()
        {
            GameObject root = new GameObject("__TestDemoWaveRoot__");
            try
            {
                WoterDynamicWaveField field = WoterDynamicWaveDemoBuilder.SpawnShowcaseWaveSystem(
                    root.transform, -0.15f, persistAssets: false);

                Assert.IsNotNull(field);
                Assert.AreEqual(96, field.Resolution);
                Assert.AreEqual(-0.15f, field.WaterSurfaceY, 1e-4f);

                WoterWaveInteractor buoy = root.GetComponentInChildren<WoterWaveInteractor>();
                Assert.IsNotNull(buoy);
                Assert.AreEqual(WoterDynamicWaveDemoBuilder.WakeBuoyObjectName, buoy.gameObject.name);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
