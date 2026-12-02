using System.IO;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public static class TextureMapGenMaterialBuilder
    {
        public static string CreateURPLitMaterial(
            string outputDirectory,
            string materialName,
            Texture2D albedo,
            Texture2D normal,
            Texture2D urpPackedMap,
            TextureMapGenGenerationHistory history,
            out string error)
        {
            error = null;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
            {
                error = "URP Lit shader was not found. The URP material was not created.";
                Debug.LogWarning("[Texture Map Gen] " + error);
                return null;
            }

            Material material = new Material(shader);
            material.name = materialName;

            AssignCommonSurfaceTextures(material, albedo, normal);

            if (urpPackedMap != null)
            {
                if (material.HasProperty("_MetallicGlossMap"))
                {
                    material.SetTexture("_MetallicGlossMap", urpPackedMap);
                }

                if (material.HasProperty("_OcclusionMap"))
                {
                    material.SetTexture("_OcclusionMap", urpPackedMap);
                }

                if (material.HasProperty("_WorkflowMode"))
                {
                    material.SetFloat("_WorkflowMode", 1.0f);
                }

                if (material.HasProperty("_Metallic"))
                {
                    material.SetFloat("_Metallic", 1.0f);
                }

                if (material.HasProperty("_Smoothness"))
                {
                    material.SetFloat("_Smoothness", 1.0f);
                }

                if (material.HasProperty("_GlossMapScale"))
                {
                    material.SetFloat("_GlossMapScale", 1.0f);
                }

                if (material.HasProperty("_SmoothnessTextureChannel"))
                {
                    material.SetFloat("_SmoothnessTextureChannel", 0.0f);
                }

                if (material.HasProperty("_OcclusionStrength"))
                {
                    material.SetFloat("_OcclusionStrength", 1.0f);
                }

                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.EnableKeyword("_METALLICGLOSSMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
            }

            return SaveMaterialAsset(outputDirectory, materialName, material, history, out error);
        }

        public static string CreateHDRPLitMaterial(
            string outputDirectory,
            string materialName,
            Texture2D albedo,
            Texture2D normal,
            Texture2D hdrpMaskMap,
            TextureMapGenGenerationHistory history,
            out string error)
        {
            error = null;

            Shader shader = Shader.Find("HDRP/Lit");

            if (shader == null)
            {
                error = "HDRP Lit shader was not found. The HDRP material was not created.";
                Debug.LogWarning("[Texture Map Gen] " + error);
                return null;
            }

            Material material = new Material(shader);
            material.name = materialName;

            AssignCommonSurfaceTextures(material, albedo, normal);

            if (hdrpMaskMap != null)
            {
                if (material.HasProperty("_MaskMap"))
                {
                    material.SetTexture("_MaskMap", hdrpMaskMap);
                }

                if (material.HasProperty("_Metallic"))
                {
                    material.SetFloat("_Metallic", 1.0f);
                }

                if (material.HasProperty("_Smoothness"))
                {
                    material.SetFloat("_Smoothness", 1.0f);
                }

                SetFloatIfExists(material, "_MetallicRemapMin", 0.0f);
                SetFloatIfExists(material, "_MetallicRemapMax", 1.0f);
                SetFloatIfExists(material, "_AORemapMin", 0.0f);
                SetFloatIfExists(material, "_AORemapMax", 1.0f);
                SetFloatIfExists(material, "_SmoothnessRemapMin", 0.0f);
                SetFloatIfExists(material, "_SmoothnessRemapMax", 1.0f);

                material.EnableKeyword("_MASKMAP");
            }

            return SaveMaterialAsset(outputDirectory, materialName, material, history, out error);
        }

        private static void AssignCommonSurfaceTextures(
            Material material,
            Texture2D albedo,
            Texture2D normal)
        {
            if (material == null)
            {
                return;
            }

            if (albedo != null)
            {
                if (material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", albedo);
                }

                if (material.HasProperty("_BaseColorMap"))
                {
                    material.SetTexture("_BaseColorMap", albedo);
                }

                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", albedo);
                }
            }

            if (normal != null)
            {
                if (material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", normal);
                }

                if (material.HasProperty("_NormalMap"))
                {
                    material.SetTexture("_NormalMap", normal);
                }

                if (material.HasProperty("_BumpScale"))
                {
                    material.SetFloat("_BumpScale", 1.0f);
                }

                if (material.HasProperty("_NormalScale"))
                {
                    material.SetFloat("_NormalScale", 1.0f);
                }

                material.EnableKeyword("_NORMALMAP");
            }
        }

        private static void SetFloatIfExists(Material material, string propertyName, float value)
        {
            if (material != null && material.HasProperty(propertyName))
            {
                material.SetFloat(propertyName, value);
            }
        }

        private static string SaveMaterialAsset(
            string outputDirectory,
            string materialName,
            Material material,
            TextureMapGenGenerationHistory history,
            out string error)
        {
            error = null;

            if (material == null)
            {
                error = "Material asset creation failed because the material instance was null.";
                return null;
            }

            if (!TextureMapGenGUIUtility.TryNormalizeProjectAssetPath(outputDirectory, out string normalizedDirectory))
            {
                error = "Material output directory must be inside Assets/.";
                Object.DestroyImmediate(material);
                return null;
            }

            normalizedDirectory = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                normalizedDirectory,
                TextureMapGenGUIUtility.DefaultGeneratedPath
            );

            if (!TextureMapGenGUIUtility.EnsureAssetFolderExists(normalizedDirectory, history))
            {
                error = "Could not create material output directory: " + normalizedDirectory;
                Object.DestroyImmediate(material);
                return null;
            }

            string safeName = TextureMapGenGUIUtility.SanitizeFileName(materialName);

            if (string.IsNullOrEmpty(safeName))
            {
                safeName = "TextureMapGen_Material";
            }

            string path = Path.Combine(normalizedDirectory, safeName + ".mat").Replace("\\", "/");
            path = AssetDatabase.GenerateUniqueAssetPath(path);

            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            history?.RecordAsset(path);

            return path;
        }
    }
}