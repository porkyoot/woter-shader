using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Is.Pig.WoterShoder.Editor
{
    /// <summary>
    /// Bakes the static 4-channel water surface-gradient and Snell caustic LUT into a linear,
    /// seamless-tiling, mipmapped RGBA32 texture asset for PC VR and Meta Quest.
    /// </summary>
    public static class WoterDistortionLutBaker
    {
        public const string DefaultLutFileName = "WoterDistortionLUT.png";

        [MenuItem("Tools/WoterShoder/Bake Static Distortion LUT (512x512)")]
        public static void BakeDefaultMenu()
        {
            BakeDefaultPackageLut();
        }

        public static Texture2D BakeDefaultPackageLut()
        {
            string assetPath = ResolveDefaultLutAssetPath();
            return BakeToAssetPath(assetPath, LutBakeSettings.Default);
        }

        public static string ResolveDefaultLutAssetPath()
        {
            Shader shader = Shader.Find(WoterCompanionMaterialLocator.SurfaceShaderName);
            string shaderPath = shader != null ? AssetDatabase.GetAssetPath(shader) : string.Empty;
            if (!string.IsNullOrEmpty(shaderPath))
            {
                string shaderDir = Path.GetDirectoryName(shaderPath) ?? string.Empty;
                string pkgRoot = Path.GetDirectoryName(shaderDir) ?? "Assets";
                return Path.Combine(pkgRoot, "Textures", DefaultLutFileName).Replace('\\', '/');
            }

            return "Packages/is.pig.woter-shoder/Textures/" + DefaultLutFileName;
        }

        public static Color32[] SynthesizePixels(LutBakeSettings settings)
        {
            EulerianWaveGrid wave = GerstnerEulerianSampler.SynthesizeEulerianGrid(settings);
            float[] caustics = SnellCausticIntegrator.ComputeCausticIrradiance(wave, settings);
            return SnellCausticIntegrator.PackLutPixels(wave, caustics, settings);
        }

        public static Texture2D CreateInMemoryLutTexture(Color32[] pixels, int resolution)
        {
            if (pixels == null || pixels.Length != resolution * resolution)
            {
                throw new ArgumentException("Pixel buffer size must match resolution^2.");
            }

            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, mipChain: true, linear: true)
            {
                name = "WoterDistortionLUT_Runtime",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: false);
            return tex;
        }

        public static Texture2D BakeToAssetPath(string assetPath, LutBakeSettings settings)
        {
            Color32[] pixels = SynthesizePixels(settings);
            int res = settings.Resolution;
            Texture2D temp = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false, linear: true);
            byte[] pngBytes;
            try
            {
                temp.SetPixels32(pixels);
                temp.Apply(false, false);
                pngBytes = temp.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }

            WriteAndImportLinearLut(assetPath, pngBytes);
            Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            Debug.Log($"[WoterShoder] Baked {res}x{res} Distortion LUT -> {assetPath}");
            return imported;
        }

        private static void WriteAndImportLinearLut(string assetPath, byte[] pngBytes)
        {
            string diskPath = ResolvePhysicalDiskPath(assetPath);
            string dir = Path.GetDirectoryName(diskPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(diskPath, pngBytes);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 2048;

            ConfigurePlatformRgba32(importer, "DefaultTexturePlatform");
            ConfigurePlatformRgba32(importer, "Standalone");
            ConfigurePlatformRgba32(importer, "Android");
            importer.SaveAndReimport();
        }

        private static string ResolvePhysicalDiskPath(string assetPath)
        {
            UnityEditor.PackageManager.PackageInfo pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            if (pkg != null)
            {
                string prefix = "Packages/" + pkg.name + "/";
                if (assetPath.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return Path.Combine(pkg.resolvedPath, assetPath.Substring(prefix.Length));
                }
            }

            return Path.GetFullPath(assetPath);
        }

        private static void ConfigurePlatformRgba32(TextureImporter importer, string platformName)
        {
            TextureImporterPlatformSettings ps = importer.GetPlatformTextureSettings(platformName);
            ps.overridden = platformName != "DefaultTexturePlatform";
            ps.maxTextureSize = 2048;
            ps.textureCompression = TextureImporterCompression.Uncompressed;
            ps.format = TextureImporterFormat.RGBA32;
            importer.SetPlatformTextureSettings(ps);
        }
    }
}
