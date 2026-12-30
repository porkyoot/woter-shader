using System;
using NUnit.Framework;
using UnityEngine;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class LutBakeSettingsTests
    {
        [Test]
        public void DefaultSettings_ArePowerOfTwoAndPhysicallyValid()
        {
            LutBakeSettings cfg = LutBakeSettings.Default;

            Assert.AreEqual(512, cfg.Resolution);
            Assert.AreEqual(1.3333f, cfg.WaterIor, 1e-4f);
            Assert.Greater(cfg.MaxEncodedSlope, cfg.TargetPeakSlope);
            Assert.Greater(cfg.CapillaryCutoffCycles, cfg.PeakWaveCycles);
            Assert.Greater(cfg.MaxCausticIrradiance, 1.5f);
        }

        [Test]
        public void Constructor_RejectsNonPowerOfTwoResolution()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => LutBakeSettings.WithResolution(100));
            Assert.Throws<ArgumentOutOfRangeException>(() => LutBakeSettings.WithResolution(8));
        }

        [Test]
        public void Constructor_ClampsOutOfBoundsOpticsAndSlopeRanges()
        {
            LutBakeSettings cfg = new LutBakeSettings(
                new Vector2Int(64, 7),
                new Vector4(0.1f, 0.2f, 1.2f, 5.0f),
                new Vector3(0.4f, 0.1f, 2.0f),
                new Vector3(0.5f, -3.0f, 0.2f));

            Assert.GreaterOrEqual(cfg.PeakWaveCycles, 1.0f);
            Assert.GreaterOrEqual(cfg.CapillaryCutoffCycles, cfg.PeakWaveCycles + 1.0f);
            Assert.LessOrEqual(cfg.WindAnisotropy, 1.0f);
            Assert.Greater(cfg.MaxEncodedSlope, cfg.TargetPeakSlope);
            Assert.GreaterOrEqual(cfg.WaterIor, 1.05f);
            Assert.Greater(cfg.CausticOpticalDepth, 0.0f);
        }
    }
}
