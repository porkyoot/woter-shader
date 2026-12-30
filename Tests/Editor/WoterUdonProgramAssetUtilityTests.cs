using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterUdonProgramAssetUtilityTests
    {
        [Test]
        public void AddValidUdonSharpComponent_SafelyReturnsNullWithoutRawProxyWhenUdonSharpIsAbsent()
        {
            GameObject go = new GameObject("TestUdonProgramHost");
            try
            {
                Component added = WoterUdonProgramAssetUtility.AddValidUdonSharpComponent(go, typeof(WoterAdaptiveQualityController));
                if (!WoterPigUiUdonBinder.IsCoreUdonAvailable())
                {
                    Assert.IsNull(added, "Must never attach an invalid raw proxy when UdonSharp is unavailable.");
                }

                StringAssert.Contains("UdonSharpProgramAsset", WoterUdonProgramAssetUtility.ProgramAssetTypeName);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
