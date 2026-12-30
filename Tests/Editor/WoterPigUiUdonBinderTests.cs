using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPigUiUdonBinderTests
    {
        [Test]
        public void SetFieldAndResolveBacking_AssignsSerializedFieldsSafelyWithoutHardUdonDependency()
        {
            GameObject go = new GameObject("TestBinderTarget");
            GameObject proj = new GameObject("TestBinderProj");
            try
            {
                WoterAdaptiveQualityController ctrl = go.AddComponent<WoterAdaptiveQualityController>();
                WoterPigUiUdonBinder.SetField(ctrl, "_projectorObject", proj);
                Assert.AreSame(ctrl, WoterPigUiUdonBinder.ResolveBackingUdon(ctrl));
                Assert.IsNull(WoterPigUiUdonBinder.FindPigUiComponent(go));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(proj);
            }
        }
    }
}
