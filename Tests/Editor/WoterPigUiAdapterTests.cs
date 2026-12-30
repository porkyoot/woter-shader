using System.IO;
using Is.Pig.WoterShoder.Editor;
using NUnit.Framework;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Is.Pig.WoterShoder.Tests.Editor
{
    public sealed class WoterPigUiAdapterTests
    {
        [Test]
        public void OptionalPigUiAdapter_IsIsolatedBehindVersionDefineWithoutBreakingNonPigUiProjects()
        {
            StringAssert.Contains("Is.Pig.WoterShoder.Udon.PigUi", WoterPigUiUdonBinder.PigUiAdapterTypeName);
            string pkgRoot = WoterPrefabBuilder.ResolvePackageAssetRoot();
            PackageInfo pkg = PackageInfo.FindForAssetPath(pkgRoot);
            string diskRoot = pkg != null ? pkg.resolvedPath : Path.GetFullPath(pkgRoot);

            string pkgJson = File.ReadAllText(Path.Combine(diskRoot, "package.json"));
            StringAssert.DoesNotContain("is.pig.ui", pkgJson, "is.pig.ui must remain strictly optional in package.json.");

            string udonAsmdef = File.ReadAllText(Path.Combine(diskRoot, "Udon", "Is.Pig.WoterShoder.Udon.asmdef"));
            StringAssert.DoesNotContain("Is.Pig.Ui", udonAsmdef, "Core Udon asmdef must have zero hard dependency on is.pig.ui.");

            string pigUiAsmdef = File.ReadAllText(Path.Combine(diskRoot, "Udon", "PigUi", "Is.Pig.WoterShoder.Udon.PigUi.asmdef"));
            StringAssert.Contains("WOTER_HAS_PIGUI", pigUiAsmdef);
        }
    }
}
