using System;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public enum TextureMapGenInputRole
    {
        Unknown,
        Albedo,
        Normal
    }
    public enum TextureMapGenInputStructure
    {
        None,
        AlbedoOnly,
        NormalOnly,
        AlbedoAndNormal
    }
    public enum TextureMapGenStatus
    {
        Pending,
        Ready,
        Processing,
        Generated,
        Error
    }

    public enum TextureMapGenHeightSource
    {
        [InspectorName("Luminance")]
        Luminance,

        [InspectorName("Red Channel")]
        Red,

        [InspectorName("Green Channel")]
        Green,

        [InspectorName("Blue Channel")]
        Blue,

        [InspectorName("Alpha Channel")]
        Alpha,

        [InspectorName("Saturation")]
        Saturation
    }

    public enum TextureMapGenSmoothnessSource
    {
        [InspectorName("Albedo Luminance")]
        AlbedoLuminance,

        [InspectorName("Inverted Albedo Luminance")]
        InvertedAlbedoLuminance,

        [InspectorName("Albedo Saturation")]
        AlbedoSaturation,

        [InspectorName("Normal Detail")]
        NormalDetail,

        [InspectorName("Metallic Mask")]
        MetallicMask
    }
    public enum TextureMapGenHeightExtractionMode
    {
        [InspectorName("Hybrid Luminance + Color Edges")]
        HybridLuminanceColorEdges,

        [InspectorName("Luminance")]
        Luminance,

        [InspectorName("Inverted Luminance")]
        InvertedLuminance,

        [InspectorName("RGB Average")]
        RGBAverage,

        [InspectorName("Max RGB")]
        MaxRGB,

        [InspectorName("Min RGB")]
        MinRGB,

        [InspectorName("Saturation")]
        Saturation,

        [InspectorName("Red Channel")]
        Red,

        [InspectorName("Green Channel")]
        Green,

        [InspectorName("Blue Channel")]
        Blue,

        [InspectorName("Alpha Channel")]
        Alpha,

        [InspectorName("Custom Channel Mix")]
        CustomChannelMix,

        [InspectorName("Color Difference / Edge Detail")]
        ColorDifferenceEdges
    }
    public enum TextureMapGenRenderPipelineTarget
    {
        [InspectorName("URP")]
        URP,

        [InspectorName("HDRP")]
        HDRP,

        [InspectorName("URP + HDRP")]
        Both
    }

    public enum TextureMapGenTextureDiagnosticSeverity
    {
        Empty,
        Good,
        Warning,
        Error
    }
    public enum TextureMapGenPreviewState
    {
        [InspectorName("No Preview")]
        NotGenerated,

        [InspectorName("Current")]
        Current,

        [InspectorName("Stale")]
        Stale,

        [InspectorName("Generating")]
        Generating,

        [InspectorName("Error")]
        Error
    }
    public enum TextureMapGenPreviewMode
    {
        [InspectorName("Source Albedo")]
        SourceAlbedo,

        [InspectorName("Source Normal")]
        SourceNormal,

        [InspectorName("Height Estimate")]
        Height,

        [InspectorName("Generated Normal")]
        GeneratedNormal,

        [InspectorName("Processed Normal")]
        ProcessedNormal,

        [InspectorName("Smoothness")]
        Smoothness,

        [InspectorName("Cavity / AO")]
        CavityAO,

        [InspectorName("Metallic")]
        Metallic,

        [InspectorName("URP Lit Packed")]
        URPLitPacked,

        [InspectorName("HDRP Mask Map")]
        HDRPMaskMap,

        [InspectorName("Packed")]
        Packed
    }
    public enum TextureMapGenNormalInputReadMode
    {
        [InspectorName("Auto Detect")]
        Auto,

        [InspectorName("Standard RGB Normal")]
        RGB,

        [InspectorName("Red / Green Packed")]
        RedGreen,

        [InspectorName("Unity Packed A/G")]
        UnityPackedAG
    }

    [Serializable]
    public struct TextureMapGenTextureSlotDiagnostic
    {
        public TextureMapGenTextureDiagnosticSeverity Severity;
        public string Message;

        public TextureMapGenTextureSlotDiagnostic(
            TextureMapGenTextureDiagnosticSeverity severity,
            string message)
        {
            Severity = severity;
            Message = message ?? "";
        }

        public bool HasMessage
        {
            get { return !string.IsNullOrWhiteSpace(Message); }
        }
    }

    [Serializable]
    public class TextureMapGenInputSet
    {
        public bool Enabled = true;
        public Texture2D Albedo;
        public Texture2D Normal;
        public string BaseNameOverride = "";

        public TextureMapGenStatus Status = TextureMapGenStatus.Pending;
        public string ErrorMessage = "";

        public string LastGeneratedHeightPath = "";
        public string LastGeneratedNormalPath = "";
        public string LastProcessedNormalPath = "";
        public string LastGeneratedSmoothnessPath = "";
        public string LastGeneratedCavityAOPath = "";
        public string LastGeneratedMetallicPath = "";

        public string LastGeneratedURPLitPackedPath = "";
        public string LastGeneratedHDRPMaskMapPath = "";

        public string LastGeneratedURPMaterialPath = "";
        public string LastGeneratedHDRPMaterialPath = "";

        public bool HasAnyInput()
        {
            return Albedo != null || Normal != null;
        }

        public bool HasAlbedo()
        {
            return Albedo != null;
        }

        public bool HasNormal()
        {
            return Normal != null;
        }

        public TextureMapGenInputStructure GetInputStructure()
        {
            if (Albedo != null && Normal != null)
            {
                return TextureMapGenInputStructure.AlbedoAndNormal;
            }

            if (Albedo != null)
            {
                return TextureMapGenInputStructure.AlbedoOnly;
            }

            if (Normal != null)
            {
                return TextureMapGenInputStructure.NormalOnly;
            }

            return TextureMapGenInputStructure.None;
        }

        public string GetInputStructureLabel()
        {
            return GetInputStructureLabel(GetInputStructure());
        }

        public static string GetInputStructureLabel(TextureMapGenInputStructure structure)
        {
            switch (structure)
            {
                case TextureMapGenInputStructure.AlbedoOnly:
                    return "Albedo only";

                case TextureMapGenInputStructure.NormalOnly:
                    return "Normal only";

                case TextureMapGenInputStructure.AlbedoAndNormal:
                    return "Albedo + Normal";

                case TextureMapGenInputStructure.None:
                default:
                    return "No input";
            }
        }

        public string GetDisplayName()
        {
            if (!string.IsNullOrWhiteSpace(BaseNameOverride))
            {
                return BaseNameOverride.Trim();
            }

            if (Albedo != null)
            {
                return Albedo.name;
            }

            if (Normal != null)
            {
                return Normal.name;
            }

            return "Texture Set";
        }

        public void ResetStatus()
        {
            Status = TextureMapGenStatus.Pending;
            ErrorMessage = "";

            LastGeneratedHeightPath = "";
            LastGeneratedNormalPath = "";
            LastProcessedNormalPath = "";
            LastGeneratedSmoothnessPath = "";
            LastGeneratedCavityAOPath = "";
            LastGeneratedMetallicPath = "";

            LastGeneratedURPLitPackedPath = "";
            LastGeneratedHDRPMaskMapPath = "";

            LastGeneratedURPMaterialPath = "";
            LastGeneratedHDRPMaterialPath = "";
        }
    }
    [Serializable]
    public class TextureMapGenNormalInputSettings
    {
        public bool ProcessNormalInput = false;

        public TextureMapGenNormalInputReadMode ReadMode = TextureMapGenNormalInputReadMode.Auto;

        [Range(0.0f, 4.0f)]
        public float Strength = 1.0f;

        public bool FlipGreenChannel = false;
        public bool RebuildBlueChannel = true;
        public bool NormalizeOutput = true;
    }
    [Serializable]
    public class TextureMapGenNormalSettings
    {
        public bool GenerateNormal = true;

        public TextureMapGenHeightExtractionMode HeightExtractionMode =
            TextureMapGenHeightExtractionMode.HybridLuminanceColorEdges;

        [HideInInspector]
        public TextureMapGenHeightSource HeightSource = TextureMapGenHeightSource.Luminance;

        [Range(0.05f, 40.0f)]
        public float Strength = 8.0f;

        [Range(0.0f, 32.0f)]
        public float SmoothRadius = 4.0f;

        [Range(0.0f, 8.0f)]
        public float DetailContrast = 3.0f;

        [Range(0.0f, 8.0f)]
        public float FineDetailStrength = 1.25f;

        [Range(0.0f, 8.0f)]
        public float FineDetailRadius = 1.0f;

        [Range(0.0f, 4.0f)]
        public float ColorEdgeInfluence = 1.25f;

        [Range(1, 8)]
        public int ColorEdgeRadius = 1;

        public bool TreatColorEdgesAsGrooves = true;

        public bool InvertHeight = false;
        public bool FlipGreenChannel = false;
        public bool NormalizeOutput = true;

        [Range(-4.0f, 4.0f)]
        public float CustomRedWeight = 0.2126f;

        [Range(-4.0f, 4.0f)]
        public float CustomGreenWeight = 0.7152f;

        [Range(-4.0f, 4.0f)]
        public float CustomBlueWeight = 0.0722f;

        [Range(-4.0f, 4.0f)]
        public float CustomAlphaWeight = 0.0f;

        [Range(-4.0f, 4.0f)]
        public float CustomSaturationWeight = 0.0f;

        public bool NormalizeCustomWeights = true;
    }

    [Serializable]
    public class TextureMapGenSmoothnessSettings
    {
        public bool GenerateSmoothness = true;
        public TextureMapGenSmoothnessSource Source = TextureMapGenSmoothnessSource.AlbedoLuminance;

        public bool BrighterIsSmoother = true;

        [Range(0.0f, 1.0f)]
        public float MinimumSmoothness = 0.18f;

        [Range(0.0f, 1.0f)]
        public float MaximumSmoothness = 0.60f;

        [Range(0.1f, 4.0f)]
        public float Contrast = 1.0f;

        [Range(0.0f, 12.0f)]
        public float BlurRadius = 1.0f;

        public bool ReduceSmoothnessInCavities = true;
        public bool BoostSmoothnessOnMetallicMask = true;

        [Range(0.0f, 1.0f)]
        public float MetallicSmoothnessBoost = 0.12f;
    }
    [Serializable]
    public class TextureMapGenCavityAOSettings
    {
        public bool GenerateCavityAO = true;
        public bool PreferNormalInputWhenAvailable = true;

        [Range(0.0f, 5.0f)]
        public float Strength = 1.25f;

        [Range(1.0f, 64.0f)]
        public float Radius = 8.0f;

        [Range(-2.0f, 2.0f)]
        public float Bias = 0.10f;

        [Range(0.1f, 8.0f)]
        public float Contrast = 1.0f;

        [Range(0.0f, 32.0f)]
        public float BlurRadius = 1.0f;

        public bool KeepMostlyWhite = true;
        public bool RemoveBroadLighting = true;

        [Range(0.0f, 1.0f)]
        public float DarkestOutput = 0.25f;

        [Range(0.0f, 1.0f)]
        public float LightestOutput = 1.0f;
    }

    [Serializable]
    public class TextureMapGenMetallicMaskSettings
    {
        public bool GenerateMetallic = false;

        public Color TargetColor = Color.gray;

        [Range(0.0f, 1.0f)]
        public float ColorTolerance = 0.15f;

        [Range(0.0f, 1.0f)]
        public float EdgeSoftness = 0.10f;

        [Range(0.0f, 1.0f)]
        public float SelectedMetallicValue = 1.0f;

        [Range(0.0f, 1.0f)]
        public float UnselectedMetallicValue = 0.0f;

        public bool AlsoBoostSmoothnessOnSelectedColor = true;
    }
    [Serializable]
    public class TextureMapGenOutputSettings
    {
        public string OutputPath = TextureMapGenGUIUtility.DefaultGeneratedPath;
        public string BaseName = "TextureMap";
        public string OutputSuffix = "_Generated";

        public bool UseInputNameAsBaseName = true;
        public bool AppendTimestampFolder = false;
        public bool SkipExistingFiles = false;

        public TextureMapGenRenderPipelineTarget RenderPipelineTarget =
            TextureMapGenRenderPipelineTarget.URP;

        public bool SaveSeparateMaps = true;

        [Tooltip("Saves the generated grayscale height estimate as a separate texture.")]
        public bool SaveHeightEstimate = false;

        [Tooltip("Saves a URP Lit compatible packed map: R = Metallic, G = AO/Occlusion, B = unused, A = Smoothness.")]
        public bool SaveUnityMetallicSmoothnessMap = false;

        [Tooltip("Saves an HDRP Mask Map: R = Metallic, G = AO, B = Detail Mask, A = Smoothness.")]
        public bool SaveHDRPMaskMap = false;

        public bool GenerateURPLitMaterial = false;
        public bool GenerateHDRPLitMaterial = false;

        [Range(0.0f, 1.0f)]
        public float DefaultMetallicValue = 0.0f;

        [Range(0.0f, 1.0f)]
        public float DefaultAOValue = 1.0f;

        [Range(0.0f, 1.0f)]
        public float DefaultSmoothnessValue = 0.25f;

        [Range(0.0f, 1.0f)]
        public float URPUnusedBlueValue = 0.0f;

        [Range(0.0f, 1.0f)]
        public float HDRPDetailMaskValue = 0.5f;
    }
}