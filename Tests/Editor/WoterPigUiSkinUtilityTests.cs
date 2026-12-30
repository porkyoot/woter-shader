using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPigUiSkinUtilityTests
    {
        [Test]
        public void ApplySkinToConsole_OverridesNamedChassisAndPadMaterialsCleanly()
        {
            GameObject root = new GameObject("TestSkinConsole");
            GameObject chassis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chassis.name = "ConfigConsole_Chassis";
            chassis.transform.SetParent(root.transform, false);

            Material customMat = new Material(Shader.Find("Standard"));
            WoterControlSkinProfile skin = ScriptableObject.CreateInstance<WoterControlSkinProfile>();
            skin.ChassisMaterial = customMat;

            try
            {
                int touched = WoterPigUiSkinUtility.ApplySkinToConsole(root, skin);
                Assert.AreEqual(1, touched);
                Assert.AreSame(customMat, chassis.GetComponent<Renderer>().sharedMaterial);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(customMat);
                Object.DestroyImmediate(skin);
            }
        }
    }
}
