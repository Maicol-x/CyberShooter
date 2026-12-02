using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using System.Globalization;
using System.Text;
namespace Veridian.TextureMapGen.Editor
{
    public class TextureMapGenState : ScriptableObject
    {
        public List<TextureMapGenInputSet> InputSets = new List<TextureMapGenInputSet>();
        public int ActiveInputIndex = 0;

        public bool UseMultipleTextureSets = false;

        public TextureMapGenNormalSettings NormalSettings = new TextureMapGenNormalSettings();
        public TextureMapGenSmoothnessSettings SmoothnessSettings = new TextureMapGenSmoothnessSettings();
        public TextureMapGenCavityAOSettings CavityAOSettings = new TextureMapGenCavityAOSettings();
        public TextureMapGenMetallicMaskSettings MetallicMaskSettings = new TextureMapGenMetallicMaskSettings();
        public TextureMapGenOutputSettings OutputSettings = new TextureMapGenOutputSettings();
        public TextureMapGenNormalInputSettings NormalInputSettings = new TextureMapGenNormalInputSettings();

        public TextureMapGenPreviewMode PreviewMode = TextureMapGenPreviewMode.GeneratedNormal;
        public bool ShowPreviewWindow = false;
        [Range(128, 4096)]
        public int PreviewMaxResolution = 1024;
        [System.NonSerialized]
        public TextureMapGenPreviewState PreviewState = TextureMapGenPreviewState.NotGenerated;

        [System.NonSerialized]
        public string PreviewStatusMessage = "No preview has been generated.";

        [System.NonSerialized]
        public string PreviewSignature = "";

        [System.NonSerialized]
        public System.DateTime LastPreviewUpdateTime;

        public TextureMapGenGenerationHistory History = new TextureMapGenGenerationHistory();

        public string LastValidationMessage = "";
        public MessageType LastValidationMessageType = MessageType.None;

        [System.NonSerialized]
        public Texture2D PreviewGeneratedNormal;
        [System.NonSerialized]
        public Texture2D PreviewGeneratedProcessedNormal;
        [System.NonSerialized]
        public Texture2D PreviewGeneratedSmoothness;
        [System.NonSerialized]
        public Texture2D PreviewGeneratedURPLitPacked;

        [System.NonSerialized]
        public Texture2D PreviewGeneratedHDRPMaskMap;
        [System.NonSerialized]
        public Texture2D PreviewGeneratedCavityAO;
        [System.NonSerialized]
        public Texture2D PreviewGeneratedHeight;
        [System.NonSerialized]
        public string PreviewLabel = "";

        [System.NonSerialized]
        public string LastGeneratedOutputDirectory = "";
        [System.NonSerialized]
        public Texture2D PreviewGeneratedMetallic;
        public bool HasAnyInputs
        {
            get
            {
                return InputSets != null && InputSets.Any(s => s != null && s.HasAnyInput());
            }
        }
        public bool HasGeneratedPreviewTextures
        {
            get
            {
                return PreviewGeneratedHeight != null ||
                       PreviewGeneratedNormal != null ||
                       PreviewGeneratedProcessedNormal != null ||
                       PreviewGeneratedSmoothness != null ||
                       PreviewGeneratedCavityAO != null ||
                       PreviewGeneratedMetallic != null ||
                       PreviewGeneratedURPLitPacked != null ||
                       PreviewGeneratedHDRPMaskMap != null;
            }
        }
        public int EnabledInputCount
        {
            get
            {
                if (InputSets == null)
                {
                    return 0;
                }

                return InputSets.Count(s => s != null && s.Enabled && s.HasAnyInput());
            }
        }
        public List<TextureMapGenInputSet> GetEnabledInputSets()
        {
            if (InputSets == null)
            {
                return new List<TextureMapGenInputSet>();
            }

            return InputSets
                .Where(s => s != null && s.Enabled)
                .ToList();
        }

        public List<TextureMapGenInputSet> GetEnabledInputSetsWithInputs()
        {
            if (InputSets == null)
            {
                return new List<TextureMapGenInputSet>();
            }

            return InputSets
                .Where(s => s != null && s.Enabled && s.HasAnyInput())
                .ToList();
        }
        public int GetClampedPreviewMaxResolution()
        {
            PreviewMaxResolution = Mathf.Clamp(PreviewMaxResolution, 128, 4096);
            return PreviewMaxResolution;
        }

        public void SetPreviewMaxResolution(int value)
        {
            int clampedValue = Mathf.Clamp(value, 128, 4096);

            if (PreviewMaxResolution == clampedValue)
            {
                return;
            }

            PreviewMaxResolution = clampedValue;
            MarkPreviewStale("Preview max resolution changed.");

            EditorUtility.SetDirty(this);
        }
        public bool TryGetEnabledQueueInputStructure(
            out TextureMapGenInputStructure structure,
            out string message)
        {
            structure = TextureMapGenInputStructure.None;
            message = "";

            List<TextureMapGenInputSet> enabledSets = GetEnabledInputSets();

            if (enabledSets.Count == 0)
            {
                message = "No enabled texture sets are in the queue.";
                return false;
            }

            int emptyCount = enabledSets.Count(s => s == null || !s.HasAnyInput());

            if (emptyCount > 0)
            {
                message =
                    "The enabled queue contains " + emptyCount +
                    " empty texture set(s). Assign source textures to them or disable them before generating enabled sets.";

                return false;
            }

            for (int i = 0; i < enabledSets.Count; i++)
            {
                TextureMapGenInputSet set = enabledSets[i];

                if (set == null || !set.HasAnyInput())
                {
                    continue;
                }

                TextureMapGenInputStructure currentStructure = set.GetInputStructure();

                if (structure == TextureMapGenInputStructure.None)
                {
                    structure = currentStructure;
                    continue;
                }

                if (currentStructure != structure)
                {
                    message =
                        "Enabled texture sets do not use the same input structure. " +
                        "Expected " + TextureMapGenInputSet.GetInputStructureLabel(structure) +
                        ", but set " + (i + 1) + " uses " +
                        TextureMapGenInputSet.GetInputStructureLabel(currentStructure) + ".";

                    return false;
                }
            }

            if (structure == TextureMapGenInputStructure.None)
            {
                message = "No enabled texture sets have source textures assigned.";
                return false;
            }

            message =
                "Enabled queue is valid. " +
                enabledSets.Count + " set(s) will share the same settings. Input structure: " +
                TextureMapGenInputSet.GetInputStructureLabel(structure) + ".";

            return true;
        }
        private void OnEnable()
        {
            hideFlags = HideFlags.DontSave;
        }

        private void OnDisable()
        {
            ClearPreviewTextures();
        }

        public void Initialize()
        {
            if (InputSets == null)
            {
                InputSets = new List<TextureMapGenInputSet>();
            }

            if (InputSets.Count == 0)
            {
                InputSets.Add(new TextureMapGenInputSet());
            }

            ActiveInputIndex = Mathf.Clamp(ActiveInputIndex, 0, Mathf.Max(0, InputSets.Count - 1));

            if (NormalSettings == null)
            {
                NormalSettings = new TextureMapGenNormalSettings();
            }
            if (NormalInputSettings == null)
            {
                NormalInputSettings = new TextureMapGenNormalInputSettings();
            }
            if (SmoothnessSettings == null)
            {
                SmoothnessSettings = new TextureMapGenSmoothnessSettings();
            }

            if (CavityAOSettings == null)
            {
                CavityAOSettings = new TextureMapGenCavityAOSettings();
            }

            if (MetallicMaskSettings == null)
            {
                MetallicMaskSettings = new TextureMapGenMetallicMaskSettings();
            }

            if (OutputSettings == null)
            {
                OutputSettings = new TextureMapGenOutputSettings();
            }

            if (string.IsNullOrWhiteSpace(OutputSettings.OutputPath))
            {
                OutputSettings.OutputPath = TextureMapGenGUIUtility.GetOutputPath();
            }
            else
            {
                OutputSettings.OutputPath = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                    OutputSettings.OutputPath,
                    TextureMapGenGUIUtility.DefaultGeneratedPath
                );
            }

            if (History == null)
            {
                History = new TextureMapGenGenerationHistory();
            }
        }

        public TextureMapGenInputSet GetActiveInputSet()
        {
            EnsureOneInputSet();

            ActiveInputIndex = Mathf.Clamp(ActiveInputIndex, 0, InputSets.Count - 1);
            return InputSets[ActiveInputIndex];
        }

        public void SetActiveInputIndex(int index)
        {
            EnsureOneInputSet();

            int oldIndex = ActiveInputIndex;
            ActiveInputIndex = Mathf.Clamp(index, 0, InputSets.Count - 1);

            if (ActiveInputIndex != oldIndex)
            {
                MarkPreviewStale("The active texture set changed.");
            }
        }

        public void EnsureOneInputSet()
        {
            if (InputSets == null)
            {
                InputSets = new List<TextureMapGenInputSet>();
            }

            if (InputSets.Count == 0)
            {
                InputSets.Add(new TextureMapGenInputSet());
                ActiveInputIndex = 0;
            }
        }

        public void AddEmptyInputSet()
        {
            EnsureOneInputSet();

            Undo.RecordObject(this, "Add Texture Map Gen Input Set");

            InputSets.Add(new TextureMapGenInputSet());
            ActiveInputIndex = InputSets.Count - 1;

            ResetValidationMessage();
            MarkPreviewStale("A new active texture set was added.");

            EditorUtility.SetDirty(this);
        }

        public TextureMapGenInputSet AddExplicitInputSet(
       Texture2D albedo,
       Texture2D normal,
       string baseNameOverride = "")
        {
            if (albedo == null && normal == null)
            {
                return null;
            }

            EnsureOneInputSet();

            Undo.RecordObject(this, "Add Texture Map Gen Input Set");

            TextureMapGenInputSet target = GetReusableEmptyInputSet();

            if (target == null)
            {
                target = new TextureMapGenInputSet();
                InputSets.Add(target);
            }

            target.Albedo = albedo;
            target.Normal = normal;
            target.BaseNameOverride = TextureMapGenGUIUtility.SanitizeFileName(baseNameOverride);
            target.ResetStatus();

            ActiveInputIndex = Mathf.Clamp(InputSets.IndexOf(target), 0, InputSets.Count - 1);

            ResetValidationMessage();
            MarkPreviewStale("A source texture set was assigned.");

            EditorUtility.SetDirty(this);

            return target;
        }

        public void AssignTextureToInputSet(
      TextureMapGenInputSet targetSet,
      Texture2D texture,
      TextureMapGenInputRole role)
        {
            EnsureOneInputSet();

            if (targetSet == null)
            {
                targetSet = GetActiveInputSet();
            }

            if (!InputSets.Contains(targetSet))
            {
                InputSets.Add(targetSet);
            }

            Undo.RecordObject(this, "Assign Texture Map Gen Texture Slot");

            switch (role)
            {
                case TextureMapGenInputRole.Albedo:
                    targetSet.Albedo = texture;
                    break;

                case TextureMapGenInputRole.Normal:
                    targetSet.Normal = texture;
                    break;

                default:
                    Debug.LogWarning("[Texture Map Gen] Ignored texture assignment because the target slot was not Albedo or Normal.");
                    return;
            }

            targetSet.ResetStatus();

            ActiveInputIndex = Mathf.Clamp(InputSets.IndexOf(targetSet), 0, InputSets.Count - 1);

            ResetValidationMessage();
            MarkPreviewStale("A source texture assignment changed.");

            EditorUtility.SetDirty(this);
        }

        private TextureMapGenInputSet GetReusableEmptyInputSet()
        {
            EnsureOneInputSet();

            for (int i = 0; i < InputSets.Count; i++)
            {
                TextureMapGenInputSet set = InputSets[i];

                if (set == null)
                {
                    continue;
                }

                bool isReusable =
                    set.Enabled &&
                    !set.HasAnyInput() &&
                    string.IsNullOrWhiteSpace(set.BaseNameOverride);

                if (isReusable)
                {
                    return set;
                }
            }

            return null;
        }

        public void RemoveInputSetAt(int index)
        {
            if (InputSets == null || index < 0 || index >= InputSets.Count)
            {
                return;
            }

            Undo.RecordObject(this, "Remove Texture Map Gen Input Set");

            InputSets.RemoveAt(index);

            if (InputSets.Count == 0)
            {
                InputSets.Add(new TextureMapGenInputSet());
            }

            ActiveInputIndex = Mathf.Clamp(ActiveInputIndex, 0, InputSets.Count - 1);

            ResetValidationMessage();
            MarkPreviewStale("A texture set was removed.");

            EditorUtility.SetDirty(this);
        }

        public void ClearInputSets()
        {
            Undo.RecordObject(this, "Clear Texture Map Gen Input Sets");

            InputSets.Clear();
            InputSets.Add(new TextureMapGenInputSet());
            ActiveInputIndex = 0;

            ResetValidationMessage();
            ClearPreviewTextures();

            EditorUtility.SetDirty(this);
        }

        public void RemoveMissingInputSets()
        {
            if (InputSets == null)
            {
                return;
            }

            Undo.RecordObject(this, "Remove Missing Texture Map Gen Input Sets");

            InputSets.RemoveAll(s => s == null || !s.HasAnyInput());

            if (InputSets.Count == 0)
            {
                InputSets.Add(new TextureMapGenInputSet());
            }

            ActiveInputIndex = Mathf.Clamp(ActiveInputIndex, 0, InputSets.Count - 1);

            ResetValidationMessage();
            MarkPreviewStale("Texture set availability changed.");

            EditorUtility.SetDirty(this);
        }

        public List<Texture2D> GetAllSourceTextures()
        {
            HashSet<Texture2D> textures = new HashSet<Texture2D>();

            if (InputSets != null)
            {
                for (int i = 0; i < InputSets.Count; i++)
                {
                    TextureMapGenInputSet set = InputSets[i];

                    if (set == null)
                    {
                        continue;
                    }

                    if (set.Albedo != null)
                    {
                        textures.Add(set.Albedo);
                    }

                    if (set.Normal != null)
                    {
                        textures.Add(set.Normal);
                    }
                }
            }

            return textures.ToList();
        }

        public void ResetStatuses()
        {
            if (InputSets == null)
            {
                return;
            }

            Undo.RecordObject(this, "Reset Texture Map Gen Status");

            for (int i = 0; i < InputSets.Count; i++)
            {
                if (InputSets[i] != null)
                {
                    InputSets[i].ResetStatus();
                }
            }

            ResetValidationMessage();
            EditorUtility.SetDirty(this);
        }

        public void ResetValidationMessage()
        {
            LastValidationMessage = "";
            LastValidationMessageType = MessageType.None;
        }

        public void SetValidationMessage(string message, MessageType type)
        {
            LastValidationMessage = message ?? "";
            LastValidationMessageType = type;
            EditorUtility.SetDirty(this);
        }

        public string GetResolvedBaseName(TextureMapGenInputSet set)
        {
            string baseName = OutputSettings != null ? OutputSettings.BaseName : "TextureMap";

            if (OutputSettings != null && OutputSettings.UseInputNameAsBaseName && set != null)
            {
                baseName = set.GetDisplayName();
            }

            baseName = TextureMapGenGUIUtility.SanitizeFileName(baseName);

            if (string.IsNullOrEmpty(baseName))
            {
                baseName = "TextureMap";
            }

            return baseName;
        }

        public void SetGeneratedNormalPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedNormal, texture);
            PreviewLabel = label ?? "";
        }

        public void SetGeneratedSmoothnessPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedSmoothness, texture);
            PreviewLabel = label ?? "";
        }
        public void SetGeneratedHeightPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedHeight, texture);
            PreviewLabel = label ?? "";
        }
        public void SetGeneratedProcessedNormalPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedProcessedNormal, texture);
            PreviewLabel = label ?? "";
        }
        public void SetGeneratedCavityAOPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedCavityAO, texture);
            PreviewLabel = label ?? "";
        }
        public void SetGeneratedMetallicPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedMetallic, texture);
            PreviewLabel = label ?? "";
        }
        public void SetGeneratedURPLitPackedPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedURPLitPacked, texture);
            PreviewLabel = label ?? "";
        }

        public void SetGeneratedHDRPMaskMapPreview(Texture2D texture, string label)
        {
            ReplacePreviewTexture(ref PreviewGeneratedHDRPMaskMap, texture);
            PreviewLabel = label ?? "";
        }
        public void ClearPreviewTextures()
        {
            ClearPreviewTextures(true);
        }

        public void ClearPreviewTextures(bool resetPreviewLifecycle)
        {
            ReplacePreviewTexture(ref PreviewGeneratedHeight, null);
            ReplacePreviewTexture(ref PreviewGeneratedNormal, null);
            ReplacePreviewTexture(ref PreviewGeneratedProcessedNormal, null);
            ReplacePreviewTexture(ref PreviewGeneratedSmoothness, null);
            ReplacePreviewTexture(ref PreviewGeneratedCavityAO, null);
            ReplacePreviewTexture(ref PreviewGeneratedMetallic, null);
            ReplacePreviewTexture(ref PreviewGeneratedURPLitPacked, null);
            ReplacePreviewTexture(ref PreviewGeneratedHDRPMaskMap, null);

            PreviewLabel = "";

            if (resetPreviewLifecycle)
            {
                MarkPreviewNotGenerated("No preview has been generated.");
            }
        }
        public bool MarkPreviewNotGenerated(string message = null)
        {
            string nextMessage = string.IsNullOrWhiteSpace(message)
                ? "No preview has been generated."
                : message;

            bool changed =
                PreviewState != TextureMapGenPreviewState.NotGenerated ||
                PreviewStatusMessage != nextMessage ||
                !string.IsNullOrEmpty(PreviewSignature);

            PreviewState = TextureMapGenPreviewState.NotGenerated;
            PreviewStatusMessage = nextMessage;
            PreviewSignature = "";
            LastPreviewUpdateTime = default;

            if (changed)
            {
                EditorUtility.SetDirty(this);
            }

            return changed;
        }

        public bool MarkPreviewStale(string reason = null)
        {
            if (!HasGeneratedPreviewTextures)
            {
                return MarkPreviewNotGenerated(
                    string.IsNullOrWhiteSpace(reason)
                        ? "No preview has been generated."
                        : "No preview has been generated. " + reason
                );
            }

            string nextMessage = string.IsNullOrWhiteSpace(reason)
                ? "Preview is stale. Click Update Preview to regenerate it."
                : "Preview is stale. " + reason + " Click Update Preview to regenerate it.";

            bool changed =
                PreviewState != TextureMapGenPreviewState.Stale ||
                PreviewStatusMessage != nextMessage;

            PreviewState = TextureMapGenPreviewState.Stale;
            PreviewStatusMessage = nextMessage;

            if (changed)
            {
                EditorUtility.SetDirty(this);
            }

            return changed;
        }

        public bool MarkPreviewGenerating(string message = null)
        {
            string nextMessage = string.IsNullOrWhiteSpace(message)
                ? "Generating preview maps..."
                : message;

            bool changed =
                PreviewState != TextureMapGenPreviewState.Generating ||
                PreviewStatusMessage != nextMessage;

            PreviewState = TextureMapGenPreviewState.Generating;
            PreviewStatusMessage = nextMessage;

            if (changed)
            {
                EditorUtility.SetDirty(this);
            }

            return changed;
        }

        public bool MarkPreviewCurrent(string message, string previewSignature)
        {
            string nextMessage = string.IsNullOrWhiteSpace(message)
                ? "Preview is current."
                : message;

            previewSignature = previewSignature ?? "";

            bool changed =
                PreviewState != TextureMapGenPreviewState.Current ||
                PreviewStatusMessage != nextMessage ||
                PreviewSignature != previewSignature;

            PreviewState = TextureMapGenPreviewState.Current;
            PreviewStatusMessage = nextMessage;
            PreviewSignature = previewSignature;
            LastPreviewUpdateTime = System.DateTime.Now;

            if (changed)
            {
                EditorUtility.SetDirty(this);
            }

            return changed;
        }

        public bool MarkPreviewError(string message)
        {
            string nextMessage = string.IsNullOrWhiteSpace(message)
                ? "Preview generation failed."
                : message;

            bool changed =
                PreviewState != TextureMapGenPreviewState.Error ||
                PreviewStatusMessage != nextMessage;

            PreviewState = TextureMapGenPreviewState.Error;
            PreviewStatusMessage = nextMessage;

            if (changed)
            {
                EditorUtility.SetDirty(this);
            }

            return changed;
        }
        public string BuildPreviewSignature()
        {
            Initialize();

            StringBuilder builder = new StringBuilder(2048);

            TextureMapGenInputSet activeSet = GetActiveInputSet();

            builder.Append("ActiveIndex=").Append(ActiveInputIndex).Append(';');
            builder.Append("PreviewMaxResolution=").Append(GetClampedPreviewMaxResolution()).Append(';');

            AppendTextureSignature(builder, "Albedo", activeSet != null ? activeSet.Albedo : null);
            AppendTextureSignature(builder, "Normal", activeSet != null ? activeSet.Normal : null);

            builder.Append("NormalSettings=").Append(JsonUtility.ToJson(NormalSettings)).Append(';');
            builder.Append("NormalInputSettings=").Append(JsonUtility.ToJson(NormalInputSettings)).Append(';');
            builder.Append("SmoothnessSettings=").Append(JsonUtility.ToJson(SmoothnessSettings)).Append(';');
            builder.Append("CavityAOSettings=").Append(JsonUtility.ToJson(CavityAOSettings)).Append(';');
            builder.Append("MetallicMaskSettings=").Append(JsonUtility.ToJson(MetallicMaskSettings)).Append(';');

            if (OutputSettings != null)
            {
                builder.Append("PipelineTarget=").Append(OutputSettings.RenderPipelineTarget).Append(';');
                builder.Append("SaveSeparateMaps=").Append(OutputSettings.SaveSeparateMaps).Append(';');
                builder.Append("SaveHeightEstimate=").Append(OutputSettings.SaveHeightEstimate).Append(';');
                builder.Append("SaveURPPacked=").Append(OutputSettings.SaveUnityMetallicSmoothnessMap).Append(';');
                builder.Append("SaveHDRPMask=").Append(OutputSettings.SaveHDRPMaskMap).Append(';');
                builder.Append("GenerateURPMaterial=").Append(OutputSettings.GenerateURPLitMaterial).Append(';');
                builder.Append("GenerateHDRPMaterial=").Append(OutputSettings.GenerateHDRPLitMaterial).Append(';');

                AppendFloatSignature(builder, "DefaultMetallic", OutputSettings.DefaultMetallicValue);
                AppendFloatSignature(builder, "DefaultAO", OutputSettings.DefaultAOValue);
                AppendFloatSignature(builder, "DefaultSmoothness", OutputSettings.DefaultSmoothnessValue);
                AppendFloatSignature(builder, "URPBlue", OutputSettings.URPUnusedBlueValue);
                AppendFloatSignature(builder, "HDRPDetailMask", OutputSettings.HDRPDetailMaskValue);
            }

            return builder.ToString();
        }
        private static void AppendTextureSignature(StringBuilder builder, string label, Texture2D texture)
        {
            builder.Append(label).Append('=');

            if (texture == null)
            {
                builder.Append("null;");
                return;
            }

            string path = AssetDatabase.GetAssetPath(texture);

#if UNITY_6000_5_OR_NEWER
            string objectIdentity = texture.GetEntityId().ToString();
#else
    string objectIdentity = texture.GetInstanceID().ToString(CultureInfo.InvariantCulture);
#endif

            builder
                .Append(objectIdentity)
                .Append('|')
                .Append(path)
                .Append('|')
                .Append(texture.width)
                .Append('x')
                .Append(texture.height)
                .Append('|')
                .Append(texture.graphicsFormat)
                .Append(';');
        }

        private static void AppendFloatSignature(StringBuilder builder, string label, float value)
        {
            builder
                .Append(label)
                .Append('=')
                .Append(value.ToString("R", CultureInfo.InvariantCulture))
                .Append(';');
        }
        private void ReplacePreviewTexture(ref Texture2D target, Texture2D replacement)
        {
            if (replacement != null)
            {
                replacement.hideFlags = HideFlags.HideAndDontSave;
                replacement.wrapMode = TextureWrapMode.Repeat;
                replacement.filterMode = FilterMode.Bilinear;
            }

            if (target != null && target != replacement)
            {
                UnityEngine.Object.DestroyImmediate(target);
            }

            target = replacement;
        }
    }
}