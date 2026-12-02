using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public static class TextureMapGenAssetWriter
    {
        public static string ResolveOutputDirectory(
            TextureMapGenOutputSettings settings,
            TextureMapGenGenerationHistory history)
        {
            if (settings == null)
            {
                settings = new TextureMapGenOutputSettings();
            }

            string outputPath = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                settings.OutputPath,
                TextureMapGenGUIUtility.DefaultGeneratedPath
            );

            if (settings.AppendTimestampFolder)
            {
                outputPath = Path.Combine(outputPath, DateTime.Now.ToString("yyyyMMdd_HHmmss")).Replace("\\", "/");
            }

            if (!TextureMapGenGUIUtility.EnsureAssetFolderExists(outputPath, history))
            {
                return null;
            }

            return outputPath;
        }
        public static string BuildURPLitPackedFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_URPLitPacked");
        }

        public static string BuildHDRPMaskMapFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_HDRPMaskMap");
        }

        public static string BuildURPLitMaterialFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_URPLit");
        }

        public static string BuildHDRPLitMaterialFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_HDRPLit");
        }
        public static string SaveTextureAsPng(
       Texture2D texture,
       string outputDirectory,
       string filenameWithoutExtension,
       bool isNormalMap,
       bool isSRGB,
       TextureMapGenGenerationHistory history,
       bool skipExistingFiles)
        {
            if (texture == null)
            {
                Debug.LogError("[Texture Map Gen] Save failed because the texture is null.");
                return null;
            }

            if (!TextureMapGenGUIUtility.TryNormalizeProjectAssetPath(outputDirectory, out string normalizedDirectory))
            {
                Debug.LogError("[Texture Map Gen] Output directory must be inside Assets/: " + outputDirectory);
                return null;
            }

            normalizedDirectory = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                normalizedDirectory,
                TextureMapGenGUIUtility.DefaultGeneratedPath
            );

            if (!TextureMapGenGUIUtility.EnsureAssetFolderExists(normalizedDirectory, history))
            {
                Debug.LogError("[Texture Map Gen] Could not create output directory: " + normalizedDirectory);
                return null;
            }

            string safeName = TextureMapGenGUIUtility.SanitizeFileName(filenameWithoutExtension);

            if (string.IsNullOrEmpty(safeName))
            {
                safeName = "TextureMapGen_Output";
            }

            string assetPath = Path.Combine(normalizedDirectory, safeName + ".png").Replace("\\", "/");
            string absolutePath = TextureMapGenGUIUtility.AssetPathToAbsolutePath(assetPath);

            if (skipExistingFiles && File.Exists(absolutePath))
            {
                Debug.Log("[Texture Map Gen] Skipped existing file: " + assetPath);
                return assetPath;
            }

            if (!skipExistingFiles)
            {
                assetPath = AssetDatabase.GenerateUniqueAssetPath(assetPath);
                absolutePath = TextureMapGenGUIUtility.AssetPathToAbsolutePath(assetPath);
            }

            if (File.Exists(absolutePath))
            {
                FileAttributes attributes = File.GetAttributes(absolutePath);

                if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
                {
                    Debug.LogError(
                        "[Texture Map Gen] Save failed because the output file is read-only. " +
                        "The tool will not clear read-only attributes automatically: " + assetPath
                    );

                    return null;
                }
            }

            byte[] bytes = texture.EncodeToPNG();

            if (bytes == null || bytes.Length == 0)
            {
                Debug.LogError("[Texture Map Gen] PNG encoding failed for: " + safeName);
                return null;
            }

            try
            {
                File.WriteAllBytes(absolutePath, bytes);

                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

                bool importConfigured = TextureMapGenGUIUtility.EnforceTextureImportSettings(
                    assetPath,
                    isNormalMap,
                    isSRGB
                );

                if (!importConfigured)
                {
                    Debug.LogWarning("[Texture Map Gen] Texture was saved, but importer settings could not be fully verified: " + assetPath);
                }

                history?.RecordAsset(assetPath);

                return assetPath;
            }
            catch (Exception ex)
            {
                Debug.LogError("[Texture Map Gen] Failed to save texture to " + assetPath + ": " + ex.Message);
                return null;
            }
        }
        public static string BuildHeightEstimateFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_HeightEstimate");
        }
        public static string BuildNormalFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_Normal");
        }
        public static string BuildProcessedNormalFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_ProcessedNormal");
        }
        public static string BuildSmoothnessFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_Smoothness");
        }

        public static string BuildCavityAOFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_AOEstimate");
        }
        public static string BuildMetallicFilename(string baseName, string outputSuffix)
        {
            return BuildGeneratedFilename(baseName, outputSuffix, "_Metallic");
        }
        private static string BuildGeneratedFilename(string baseName, string outputSuffix, string mapSuffix)
        {
            string cleanBase = TextureMapGenGUIUtility.SanitizeFileName(baseName);

            if (string.IsNullOrEmpty(cleanBase))
            {
                cleanBase = "TextureMap";
            }

            string cleanSuffix = outputSuffix ?? "";

            if (!string.IsNullOrEmpty(cleanSuffix))
            {
                cleanSuffix = TextureMapGenGUIUtility.SanitizeFileName(cleanSuffix);

                if (!string.IsNullOrEmpty(cleanSuffix) && !cleanSuffix.StartsWith("_", StringComparison.Ordinal))
                {
                    cleanSuffix = "_" + cleanSuffix;
                }
            }

            if (string.IsNullOrEmpty(mapSuffix))
            {
                mapSuffix = "_Map";
            }

            if (!mapSuffix.StartsWith("_", StringComparison.Ordinal))
            {
                mapSuffix = "_" + mapSuffix;
            }

            return cleanBase + cleanSuffix + mapSuffix;
        }
    }
}