using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterRealtimeSunShadowMapTests
    {
        [Test]
        public void RealtimeSunShadowMap_SkipsRedundantDrawsWhenSunIsStationaryAndRefreshesOnSunRotation()
        {
            GameObject root = new GameObject("__TestRtSunShadowRoot__");
            try
            {
                GameObject sunGo = new GameObject("TestSun");
                sunGo.transform.SetParent(root.transform, false);
                sunGo.transform.rotation = Quaternion.Euler(45.0f, 30.0f, 0.0f);
                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;

                WoterRealtimeSunShadowMap map = root.AddComponent<WoterRealtimeSunShadowMap>();
                map.ExplicitSunLight = sun;
                map.ForceRenderNow();

                Assert.IsNotNull(map.ShadowTexture);
                int rendersAfterFirst = map.TotalShadowRenders;
                Assert.GreaterOrEqual(rendersAfterFirst, 1);

                // Stationary sun in EditMode must trigger 0 extra shadow passes.
                map.SendMessage("LateUpdate");
                Assert.AreEqual(rendersAfterFirst, map.TotalShadowRenders);

                // Rotating the sun must mark the shadow map dirty and re-render automatically.
                sunGo.transform.rotation = Quaternion.Euler(52.0f, 88.0f, 0.0f);
                map.SendMessage("LateUpdate");
                Assert.AreEqual(rendersAfterFirst + 1, map.TotalShadowRenders);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
