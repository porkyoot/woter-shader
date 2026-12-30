using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterShadowsAccordionSectionTests
    {
        [Test]
        public void SetAndGetShadowMode_UpdatesKeywordsexclusivelyAndDescribesAllFourModes()
        {
            Material mat = new Material(Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName));
            try
            {
                WoterShadowMode[] modes =
                {
                    WoterShadowMode.Off,
                    WoterShadowMode.Realtime,
                    WoterShadowMode.Baked,
                    WoterShadowMode.RealtimeAndBaked
                };

                for (int i = 0; i < modes.Length; i++)
                {
                    WoterShadowsAccordionSection.SetShadowMode(mat, modes[i]);
                    Assert.AreEqual(modes[i], WoterShadowsAccordionSection.GetShadowMode(mat));
                    Assert.IsNotEmpty(WoterShadowsAccordionSection.DescribeMode(modes[i]));
                }
            }
            finally
            {
                Object.DestroyImmediate(mat);
            }
        }
    }
}
