using UnityEngine;

namespace Is.Pig.WoterShoder
{
    /// <summary>
    /// Reskinnable theme and modular control-replacement asset for WoterShoder's PiGUI 3D Control Console.
    /// Swap any material, accent color, or atom prefab slot to restyle or replace controls with zero code changes.
    /// </summary>
    [CreateAssetMenu(fileName = "WoterControlSkinProfile", menuName = "WoterShoder/Control Console Skin Profile")]
    public sealed class WoterControlSkinProfile : ScriptableObject
    {
        [Header("Console Material Overrides (Optional — Leave Empty for Default PiGUI Look)")]
        public Material ChassisMaterial;
        public Material PadMaterial;
        public Material TrimNeonMaterial;

        [Header("Accent Colors")]
        public Color LedTextAccent = new Color(0.56f, 0.96f, 1.00f, 1.0f);
        public Color BadgeIconTint = new Color(0.10f, 0.14f, 0.30f, 1.0f);
        public Color SwitchOffColor = new Color(0.42f, 0.48f, 0.68f, 1.0f);
        public Color SwitchOnColor = new Color(0.36f, 0.95f, 0.88f, 1.0f);

        [Header("Control Prefab Overrides (Drop Any Custom Prefab to Replace PiGUI Atoms)")]
        public GameObject ConsoleFrameOverride;
        public GameObject SliderAtomOverride;
        public GameObject SwitchAtomOverride;
        public GameObject ButtonAtomOverride;
        public GameObject LedLabelAtomOverride;
        public GameObject BadgeLabelAtomOverride;

        public GameObject ResolvePrefab(GameObject overridePrefab, GameObject defaultPigUiPrefab)
        {
            return overridePrefab != null ? overridePrefab : defaultPigUiPrefab;
        }
    }
}
