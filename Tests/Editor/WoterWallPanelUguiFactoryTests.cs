using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterWallPanelUguiFactoryTests
    {
        [Test]
        public void CreateWallBoardAndWidgets_GeneratesVisibleBackingCanvasAndInteractiveControls()
        {
            GameObject root = new GameObject("TestWallBoardRoot");
            try
            {
                RectTransform canvasRt = WoterWallPanelUguiFactory.CreateWallBoardAndCanvas(root.transform, null, out Text status);
                Assert.IsNotNull(canvasRt);
                Assert.IsNotNull(status);
                Assert.IsNotNull(root.transform.Find("PanelBacking_Chassis"));

                Slider sl = WoterWallPanelUguiFactory.CreateLabeledSlider(canvasRt, new WoterPanelWidgetSpec("Sl", "Test", Vector2.zero, new Vector2(300.0f, 60.0f), Color.cyan), 0.75f);
                Toggle tg = WoterWallPanelUguiFactory.CreateLabeledToggle(canvasRt, new WoterPanelWidgetSpec("Tg", "Auto", Vector2.zero, new Vector2(140.0f, 40.0f), Color.green), true);
                Button bt = WoterWallPanelUguiFactory.CreateLabeledButton(canvasRt, new WoterPanelWidgetSpec("Bt", "Reset", Vector2.zero, new Vector2(100.0f, 40.0f), Color.blue));

                Assert.AreEqual(0.75f, sl.value, 1e-4f);
                Assert.IsTrue(tg.isOn);
                Assert.IsNotNull(bt.targetGraphic);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
