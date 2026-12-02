using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public static class TextureMapGenProcessor
    {
        private enum NormalStorageMode
        {
            RGB,
            RedGreen,
            UnityPackedAG
        }

        private struct HeightMapData
        {
            public int Width;
            public int Height;
            public float[] Values;
        }

        private struct NormalMapData
        {
            public int Width;
            public int Height;
            public Vector3[] Normals;
        }

        private struct MetallicMaskData
        {
            public int Width;
            public int Height;
            public float[] Values;
            public float[] Selection;
        }

        public static Texture2D GenerateNormalFromAlbedo(Texture2D albedo, TextureMapGenNormalSettings settings)
        {
            if (albedo == null)
            {
                throw new System.ArgumentNullException(nameof(albedo), "Albedo texture is required for normal generation.");
            }

            if (settings == null)
            {
                settings = new TextureMapGenNormalSettings();
            }

            HeightMapData heightData = CreateHeightMapFromAlbedo(albedo, settings);

            Texture2D normalTexture = GenerateNormalTexture(
                heightData.Values,
                heightData.Width,
                heightData.Height,
                settings
            );

            normalTexture.name = albedo.name + "_GeneratedNormal";
            normalTexture.wrapMode = TextureWrapMode.Repeat;
            normalTexture.filterMode = FilterMode.Bilinear;

            return normalTexture;
        }
        private static void ValidateRequestedTextureSize(int width, int height, string label)
        {
            int systemMaxTextureSize = Mathf.Max(1, SystemInfo.maxTextureSize);

            if (width <= 0 || height <= 0)
            {
                throw new System.ArgumentOutOfRangeException(
                    label,
                    "Requested " + label + " size must be greater than zero."
                );
            }

            if (width > systemMaxTextureSize || height > systemMaxTextureSize)
            {
                throw new System.ArgumentOutOfRangeException(
                    label,
                    "Requested " + label + " size " + width + "x" + height +
                    " exceeds this system's maximum texture size of " + systemMaxTextureSize + "."
                );
            }
        }
        private static Texture2D GeneratePackedMap(
     Texture2D redSource,
     Texture2D greenSource,
     Texture2D blueSource,
     Texture2D alphaSource,
     int width,
     int height,
     float redDefault,
     float greenDefault,
     float blueDefault,
     float alphaDefault,
     string textureName)
        {
            ValidateRequestedTextureSize(width, height, "packed map");

            Texture2D redReadable = null;
            Texture2D greenReadable = null;
            Texture2D blueReadable = null;
            Texture2D alphaReadable = null;

            try
            {
                redReadable = redSource != null ? CreateReadableCopy(redSource, true) : null;
                greenReadable = greenSource != null ? CreateReadableCopy(greenSource, true) : null;
                blueReadable = blueSource != null ? CreateReadableCopy(blueSource, true) : null;
                alphaReadable = alphaSource != null ? CreateReadableCopy(alphaSource, true) : null;

                Color32[] redPixels = redReadable != null ? redReadable.GetPixels32() : null;
                Color32[] greenPixels = greenReadable != null ? greenReadable.GetPixels32() : null;
                Color32[] bluePixels = blueReadable != null ? blueReadable.GetPixels32() : null;
                Color32[] alphaPixels = alphaReadable != null ? alphaReadable.GetPixels32() : null;

                Texture2D packed = new Texture2D(
                    width,
                    height,
                    TextureFormat.RGBA32,
                    false,
                    true
                );

                packed.name = string.IsNullOrWhiteSpace(textureName)
                    ? "TextureMapGen_PackedMap"
                    : textureName;

                packed.wrapMode = TextureWrapMode.Repeat;
                packed.filterMode = FilterMode.Bilinear;

                Color32[] outputPixels = new Color32[width * height];

                byte redDefaultByte = FloatToByte(redDefault);
                byte greenDefaultByte = FloatToByte(greenDefault);
                byte blueDefaultByte = FloatToByte(blueDefault);
                byte alphaDefaultByte = FloatToByte(alphaDefault);

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        byte r = redPixels != null
                            ? SampleGrayscaleByte(redPixels, redReadable.width, redReadable.height, x, y, width, height)
                            : redDefaultByte;

                        byte g = greenPixels != null
                            ? SampleGrayscaleByte(greenPixels, greenReadable.width, greenReadable.height, x, y, width, height)
                            : greenDefaultByte;

                        byte b = bluePixels != null
                            ? SampleGrayscaleByte(bluePixels, blueReadable.width, blueReadable.height, x, y, width, height)
                            : blueDefaultByte;

                        byte a = alphaPixels != null
                            ? SampleGrayscaleByte(alphaPixels, alphaReadable.width, alphaReadable.height, x, y, width, height)
                            : alphaDefaultByte;

                        outputPixels[y * width + x] = new Color32(r, g, b, a);
                    }
                }

                packed.SetPixels32(outputPixels);
                packed.Apply(false, false);

                return packed;
            }
            finally
            {
                if (redReadable != null)
                {
                    Object.DestroyImmediate(redReadable);
                }

                if (greenReadable != null)
                {
                    Object.DestroyImmediate(greenReadable);
                }

                if (blueReadable != null)
                {
                    Object.DestroyImmediate(blueReadable);
                }

                if (alphaReadable != null)
                {
                    Object.DestroyImmediate(alphaReadable);
                }
            }
        }

        private static byte SampleGrayscaleByte(
            Color32[] pixels,
            int sourceWidth,
            int sourceHeight,
            int targetX,
            int targetY,
            int targetWidth,
            int targetHeight)
        {
            if (pixels == null || pixels.Length == 0 || sourceWidth <= 0 || sourceHeight <= 0)
            {
                return 0;
            }

            float u = (targetX + 0.5f) / Mathf.Max(1, targetWidth);
            float v = (targetY + 0.5f) / Mathf.Max(1, targetHeight);

            int sx = Mathf.Clamp(Mathf.FloorToInt(u * sourceWidth), 0, sourceWidth - 1);
            int sy = Mathf.Clamp(Mathf.FloorToInt(v * sourceHeight), 0, sourceHeight - 1);

            Color32 c = pixels[sy * sourceWidth + sx];

            float value =
                (c.r / 255f) * 0.2126f +
                (c.g / 255f) * 0.7152f +
                (c.b / 255f) * 0.0722f;

            return FloatToByte(value);
        }
        public static Texture2D GenerateURPLitPackedMap(
    Texture2D metallic,
    Texture2D cavityAO,
    Texture2D smoothness,
    int width,
    int height,
    TextureMapGenOutputSettings outputSettings,
    string textureName)
        {
            if (outputSettings == null)
            {
                outputSettings = new TextureMapGenOutputSettings();
            }

            return GeneratePackedMap(
                metallic,
                cavityAO,
                null,
                smoothness,
                width,
                height,
                Mathf.Clamp01(outputSettings.DefaultMetallicValue),
                Mathf.Clamp01(outputSettings.DefaultAOValue),
                Mathf.Clamp01(outputSettings.URPUnusedBlueValue),
                Mathf.Clamp01(outputSettings.DefaultSmoothnessValue),
                string.IsNullOrEmpty(textureName) ? "TextureMapGen_URPLitPacked" : textureName
            );
        }

        public static Texture2D GenerateHDRPMaskMap(
            Texture2D metallic,
            Texture2D cavityAO,
            Texture2D smoothness,
            int width,
            int height,
            TextureMapGenOutputSettings outputSettings,
            string textureName)
        {
            if (outputSettings == null)
            {
                outputSettings = new TextureMapGenOutputSettings();
            }

            return GeneratePackedMap(
                metallic,
                cavityAO,
                null,
                smoothness,
                width,
                height,
                Mathf.Clamp01(outputSettings.DefaultMetallicValue),
                Mathf.Clamp01(outputSettings.DefaultAOValue),
                Mathf.Clamp01(outputSettings.HDRPDetailMaskValue),
                Mathf.Clamp01(outputSettings.DefaultSmoothnessValue),
                string.IsNullOrEmpty(textureName) ? "TextureMapGen_HDRPMaskMap" : textureName
            );
        }
        public static Texture2D GenerateHeightEstimateFromAlbedo(
     Texture2D albedo,
     TextureMapGenNormalSettings settings,
     string textureName = null)
        {
            if (albedo == null)
            {
                throw new System.ArgumentNullException(nameof(albedo), "Albedo texture is required for height estimate generation.");
            }

            if (settings == null)
            {
                settings = new TextureMapGenNormalSettings();
            }

            HeightMapData heightData = CreateHeightMapFromAlbedo(albedo, settings);

            Texture2D heightTexture = CreateGrayscaleTexture(
                heightData.Values,
                heightData.Width,
                heightData.Height,
                string.IsNullOrWhiteSpace(textureName)
                    ? albedo.name + "_GeneratedHeightEstimate"
                    : textureName
            );

            return heightTexture;
        }

        public static Texture2D GenerateHeightPreviewFromAlbedo(
            Texture2D albedo,
            TextureMapGenNormalSettings settings)
        {
            return GenerateHeightEstimateFromAlbedo(
                albedo,
                settings,
                albedo != null ? albedo.name + "_GeneratedHeightPreview" : "TextureMapGen_HeightPreview"
            );
        }


        public static Texture2D ProcessNormalInput(
            Texture2D normalTexture,
            TextureMapGenNormalInputSettings settings)
        {
            if (normalTexture == null)
            {
                throw new System.ArgumentNullException(nameof(normalTexture), "Normal texture is required for normal input processing.");
            }

            if (settings == null)
            {
                settings = new TextureMapGenNormalInputSettings();
            }

            NormalMapData normalData = CreateNormalMapData(normalTexture, settings, true);

            Texture2D processed = CreateNormalTexture(
                normalData.Normals,
                normalData.Width,
                normalData.Height,
                normalTexture.name + "_ProcessedNormal"
            );

            return processed;
        }

        public static Texture2D GenerateSmoothnessFromAlbedo(
    Texture2D albedo,
    TextureMapGenNormalSettings normalSettings,
    TextureMapGenSmoothnessSettings smoothnessSettings,
    TextureMapGenCavityAOSettings cavitySettings,
    TextureMapGenMetallicMaskSettings metallicSettings)
        {
            if (albedo == null)
            {
                throw new System.ArgumentNullException(nameof(albedo), "Albedo texture is required for smoothness generation.");
            }

            if (normalSettings == null)
            {
                normalSettings = new TextureMapGenNormalSettings();
            }

            if (smoothnessSettings == null)
            {
                smoothnessSettings = new TextureMapGenSmoothnessSettings();
            }

            if (cavitySettings == null)
            {
                cavitySettings = new TextureMapGenCavityAOSettings();
            }

            Texture2D readable = CreateReadableCopy(albedo, false);

            if (readable == null)
            {
                throw new System.InvalidOperationException("Could not create a readable copy of the albedo texture.");
            }

            try
            {
                int width = readable.width;
                int height = readable.height;

                Color32[] sourcePixels = readable.GetPixels32();

                bool needsMetallicMaskData =
                    smoothnessSettings.Source == TextureMapGenSmoothnessSource.MetallicMask ||
                    (
                        metallicSettings != null &&
                        metallicSettings.GenerateMetallic &&
                        metallicSettings.AlsoBoostSmoothnessOnSelectedColor &&
                        smoothnessSettings.BoostSmoothnessOnMetallicMask
                    );

                MetallicMaskData metallicMaskData = new MetallicMaskData();
                bool hasMetallicMaskData = false;

                if (needsMetallicMaskData)
                {
                    if (metallicSettings == null || !metallicSettings.GenerateMetallic)
                    {
                        throw new System.NotSupportedException(
                            "Metallic-mask smoothness requires Color-to-Metallic Mask generation to be enabled."
                        );
                    }

                    metallicMaskData = BuildMetallicMaskDataFromPixels(
                        sourcePixels,
                        width,
                        height,
                        metallicSettings
                    );

                    hasMetallicMaskData = metallicMaskData.Values != null;
                }

                float[] smoothnessValues = BuildSmoothnessRawValues(
                    sourcePixels,
                    smoothnessSettings,
                    hasMetallicMaskData ? metallicMaskData.Values : null
                );

                if (smoothnessSettings.ReduceSmoothnessInCavities)
                {
                    HeightMapData heightData = CreateHeightMapFromAlbedo(
                        albedo,
                        normalSettings
                    );

                    float[] cavityAO = BuildCavityAOValues(
                        heightData.Values,
                        heightData.Width,
                        heightData.Height,
                        cavitySettings
                    );

                    int count = Mathf.Min(smoothnessValues.Length, cavityAO.Length);

                    for (int i = 0; i < count; i++)
                    {
                        float cavityDarkening = 1f - cavityAO[i];

                        smoothnessValues[i] = Mathf.Clamp01(
                            smoothnessValues[i] - cavityDarkening * 0.30f
                        );
                    }
                }

                smoothnessValues = FinalizeSmoothnessValues(
                    smoothnessValues,
                    width,
                    height,
                    smoothnessSettings
                );

                bool shouldBoostSelectedMetallicRegion =
                    hasMetallicMaskData &&
                    metallicMaskData.Selection != null &&
                    metallicSettings != null &&
                    metallicSettings.GenerateMetallic &&
                    metallicSettings.AlsoBoostSmoothnessOnSelectedColor &&
                    smoothnessSettings.BoostSmoothnessOnMetallicMask &&
                    smoothnessSettings.Source != TextureMapGenSmoothnessSource.MetallicMask;

                if (shouldBoostSelectedMetallicRegion)
                {
                    float boost = Mathf.Clamp01(smoothnessSettings.MetallicSmoothnessBoost);
                    int count = Mathf.Min(smoothnessValues.Length, metallicMaskData.Selection.Length);

                    for (int i = 0; i < count; i++)
                    {
                        smoothnessValues[i] = Mathf.Clamp01(
                            smoothnessValues[i] + metallicMaskData.Selection[i] * boost
                        );
                    }
                }

                Texture2D smoothnessTexture = CreateGrayscaleTexture(
                    smoothnessValues,
                    width,
                    height,
                    albedo.name + "_GeneratedSmoothness"
                );

                return smoothnessTexture;
            }
            finally
            {
                Object.DestroyImmediate(readable);
            }
        }



        public static Texture2D GenerateSmoothnessFromNormal(
            Texture2D normalTexture,
            TextureMapGenNormalInputSettings normalInputSettings,
            TextureMapGenSmoothnessSettings smoothnessSettings,
            TextureMapGenCavityAOSettings cavitySettings)
        {
            if (normalTexture == null)
            {
                throw new System.ArgumentNullException(nameof(normalTexture), "Normal texture is required for normal-detail smoothness generation.");
            }

            if (normalInputSettings == null)
            {
                normalInputSettings = new TextureMapGenNormalInputSettings();
            }

            if (smoothnessSettings == null)
            {
                smoothnessSettings = new TextureMapGenSmoothnessSettings();
            }

            if (cavitySettings == null)
            {
                cavitySettings = new TextureMapGenCavityAOSettings();
            }

            NormalMapData normalData = CreateNormalMapData(normalTexture, normalInputSettings, true);

            float[] detailValues = BuildNormalDetailValues(
                normalData.Normals,
                normalData.Width,
                normalData.Height,
                1,
                6.0f
            );

            float[] smoothnessValues = new float[detailValues.Length];

            for (int i = 0; i < detailValues.Length; i++)
            {
                float value = 1f - Mathf.Clamp01(detailValues[i]);

                if (!smoothnessSettings.BrighterIsSmoother)
                {
                    value = 1f - value;
                }

                value = ApplyCenteredContrast(value, smoothnessSettings.Contrast);

                smoothnessValues[i] = Mathf.Clamp01(value);
            }

            if (smoothnessSettings.ReduceSmoothnessInCavities)
            {
                float[] cavityAO = BuildCavityAOValuesFromNormals(
                    normalData.Normals,
                    normalData.Width,
                    normalData.Height,
                    cavitySettings
                );

                int count = Mathf.Min(smoothnessValues.Length, cavityAO.Length);

                for (int i = 0; i < count; i++)
                {
                    float cavityDarkening = 1f - cavityAO[i];

                    smoothnessValues[i] = Mathf.Clamp01(
                        smoothnessValues[i] - cavityDarkening * 0.30f
                    );
                }
            }

            smoothnessValues = FinalizeSmoothnessValues(
                smoothnessValues,
                normalData.Width,
                normalData.Height,
                smoothnessSettings
            );

            return CreateGrayscaleTexture(
                smoothnessValues,
                normalData.Width,
                normalData.Height,
                normalTexture.name + "_GeneratedSmoothnessFromNormal"
            );
        }

        public static Texture2D GenerateCavityAOFromAlbedo(
      Texture2D albedo,
      TextureMapGenNormalSettings normalSettings,
      TextureMapGenCavityAOSettings cavitySettings)
        {
            if (albedo == null)
            {
                throw new System.ArgumentNullException(nameof(albedo), "Albedo texture is required for cavity/AO generation.");
            }

            if (normalSettings == null)
            {
                normalSettings = new TextureMapGenNormalSettings();
            }

            if (cavitySettings == null)
            {
                cavitySettings = new TextureMapGenCavityAOSettings();
            }

            HeightMapData heightData = CreateHeightMapFromAlbedo(albedo, normalSettings);

            float[] cavityAOValues = BuildCavityAOValues(
                heightData.Values,
                heightData.Width,
                heightData.Height,
                cavitySettings
            );

            Texture2D cavityAOTexture = CreateGrayscaleTexture(
                cavityAOValues,
                heightData.Width,
                heightData.Height,
                albedo.name + "_GeneratedCavityAO"
            );

            return cavityAOTexture;
        }
        private static HeightMapData CreateHeightMapFromAlbedo(
    Texture2D albedo,
    TextureMapGenNormalSettings settings)
        {
            if (settings == null)
            {
                settings = new TextureMapGenNormalSettings();
            }

            Texture2D readable = CreateReadableCopy(albedo, false);

            if (readable == null)
            {
                throw new System.InvalidOperationException("Could not create a readable copy of the albedo texture.");
            }

            try
            {
                int width = readable.width;
                int height = readable.height;

                Color32[] sourcePixels = readable.GetPixels32();

                float[] heightMap = BuildEnhancedHeightMap(
                    sourcePixels,
                    width,
                    height,
                    settings
                );

                return new HeightMapData
                {
                    Width = width,
                    Height = height,
                    Values = heightMap
                };
            }
            finally
            {
                Object.DestroyImmediate(readable);
            }
        }

        private static float[] BuildEnhancedHeightMap(
    Color32[] sourcePixels,
    int width,
    int height,
    TextureMapGenNormalSettings settings)
        {
            if (sourcePixels == null)
            {
                throw new System.ArgumentNullException(nameof(sourcePixels));
            }

            if (settings == null)
            {
                settings = new TextureMapGenNormalSettings();
            }

            float[] rawHeight = BuildHeightMapFromExtractionMode(
                sourcePixels,
                settings
            );

            float[] adjustedRawHeight = new float[rawHeight.Length];
            System.Array.Copy(rawHeight, adjustedRawHeight, rawHeight.Length);

            ApplyHeightPostProcessing(
                adjustedRawHeight,
                settings.DetailContrast,
                settings.InvertHeight
            );

            float[] broadHeight = rawHeight;

            int broadRadius = Mathf.RoundToInt(settings.SmoothRadius);

            if (broadRadius > 0)
            {
                broadHeight = BoxBlurRepeat(rawHeight, width, height, broadRadius);
            }
            else
            {
                broadHeight = new float[rawHeight.Length];
                System.Array.Copy(rawHeight, broadHeight, rawHeight.Length);
            }

            ApplyHeightPostProcessing(
                broadHeight,
                settings.DetailContrast,
                settings.InvertHeight
            );

            float fineStrength = Mathf.Max(0f, settings.FineDetailStrength);

            if (fineStrength > 0.0001f)
            {
                int fineRadius = Mathf.RoundToInt(settings.FineDetailRadius);
                float[] fineReference;

                if (fineRadius > 0)
                {
                    fineReference = BoxBlurRepeat(adjustedRawHeight, width, height, fineRadius);
                }
                else
                {
                    fineReference = new float[adjustedRawHeight.Length];
                    System.Array.Copy(adjustedRawHeight, fineReference, adjustedRawHeight.Length);
                }

                int count = Mathf.Min(broadHeight.Length, adjustedRawHeight.Length);

                for (int i = 0; i < count; i++)
                {
                    float fineDetail = adjustedRawHeight[i] - fineReference[i];
                    broadHeight[i] = Mathf.Clamp01(broadHeight[i] + fineDetail * fineStrength);
                }
            }

            bool usesColorEdges =
                settings.HeightExtractionMode == TextureMapGenHeightExtractionMode.HybridLuminanceColorEdges ||
                settings.HeightExtractionMode == TextureMapGenHeightExtractionMode.ColorDifferenceEdges;

            if (usesColorEdges)
            {
                float[] colorEdges = BuildColorEdgeMap(
                    sourcePixels,
                    width,
                    height,
                    Mathf.Max(1, settings.ColorEdgeRadius)
                );

                float edgeInfluence = Mathf.Max(0f, settings.ColorEdgeInfluence);

                for (int i = 0; i < broadHeight.Length; i++)
                {
                    float edge = Mathf.Clamp01(colorEdges[i] * edgeInfluence);

                    if (settings.HeightExtractionMode == TextureMapGenHeightExtractionMode.ColorDifferenceEdges)
                    {
                        broadHeight[i] = settings.TreatColorEdgesAsGrooves
                            ? Mathf.Clamp01(1f - edge)
                            : edge;
                    }
                    else
                    {
                        broadHeight[i] = settings.TreatColorEdgesAsGrooves
                            ? Mathf.Clamp01(broadHeight[i] - edge)
                            : Mathf.Clamp01(broadHeight[i] + edge);
                    }
                }
            }

            return broadHeight;
        }

        private static float[] BuildHeightMapFromExtractionMode(
            Color32[] sourcePixels,
            TextureMapGenNormalSettings settings)
        {
            float[] values = new float[sourcePixels.Length];

            float customRed = settings.CustomRedWeight;
            float customGreen = settings.CustomGreenWeight;
            float customBlue = settings.CustomBlueWeight;
            float customAlpha = settings.CustomAlphaWeight;
            float customSaturation = settings.CustomSaturationWeight;

            if (settings.NormalizeCustomWeights)
            {
                float weightSum =
                    Mathf.Abs(customRed) +
                    Mathf.Abs(customGreen) +
                    Mathf.Abs(customBlue) +
                    Mathf.Abs(customAlpha) +
                    Mathf.Abs(customSaturation);

                if (weightSum > 0.0001f)
                {
                    customRed /= weightSum;
                    customGreen /= weightSum;
                    customBlue /= weightSum;
                    customAlpha /= weightSum;
                    customSaturation /= weightSum;
                }
            }

            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 c = sourcePixels[i];

                float r = c.r / 255f;
                float g = c.g / 255f;
                float b = c.b / 255f;
                float a = c.a / 255f;

                float max = Mathf.Max(r, Mathf.Max(g, b));
                float min = Mathf.Min(r, Mathf.Min(g, b));
                float saturation = max <= 0.0001f ? 0f : (max - min) / max;

                float value;

                switch (settings.HeightExtractionMode)
                {
                    case TextureMapGenHeightExtractionMode.InvertedLuminance:
                        value = 1f - GetLuminance(r, g, b);
                        break;

                    case TextureMapGenHeightExtractionMode.RGBAverage:
                        value = (r + g + b) / 3f;
                        break;

                    case TextureMapGenHeightExtractionMode.MaxRGB:
                        value = max;
                        break;

                    case TextureMapGenHeightExtractionMode.MinRGB:
                        value = min;
                        break;

                    case TextureMapGenHeightExtractionMode.Saturation:
                        value = saturation;
                        break;

                    case TextureMapGenHeightExtractionMode.Red:
                        value = r;
                        break;

                    case TextureMapGenHeightExtractionMode.Green:
                        value = g;
                        break;

                    case TextureMapGenHeightExtractionMode.Blue:
                        value = b;
                        break;

                    case TextureMapGenHeightExtractionMode.Alpha:
                        value = a;
                        break;

                    case TextureMapGenHeightExtractionMode.CustomChannelMix:
                        value =
                            r * customRed +
                            g * customGreen +
                            b * customBlue +
                            a * customAlpha +
                            saturation * customSaturation;
                        break;

                    case TextureMapGenHeightExtractionMode.ColorDifferenceEdges:
                        value = 0.5f;
                        break;

                    case TextureMapGenHeightExtractionMode.HybridLuminanceColorEdges:
                    case TextureMapGenHeightExtractionMode.Luminance:
                    default:
                        value = GetLuminance(r, g, b);
                        break;
                }

                values[i] = Mathf.Clamp01(value);
            }

            return values;
        }

        private static float[] BuildColorEdgeMap(
            Color32[] sourcePixels,
            int width,
            int height,
            int radius)
        {
            float[] edges = new float[sourcePixels.Length];

            radius = Mathf.Clamp(radius, 1, 16);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color32 center = sourcePixels[y * width + x];

                    float centerR = center.r / 255f;
                    float centerG = center.g / 255f;
                    float centerB = center.b / 255f;

                    float sum = 0f;
                    int count = 0;

                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            if (ox == 0 && oy == 0)
                            {
                                continue;
                            }

                            int sampleX = RepeatIndex(x + ox * radius, width);
                            int sampleY = RepeatIndex(y + oy * radius, height);

                            Color32 neighbor = sourcePixels[sampleY * width + sampleX];

                            float nr = neighbor.r / 255f;
                            float ng = neighbor.g / 255f;
                            float nb = neighbor.b / 255f;

                            float dr = centerR - nr;
                            float dg = centerG - ng;
                            float db = centerB - nb;

                            float distance = Mathf.Sqrt((dr * dr) + (dg * dg) + (db * db)) / 1.7320508f;

                            sum += distance;
                            count++;
                        }
                    }

                    float edge = count > 0 ? sum / count : 0f;
                    edges[y * width + x] = Mathf.Clamp01(edge);
                }
            }

            return edges;
        }


        public static Texture2D GenerateCavityAOFromNormal(
            Texture2D normalTexture,
            TextureMapGenNormalInputSettings normalInputSettings,
            TextureMapGenCavityAOSettings cavitySettings)
        {
            if (normalTexture == null)
            {
                throw new System.ArgumentNullException(nameof(normalTexture), "Normal texture is required for normal-derived cavity/AO generation.");
            }

            if (normalInputSettings == null)
            {
                normalInputSettings = new TextureMapGenNormalInputSettings();
            }

            if (cavitySettings == null)
            {
                cavitySettings = new TextureMapGenCavityAOSettings();
            }

            NormalMapData normalData = CreateNormalMapData(normalTexture, normalInputSettings, true);

            float[] cavityAOValues = BuildCavityAOValuesFromNormals(
                normalData.Normals,
                normalData.Width,
                normalData.Height,
                cavitySettings
            );

            return CreateGrayscaleTexture(
                cavityAOValues,
                normalData.Width,
                normalData.Height,
                normalTexture.name + "_GeneratedCavityAOFromNormal"
            );
        }

        public static Texture2D GenerateMetallicMaskFromAlbedo(
            Texture2D albedo,
            TextureMapGenMetallicMaskSettings metallicSettings)
        {
            if (albedo == null)
            {
                throw new System.ArgumentNullException(nameof(albedo), "Albedo texture is required for metallic mask generation.");
            }

            if (metallicSettings == null)
            {
                metallicSettings = new TextureMapGenMetallicMaskSettings();
            }

            MetallicMaskData maskData = BuildMetallicMaskData(albedo, metallicSettings);

            Texture2D metallicTexture = CreateGrayscaleTexture(
                maskData.Values,
                maskData.Width,
                maskData.Height,
                albedo.name + "_GeneratedMetallic"
            );

            return metallicTexture;
        }

        private static HeightMapData CreateHeightMapFromAlbedo(
            Texture2D albedo,
            TextureMapGenHeightSource heightSource,
            float smoothRadius,
            float detailContrast,
            bool invertHeight)
        {
            Texture2D readable = CreateReadableCopy(albedo, false);

            if (readable == null)
            {
                throw new System.InvalidOperationException("Could not create a readable copy of the albedo texture.");
            }

            try
            {
                int width = readable.width;
                int height = readable.height;

                Color32[] sourcePixels = readable.GetPixels32();
                float[] heightMap = BuildHeightMap(sourcePixels, heightSource);

                int smoothRadiusPixels = Mathf.RoundToInt(smoothRadius);

                if (smoothRadiusPixels > 0)
                {
                    heightMap = BoxBlurRepeat(heightMap, width, height, smoothRadiusPixels);
                }

                ApplyHeightPostProcessing(heightMap, detailContrast, invertHeight);

                return new HeightMapData
                {
                    Width = width,
                    Height = height,
                    Values = heightMap
                };
            }
            finally
            {
                Object.DestroyImmediate(readable);
            }
        }

        private static NormalMapData CreateNormalMapData(
            Texture2D normalTexture,
            TextureMapGenNormalInputSettings settings,
            bool applyProcessing)
        {
            if (settings == null)
            {
                settings = new TextureMapGenNormalInputSettings();
            }

            Texture2D readable = CreateReadableCopy(normalTexture, true);

            if (readable == null)
            {
                throw new System.InvalidOperationException("Could not create a readable copy of the normal texture.");
            }

            try
            {
                int width = readable.width;
                int height = readable.height;

                Color32[] sourcePixels = readable.GetPixels32();
                Vector3[] normals = new Vector3[sourcePixels.Length];

                NormalStorageMode storageMode = ResolveNormalStorageMode(normalTexture, settings);

                float strength = Mathf.Max(0f, settings.Strength);

                for (int i = 0; i < sourcePixels.Length; i++)
                {
                    Vector3 normal = DecodeNormalPixel(sourcePixels[i], storageMode);

                    if (applyProcessing)
                    {
                        if (settings.FlipGreenChannel)
                        {
                            normal.y = -normal.y;
                        }

                        normal.x *= strength;
                        normal.y *= strength;

                        if (settings.RebuildBlueChannel)
                        {
                            float xyLengthSq = normal.x * normal.x + normal.y * normal.y;
                            normal.z = Mathf.Sqrt(Mathf.Max(0.0001f, 1f - Mathf.Clamp01(xyLengthSq)));
                        }

                        if (settings.NormalizeOutput)
                        {
                            if (normal.sqrMagnitude <= 0.0001f)
                            {
                                normal = Vector3.forward;
                            }
                            else
                            {
                                normal.Normalize();
                            }
                        }
                    }

                    normals[i] = normal;
                }

                return new NormalMapData
                {
                    Width = width,
                    Height = height,
                    Normals = normals
                };
            }
            finally
            {
                Object.DestroyImmediate(readable);
            }
        }
        public static bool CanCreateReadableCopyForValidation(
    Texture2D source,
    bool linear,
    out string message)
        {
            message = "";

            if (source == null)
            {
                message = "Texture is null.";
                return false;
            }

            Texture2D copy = null;

            try
            {
                copy = CreatePreviewSizedCopy(
                    source,
                    64,
                    linear,
                    source.name + "_ValidationCopy"
                );

                if (copy == null)
                {
                    message = "Readable validation copy returned null.";
                    return false;
                }

                Color32[] pixels = copy.GetPixels32();

                if (pixels == null || pixels.Length == 0)
                {
                    message = "Readable validation copy contained no pixels.";
                    return false;
                }

                message = "Copy/read validation passed.";
                return true;
            }
            catch (System.Exception ex)
            {
                message = ex.Message;
                return false;
            }
            finally
            {
                if (copy != null)
                {
                    Object.DestroyImmediate(copy);
                }
            }
        }

        public static Texture2D CreatePreviewSizedCopy(
            Texture2D source,
            int maxResolution,
            bool linear,
            string textureName)
        {
            if (source == null)
            {
                throw new System.ArgumentNullException(nameof(source));
            }

            int systemMaxTextureSize = Mathf.Max(1, SystemInfo.maxTextureSize);
            maxResolution = Mathf.Clamp(maxResolution, 1, systemMaxTextureSize);

            int sourceWidth = Mathf.Max(1, source.width);
            int sourceHeight = Mathf.Max(1, source.height);

            int largestDimension = Mathf.Max(sourceWidth, sourceHeight);

            float scale = largestDimension > maxResolution
                ? (float)maxResolution / largestDimension
                : 1.0f;

            int targetWidth = Mathf.Max(1, Mathf.RoundToInt(sourceWidth * scale));
            int targetHeight = Mathf.Max(1, Mathf.RoundToInt(sourceHeight * scale));

            ValidateRequestedTextureSize(
                targetWidth,
                targetHeight,
                "preview copy"
            );

            RenderTexture previous = RenderTexture.active;
            RenderTexture temporaryRT = null;
            Texture2D readable = null;

            try
            {
                RenderTextureReadWrite readWrite = linear
                    ? RenderTextureReadWrite.Linear
                    : RenderTextureReadWrite.Default;

                temporaryRT = RenderTexture.GetTemporary(
                    targetWidth,
                    targetHeight,
                    0,
                    RenderTextureFormat.ARGB32,
                    readWrite
                );

                temporaryRT.wrapMode = TextureWrapMode.Repeat;
                temporaryRT.filterMode = FilterMode.Bilinear;

                Graphics.Blit(source, temporaryRT);

                RenderTexture.active = temporaryRT;

                readable = new Texture2D(
                    targetWidth,
                    targetHeight,
                    TextureFormat.RGBA32,
                    false,
                    linear
                );

                readable.name = string.IsNullOrWhiteSpace(textureName)
                    ? source.name + "_PreviewCopy"
                    : textureName;

                readable.wrapMode = TextureWrapMode.Repeat;
                readable.filterMode = FilterMode.Bilinear;

                readable.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
                readable.Apply(false, false);

                return readable;
            }
            catch
            {
                if (readable != null)
                {
                    Object.DestroyImmediate(readable);
                }

                throw;
            }
            finally
            {
                RenderTexture.active = previous;

                if (temporaryRT != null)
                {
                    RenderTexture.ReleaseTemporary(temporaryRT);
                }
            }
        }
        private static Texture2D CreateReadableCopy(Texture2D source, bool linear)
        {
            if (source == null)
            {
                return null;
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture temporaryRT = null;
            Texture2D readable = null;

            try
            {
                RenderTextureReadWrite readWrite = linear
                    ? RenderTextureReadWrite.Linear
                    : RenderTextureReadWrite.Default;

                temporaryRT = RenderTexture.GetTemporary(
                    source.width,
                    source.height,
                    0,
                    RenderTextureFormat.ARGB32,
                    readWrite
                );

                temporaryRT.wrapMode = TextureWrapMode.Repeat;
                temporaryRT.filterMode = FilterMode.Bilinear;

                Graphics.Blit(source, temporaryRT);

                RenderTexture.active = temporaryRT;

                readable = new Texture2D(
                    source.width,
                    source.height,
                    TextureFormat.RGBA32,
                    false,
                    linear
                );

                readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readable.Apply(false, false);

                return readable;
            }
            catch
            {
                if (readable != null)
                {
                    Object.DestroyImmediate(readable);
                }

                throw;
            }
            finally
            {
                RenderTexture.active = previous;

                if (temporaryRT != null)
                {
                    RenderTexture.ReleaseTemporary(temporaryRT);
                }
            }
        }

        private static float[] BuildHeightMap(Color32[] sourcePixels, TextureMapGenHeightSource source)
        {
            float[] height = new float[sourcePixels.Length];

            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 c = sourcePixels[i];

                float r = c.r / 255f;
                float g = c.g / 255f;
                float b = c.b / 255f;
                float a = c.a / 255f;

                float value;

                switch (source)
                {
                    case TextureMapGenHeightSource.Red:
                        value = r;
                        break;

                    case TextureMapGenHeightSource.Green:
                        value = g;
                        break;

                    case TextureMapGenHeightSource.Blue:
                        value = b;
                        break;

                    case TextureMapGenHeightSource.Alpha:
                        value = a;
                        break;

                    case TextureMapGenHeightSource.Saturation:
                        {
                            float max = Mathf.Max(r, Mathf.Max(g, b));
                            float min = Mathf.Min(r, Mathf.Min(g, b));
                            value = max <= 0.0001f ? 0f : (max - min) / max;
                            break;
                        }

                    case TextureMapGenHeightSource.Luminance:
                    default:
                        value = GetLuminance(r, g, b);
                        break;
                }

                height[i] = Mathf.Clamp01(value);
            }

            return height;
        }

        private static float[] BuildSmoothnessRawValues(
            Color32[] sourcePixels,
            TextureMapGenSmoothnessSettings settings,
            float[] metallicValues)
        {
            if (settings.Source == TextureMapGenSmoothnessSource.NormalDetail)
            {
                throw new System.NotSupportedException(
                    "Normal-detail smoothness must be generated from the normal input path."
                );
            }

            if (settings.Source == TextureMapGenSmoothnessSource.MetallicMask && metallicValues == null)
            {
                throw new System.NotSupportedException(
                    "Metallic-mask smoothness requires Color-to-Metallic Mask generation to be enabled."
                );
            }

            float[] values = new float[sourcePixels.Length];

            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 c = sourcePixels[i];

                float r = c.r / 255f;
                float g = c.g / 255f;
                float b = c.b / 255f;

                float value;

                switch (settings.Source)
                {
                    case TextureMapGenSmoothnessSource.InvertedAlbedoLuminance:
                        value = 1f - GetLuminance(r, g, b);
                        break;

                    case TextureMapGenSmoothnessSource.AlbedoSaturation:
                        {
                            float max = Mathf.Max(r, Mathf.Max(g, b));
                            float min = Mathf.Min(r, Mathf.Min(g, b));
                            value = max <= 0.0001f ? 0f : (max - min) / max;
                            break;
                        }

                    case TextureMapGenSmoothnessSource.MetallicMask:
                        value = i < metallicValues.Length ? metallicValues[i] : 0f;
                        break;

                    case TextureMapGenSmoothnessSource.AlbedoLuminance:
                    default:
                        value = GetLuminance(r, g, b);
                        break;
                }

                if (settings.Source != TextureMapGenSmoothnessSource.MetallicMask &&
                    !settings.BrighterIsSmoother)
                {
                    value = 1f - value;
                }

                value = ApplyCenteredContrast(value, settings.Contrast);

                values[i] = Mathf.Clamp01(value);
            }

            return values;
        }

        private static float[] FinalizeSmoothnessValues(
            float[] smoothnessValues,
            int width,
            int height,
            TextureMapGenSmoothnessSettings settings)
        {
            int blurRadius = Mathf.RoundToInt(settings.BlurRadius);

            if (blurRadius > 0)
            {
                smoothnessValues = BoxBlurRepeat(smoothnessValues, width, height, blurRadius);
            }

            float minSmoothness = Mathf.Clamp01(Mathf.Min(
                settings.MinimumSmoothness,
                settings.MaximumSmoothness
            ));

            float maxSmoothness = Mathf.Clamp01(Mathf.Max(
                settings.MinimumSmoothness,
                settings.MaximumSmoothness
            ));

            for (int i = 0; i < smoothnessValues.Length; i++)
            {
                smoothnessValues[i] = Mathf.Lerp(
                    minSmoothness,
                    maxSmoothness,
                    Mathf.Clamp01(smoothnessValues[i])
                );
            }

            return smoothnessValues;
        }

        private static void ApplyHeightPostProcessing(
            float[] heightMap,
            float detailContrast,
            bool invertHeight)
        {
            if (heightMap == null)
            {
                return;
            }

            float contrast = Mathf.Max(0f, detailContrast);

            for (int i = 0; i < heightMap.Length; i++)
            {
                float value = heightMap[i];

                if (!Mathf.Approximately(contrast, 1f))
                {
                    value = ApplyCenteredContrast(value, contrast);
                }

                if (invertHeight)
                {
                    value = 1f - value;
                }

                heightMap[i] = Mathf.Clamp01(value);
            }
        }

        private static float[] BuildCavityAOValues(
    float[] heightMap,
    int width,
    int height,
    TextureMapGenCavityAOSettings settings)
        {
            if (heightMap == null)
            {
                return null;
            }

            if (settings == null)
            {
                settings = new TextureMapGenCavityAOSettings();
            }

            float[] referenceMap = null;

            int radius = Mathf.RoundToInt(settings.Radius);
            radius = Mathf.Clamp(radius, 1, 128);

            if (settings.RemoveBroadLighting)
            {
                referenceMap = BoxBlurRepeat(heightMap, width, height, radius);
            }

            float[] aoValues = new float[heightMap.Length];

            float strength = Mathf.Max(0f, settings.Strength);
            float bias = settings.Bias * 0.15f;
            float contrast = Mathf.Max(0.1f, settings.Contrast);

            for (int i = 0; i < heightMap.Length; i++)
            {
                float heightValue = Mathf.Clamp01(heightMap[i]);

                float recess;

                if (settings.RemoveBroadLighting && referenceMap != null)
                {
                    float localAverage = Mathf.Clamp01(referenceMap[i]);
                    recess = Mathf.Max(0f, localAverage - heightValue + bias);
                }
                else
                {
                    recess = Mathf.Max(0f, (1f - heightValue) + bias);
                }

                recess = ApplyCenteredContrast(recess, contrast);

                float darkeningMultiplier = settings.RemoveBroadLighting ? 5.0f : 1.5f;
                float darkening = Mathf.Clamp01(recess * strength * darkeningMultiplier);

                if (settings.KeepMostlyWhite)
                {
                    darkening *= 0.75f;
                }

                aoValues[i] = Mathf.Clamp01(1f - darkening);
            }

            int blurRadius = Mathf.RoundToInt(settings.BlurRadius);

            if (blurRadius > 0)
            {
                aoValues = BoxBlurRepeat(aoValues, width, height, blurRadius);
            }

            ApplyAORange(aoValues, settings);

            return aoValues;
        }

        private static float[] BuildCavityAOValuesFromNormals(
      Vector3[] normals,
      int width,
      int height,
      TextureMapGenCavityAOSettings settings)
        {
            if (normals == null)
            {
                return null;
            }

            if (settings == null)
            {
                settings = new TextureMapGenCavityAOSettings();
            }

            int radius = Mathf.Clamp(Mathf.RoundToInt(settings.Radius), 1, 128);

            float[] detailValues = BuildNormalDetailValues(
                normals,
                width,
                height,
                radius,
                5.0f
            );

            float[] aoValues = new float[detailValues.Length];

            float strength = Mathf.Max(0f, settings.Strength);
            float bias = settings.Bias * 0.25f;
            float contrast = Mathf.Max(0.1f, settings.Contrast);

            for (int i = 0; i < detailValues.Length; i++)
            {
                float response = Mathf.Clamp01(detailValues[i] + bias);
                response = ApplyCenteredContrast(response, contrast);

                float darkening = Mathf.Clamp01(response * strength);

                if (settings.KeepMostlyWhite)
                {
                    darkening *= 0.75f;
                }

                aoValues[i] = Mathf.Clamp01(1f - darkening);
            }

            int blurRadius = Mathf.RoundToInt(settings.BlurRadius);

            if (blurRadius > 0)
            {
                aoValues = BoxBlurRepeat(aoValues, width, height, blurRadius);
            }

            ApplyAORange(aoValues, settings);

            return aoValues;
        }
        private static void ApplyAORange(
    float[] values,
    TextureMapGenCavityAOSettings settings)
        {
            if (values == null || settings == null)
            {
                return;
            }

            float darkest = Mathf.Clamp01(Mathf.Min(settings.DarkestOutput, settings.LightestOutput));
            float lightest = Mathf.Clamp01(Mathf.Max(settings.DarkestOutput, settings.LightestOutput));

            for (int i = 0; i < values.Length; i++)
            {
                values[i] = Mathf.Lerp(darkest, lightest, Mathf.Clamp01(values[i]));
            }
        }
        private static float[] BuildNormalDetailValues(
            Vector3[] normals,
            int width,
            int height,
            int radius,
            float detailScale)
        {
            float[] values = new float[normals.Length];

            radius = Mathf.Clamp(radius, 1, 64);
            detailScale = Mathf.Max(0.01f, detailScale);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector3 center = SampleNormal(normals, width, height, x, y);

                    float dotSum = 0f;
                    int count = 0;

                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            if (ox == 0 && oy == 0)
                            {
                                continue;
                            }

                            Vector3 neighbor = SampleNormal(
                                normals,
                                width,
                                height,
                                x + ox * radius,
                                y + oy * radius
                            );

                            dotSum += Mathf.Clamp(Vector3.Dot(center, neighbor), -1f, 1f);
                            count++;
                        }
                    }

                    float averageDot = count > 0 ? dotSum / count : 1f;
                    float detail = Mathf.Clamp01((1f - averageDot) * detailScale);

                    values[y * width + x] = detail;
                }
            }

            return values;
        }

        private static Vector3 SampleNormal(Vector3[] normals, int width, int height, int x, int y)
        {
            int rx = RepeatIndex(x, width);
            int ry = RepeatIndex(y, height);

            return normals[ry * width + rx];
        }

        private static NormalStorageMode ResolveNormalStorageMode(
            Texture2D normalTexture,
            TextureMapGenNormalInputSettings settings)
        {
            if (settings == null)
            {
                return NormalStorageMode.RGB;
            }

            switch (settings.ReadMode)
            {
                case TextureMapGenNormalInputReadMode.RGB:
                    return NormalStorageMode.RGB;

                case TextureMapGenNormalInputReadMode.RedGreen:
                    return NormalStorageMode.RedGreen;

                case TextureMapGenNormalInputReadMode.UnityPackedAG:
                    return NormalStorageMode.UnityPackedAG;

                case TextureMapGenNormalInputReadMode.Auto:
                default:
                    return AutoDetectNormalStorageMode(normalTexture);
            }
        }

        private static NormalStorageMode AutoDetectNormalStorageMode(Texture2D normalTexture)
        {
            if (normalTexture == null)
            {
                return NormalStorageMode.RGB;
            }

            string path = AssetDatabase.GetAssetPath(normalTexture);

            if (string.IsNullOrEmpty(path))
            {
                return NormalStorageMode.RGB;
            }

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

            if (importer == null || importer.textureType != TextureImporterType.NormalMap)
            {
                return NormalStorageMode.RGB;
            }

            string graphicsFormatName = normalTexture.graphicsFormat.ToString();
            string textureFormatName = normalTexture.format.ToString();

            string combined = (graphicsFormatName + " " + textureFormatName).ToUpperInvariant();

            if (combined.Contains("BC5") ||
                combined.Contains("EAC_RG") ||
                combined.Contains("R8G8") ||
                combined.Contains("R16G16") ||
                combined.Contains("RG16") ||
                combined.Contains("RG32"))
            {
                return NormalStorageMode.RedGreen;
            }

            return NormalStorageMode.UnityPackedAG;
        }

        private static Vector3 DecodeNormalPixel(Color32 c, NormalStorageMode storageMode)
        {
            float r = c.r / 255f;
            float g = c.g / 255f;
            float b = c.b / 255f;
            float a = c.a / 255f;

            Vector3 normal;

            switch (storageMode)
            {
                case NormalStorageMode.RedGreen:
                    {
                        float x = r * 2f - 1f;
                        float y = g * 2f - 1f;
                        float z = Mathf.Sqrt(Mathf.Max(0.0001f, 1f - Mathf.Clamp01(x * x + y * y)));

                        normal = new Vector3(x, y, z);
                        break;
                    }

                case NormalStorageMode.UnityPackedAG:
                    {
                        float x = a * 2f - 1f;
                        float y = g * 2f - 1f;
                        float z = Mathf.Sqrt(Mathf.Max(0.0001f, 1f - Mathf.Clamp01(x * x + y * y)));

                        normal = new Vector3(x, y, z);
                        break;
                    }

                case NormalStorageMode.RGB:
                default:
                    {
                        normal = new Vector3(
                            r * 2f - 1f,
                            g * 2f - 1f,
                            b * 2f - 1f
                        );

                        if (normal.sqrMagnitude <= 0.0001f)
                        {
                            normal = Vector3.forward;
                        }
                        else
                        {
                            normal.Normalize();
                        }

                        break;
                    }
            }

            return normal;
        }

        private static float[] BoxBlurRepeat(float[] source, int width, int height, int radius)
        {
            if (source == null)
            {
                return null;
            }

            radius = Mathf.Clamp(radius, 0, 64);

            if (radius <= 0 || width <= 1 || height <= 1)
            {
                float[] copy = new float[source.Length];
                System.Array.Copy(source, copy, source.Length);
                return copy;
            }

            int kernelSize = radius * 2 + 1;

            float[] horizontal = new float[source.Length];
            float[] result = new float[source.Length];

            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                float sum = 0f;

                for (int k = -radius; k <= radius; k++)
                {
                    int sx = RepeatIndex(k, width);
                    sum += source[row + sx];
                }

                for (int x = 0; x < width; x++)
                {
                    horizontal[row + x] = sum / kernelSize;

                    int removeX = RepeatIndex(x - radius, width);
                    int addX = RepeatIndex(x + radius + 1, width);

                    sum -= source[row + removeX];
                    sum += source[row + addX];
                }
            }

            for (int x = 0; x < width; x++)
            {
                float sum = 0f;

                for (int k = -radius; k <= radius; k++)
                {
                    int sy = RepeatIndex(k, height);
                    sum += horizontal[sy * width + x];
                }

                for (int y = 0; y < height; y++)
                {
                    result[y * width + x] = sum / kernelSize;

                    int removeY = RepeatIndex(y - radius, height);
                    int addY = RepeatIndex(y + radius + 1, height);

                    sum -= horizontal[removeY * width + x];
                    sum += horizontal[addY * width + x];
                }
            }

            return result;
        }

        private static Texture2D GenerateNormalTexture(
            float[] heightMap,
            int width,
            int height,
            TextureMapGenNormalSettings settings)
        {
            Texture2D normalTexture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                true
            );

            Color32[] normalPixels = new Color32[width * height];

            float strength = Mathf.Max(0.0001f, settings.Strength);

            for (int y = 0; y < height; y++)
            {
                int yDown = RepeatIndex(y - 1, height);
                int yUp = RepeatIndex(y + 1, height);

                for (int x = 0; x < width; x++)
                {
                    int xLeft = RepeatIndex(x - 1, width);
                    int xRight = RepeatIndex(x + 1, width);

                    float hLeft = heightMap[y * width + xLeft];
                    float hRight = heightMap[y * width + xRight];
                    float hDown = heightMap[yDown * width + x];
                    float hUp = heightMap[yUp * width + x];

                    float dx = (hLeft - hRight) * strength;
                    float dy = (hDown - hUp) * strength;

                    if (settings.FlipGreenChannel)
                    {
                        dy = -dy;
                    }

                    Vector3 normal = new Vector3(dx, dy, 1f);

                    if (settings.NormalizeOutput)
                    {
                        normal.Normalize();
                    }

                    normalPixels[y * width + x] = EncodeNormalToColor32(normal);
                }
            }

            normalTexture.SetPixels32(normalPixels);
            normalTexture.Apply(false, false);

            return normalTexture;
        }

        private static Texture2D CreateNormalTexture(
            Vector3[] normals,
            int width,
            int height,
            string textureName)
        {
            if (normals == null)
            {
                throw new System.ArgumentNullException(nameof(normals));
            }

            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                true
            );

            texture.name = string.IsNullOrEmpty(textureName)
                ? "TextureMapGen_Normal"
                : textureName;

            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[width * height];

            int count = Mathf.Min(pixels.Length, normals.Length);

            for (int i = 0; i < count; i++)
            {
                Vector3 normal = normals[i];

                if (normal.sqrMagnitude <= 0.0001f)
                {
                    normal = Vector3.forward;
                }
                else
                {
                    normal.Normalize();
                }

                pixels[i] = EncodeNormalToColor32(normal);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            return texture;
        }

        private static Texture2D CreateGrayscaleTexture(float[] values, int width, int height, string textureName)
        {
            if (values == null)
            {
                throw new System.ArgumentNullException(nameof(values));
            }

            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                true
            );

            texture.name = string.IsNullOrEmpty(textureName)
                ? "TextureMapGen_Grayscale"
                : textureName;

            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[width * height];

            int count = Mathf.Min(pixels.Length, values.Length);

            for (int i = 0; i < count; i++)
            {
                byte value = FloatToByte(values[i]);
                pixels[i] = new Color32(value, value, value, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            return texture;
        }

        private static MetallicMaskData BuildMetallicMaskData(
            Texture2D albedo,
            TextureMapGenMetallicMaskSettings settings)
        {
            Texture2D readable = CreateReadableCopy(albedo, false);

            if (readable == null)
            {
                throw new System.InvalidOperationException("Could not create a readable copy of the albedo texture.");
            }

            try
            {
                return BuildMetallicMaskDataFromPixels(
                    readable.GetPixels32(),
                    readable.width,
                    readable.height,
                    settings
                );
            }
            finally
            {
                Object.DestroyImmediate(readable);
            }
        }

        private static MetallicMaskData BuildMetallicMaskDataFromPixels(
            Color32[] sourcePixels,
            int width,
            int height,
            TextureMapGenMetallicMaskSettings settings)
        {
            if (sourcePixels == null)
            {
                throw new System.ArgumentNullException(nameof(sourcePixels));
            }

            if (settings == null)
            {
                settings = new TextureMapGenMetallicMaskSettings();
            }

            float[] metallicValues = new float[sourcePixels.Length];
            float[] selectionValues = new float[sourcePixels.Length];

            Color target = settings.TargetColor;

            float targetR = Mathf.Clamp01(target.r);
            float targetG = Mathf.Clamp01(target.g);
            float targetB = Mathf.Clamp01(target.b);

            float tolerance = Mathf.Clamp01(settings.ColorTolerance);
            float softness = Mathf.Clamp01(settings.EdgeSoftness);

            float selectedMetallic = Mathf.Clamp01(settings.SelectedMetallicValue);
            float unselectedMetallic = Mathf.Clamp01(settings.UnselectedMetallicValue);

            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 c = sourcePixels[i];

                float r = c.r / 255f;
                float g = c.g / 255f;
                float b = c.b / 255f;

                float selection = GetColorSimilaritySelection(
                    r,
                    g,
                    b,
                    targetR,
                    targetG,
                    targetB,
                    tolerance,
                    softness
                );

                selectionValues[i] = selection;

                metallicValues[i] = Mathf.Lerp(
                    unselectedMetallic,
                    selectedMetallic,
                    selection
                );
            }

            return new MetallicMaskData
            {
                Width = width,
                Height = height,
                Values = metallicValues,
                Selection = selectionValues
            };
        }

        private static float GetColorSimilaritySelection(
            float r,
            float g,
            float b,
            float targetR,
            float targetG,
            float targetB,
            float tolerance,
            float softness)
        {
            float dr = r - targetR;
            float dg = g - targetG;
            float db = b - targetB;

            float distance = Mathf.Sqrt((dr * dr) + (dg * dg) + (db * db)) / 1.7320508f;

            tolerance = Mathf.Clamp01(tolerance);
            softness = Mathf.Clamp01(softness);

            if (distance <= tolerance)
            {
                return 1f;
            }

            if (softness <= 0.0001f)
            {
                return 0f;
            }

            float fadeEnd = Mathf.Clamp01(tolerance + softness);

            if (distance >= fadeEnd)
            {
                return 0f;
            }

            return 1f - SmoothStep01(tolerance, fadeEnd, distance);
        }

        private static float SmoothStep01(float edge0, float edge1, float value)
        {
            if (edge1 <= edge0)
            {
                return value >= edge1 ? 1f : 0f;
            }

            float t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static int RepeatIndex(int index, int length)
        {
            if (length <= 1)
            {
                return 0;
            }

            int value = index % length;

            if (value < 0)
            {
                value += length;
            }

            return value;
        }

        private static float GetLuminance(float r, float g, float b)
        {
            return (r * 0.2126f) + (g * 0.7152f) + (b * 0.0722f);
        }

        private static float ApplyCenteredContrast(float value, float contrast)
        {
            return Mathf.Clamp01(((value - 0.5f) * contrast) + 0.5f);
        }

        private static Color32 EncodeNormalToColor32(Vector3 normal)
        {
            return new Color32(
                FloatToByte((normal.x * 0.5f) + 0.5f),
                FloatToByte((normal.y * 0.5f) + 0.5f),
                FloatToByte((normal.z * 0.5f) + 0.5f),
                255
            );
        }

        private static byte FloatToByte(float value)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}