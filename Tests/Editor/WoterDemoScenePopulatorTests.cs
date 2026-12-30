using NUnit.Framework;
using UnityEngine;
using Is.Pig.WoterShoder.Editor;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterDemoScenePopulatorTests
    {
        [Test]
        public void PopulateActiveScene_SpawnsWalkableDeckRampAndWaterPlaneIdempotently()
        {
            GameObject first = WoterDemoScenePopulator.PopulateActiveScene(saveScene: false);
            try
            {
                Assert.IsNotNull(first);
                Transform water = first.transform.Find("WoterBodyPlane");
                Transform deck = first.transform.Find("ShorelineDeck");
                Transform ramp = first.transform.Find("WalkInUnderwaterRamp");

                Assert.IsNotNull(water);
                Assert.IsNotNull(deck);
                Assert.IsNotNull(ramp);
                Assert.AreEqual(WoterDemoScenePopulator.WaterLevelY, water.localPosition.y, 1e-4f);
                Assert.IsNotNull(deck.GetComponent<BoxCollider>());
                Assert.IsNotNull(ramp.GetComponent<BoxCollider>());

                GameObject second = WoterDemoScenePopulator.PopulateActiveScene(saveScene: false);
                try
                {
                    Assert.IsTrue(first == null, "Re-populating must replace previous showcase root cleanly.");
                    Assert.IsNotNull(second);
                }
                finally
                {
                    if (second != null) Object.DestroyImmediate(second);
                }
            }
            finally
            {
                if (first != null) Object.DestroyImmediate(first);
            }
        }
    }
}
