using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public class TextureMapGenPanel : ITextureMapGenPanel
    {
        private TextureMapGenState _state;
        private TextureMapGenDrawer _drawer;
        private EditorWindow _hostWindow;
        private TextureMapGenPreviewWindow _previewWindowInstance;

        public TextureMapGenState State
        {
            get { return _state; }
        }

        public void OnEnable(EditorWindow hostWindow)
        {
            _hostWindow = hostWindow;

            if (_state == null)
            {
                _state = ScriptableObject.CreateInstance<TextureMapGenState>();
                _state.Initialize();
            }

            if (_drawer == null)
            {
                _drawer = new TextureMapGenDrawer(this);
            }

            FindPreviewWindowInstance();

            if (_state.ShowPreviewWindow && _previewWindowInstance == null)
            {
                OpenPreviewWindow();
            }

            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        public void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;

            ClosePreviewWindow();

            if (_state != null)
            {
                _state.ClearPreviewTextures();
                Object.DestroyImmediate(_state);
                _state = null;
            }

            _drawer = null;
            _hostWindow = null;
            _previewWindowInstance = null;
        }

        public void OnGUI()
        {
            if (_state == null || _drawer == null)
            {
                return;
            }

            if (_state.ShowPreviewWindow && _previewWindowInstance == null)
            {
                FindPreviewWindowInstance();

                if (_previewWindowInstance == null)
                {
                    _state.ShowPreviewWindow = false;
                }
            }

            if (_previewWindowInstance != null)
            {
                _previewWindowInstance.AssignState(this, _state);
            }

            _drawer.DrawGUI(_state);

            RefreshPreviewLifecycleFromCurrentState();
        }
        private void RefreshPreviewLifecycleFromCurrentState()
        {
            if (_state == null)
            {
                return;
            }

            if (_state.PreviewState == TextureMapGenPreviewState.Generating)
            {
                return;
            }

            if (!_state.HasGeneratedPreviewTextures)
            {
                if (_state.PreviewState != TextureMapGenPreviewState.NotGenerated)
                {
                    if (_state.MarkPreviewNotGenerated("No preview has been generated."))
                    {
                        RequestRepaint();
                    }
                }

                return;
            }

            string currentSignature = _state.BuildPreviewSignature();

            if (!string.Equals(currentSignature, _state.PreviewSignature, System.StringComparison.Ordinal))
            {
                if (_state.MarkPreviewStale("Inputs or preview-relevant settings changed."))
                {
                    RequestRepaint();
                }
            }
        }
        public void RequestRepaint()
        {
            if (_hostWindow != null)
            {
                _hostWindow.Repaint();
            }

            if (_previewWindowInstance != null)
            {
                _previewWindowInstance.Repaint();
            }
        }
        public void TogglePreviewWindow(bool show)
        {
            if (_state == null)
            {
                return;
            }

            if (_state.ShowPreviewWindow == show)
            {
                if (show && _previewWindowInstance == null)
                {
                    OpenPreviewWindow();
                }

                return;
            }

            Undo.RecordObject(_state, "Toggle Texture Map Gen Preview Window");

            _state.ShowPreviewWindow = show;

            if (_state.ShowPreviewWindow)
            {
                OpenPreviewWindow();
            }
            else
            {
                ClosePreviewWindow();
            }

            EditorUtility.SetDirty(_state);
            RequestRepaint();
        }

        private void FindPreviewWindowInstance()
        {
            TextureMapGenPreviewWindow[] windows = Resources.FindObjectsOfTypeAll<TextureMapGenPreviewWindow>();
            _previewWindowInstance = windows.Length > 0 ? windows[0] : null;

            if (_previewWindowInstance != null)
            {
                _previewWindowInstance.AssignState(this, _state);
            }
        }

        private void OpenPreviewWindow()
        {
            if (_state == null)
            {
                return;
            }

            _previewWindowInstance = TextureMapGenPreviewWindow.OpenWindow(this, _state);
            _state.ShowPreviewWindow = true;

            if (_previewWindowInstance != null)
            {
                _previewWindowInstance.AssignState(this, _state);
            }
        }

        private void ClosePreviewWindow()
        {
            FindPreviewWindowInstance();

            if (_previewWindowInstance != null)
            {
                _previewWindowInstance.Close();
                _previewWindowInstance = null;
            }

            if (_state != null)
            {
                _state.ShowPreviewWindow = false;
            }
        }

        private void SendResultsToPreviewWindow()
        {
            FindPreviewWindowInstance();

            if (_previewWindowInstance != null)
            {
                _previewWindowInstance.AssignState(this, _state);
                _previewWindowInstance.UpdatePreviewData();
            }
        }

        private void OnBeforeAssemblyReload()
        {
            if (_state != null)
            {
                _state.ClearPreviewTextures();
            }
        }




        public bool EvaluateCurrentSetup()
        {
            return EvaluateSetupForTargets(false);
        }

        public bool EvaluateEnabledSetQueue()
        {
            return EvaluateSetupForTargets(true);
        }

        private bool EvaluateSetupForTargets(bool processEnabledSets)
        {
            if (_state == null)
            {
                return false;
            }

            _state.Initialize();

            if (processEnabledSets && !_state.UseMultipleTextureSets)
            {
                _state.SetValidationMessage(
                    "Enable Apply Same Settings to Multiple Sets before evaluating the enabled queue.",
                    MessageType.Warning
                );

                RequestRepaint();
                return false;
            }

            List<TextureMapGenInputSet> setsToEvaluate = GetInputSetsForProcessingMode(
                processEnabledSets,
                false
            );

            string targetLabel = processEnabledSets
                ? "enabled texture set queue"
                : "active texture set";

            if (setsToEvaluate.Count == 0)
            {
                _state.SetValidationMessage(
                    "No " + targetLabel + " was available for evaluation.",
                    MessageType.Warning
                );

                RequestRepaint();
                return false;
            }

            ResetTargetSetStatuses(setsToEvaluate);

            if (processEnabledSets)
            {
                if (!ValidateEnabledQueueInputStructure(setsToEvaluate, out string queueError))
                {
                    _state.SetValidationMessage(
                        queueError,
                        MessageType.Warning
                    );

                    EditorUtility.SetDirty(_state);
                    RequestRepaint();
                    return false;
                }
            }

            if (!HasAnyOutputEnabled())
            {
                _state.SetValidationMessage(
                    "Enable at least one output before evaluation: separate maps, URP Lit packed map, HDRP mask map, or generated material.",
                    MessageType.Warning
                );

                EditorUtility.SetDirty(_state);
                RequestRepaint();
                return false;
            }

            int readyCount = 0;
            int errorCount = 0;
            int evaluatedCount = 0;

            for (int i = 0; i < setsToEvaluate.Count; i++)
            {
                TextureMapGenInputSet set = setsToEvaluate[i];

                if (set == null)
                {
                    continue;
                }

                evaluatedCount++;

                if (EvaluateSingleInputSet(set, out string error))
                {
                    readyCount++;
                }
                else
                {
                    errorCount++;
                    set.Status = TextureMapGenStatus.Error;
                    set.ErrorMessage = string.IsNullOrWhiteSpace(error)
                        ? "Evaluation failed for this texture set."
                        : error;
                }
            }

            if (evaluatedCount == 0)
            {
                _state.SetValidationMessage(
                    "No " + targetLabel + " was available for evaluation.",
                    MessageType.Warning
                );

                EditorUtility.SetDirty(_state);
                RequestRepaint();
                return false;
            }

            if (errorCount > 0)
            {
                _state.SetValidationMessage(
                    "Evaluation completed with " + errorCount + " issue(s). Fix the marked " +
                    (processEnabledSets ? "enabled texture set(s)" : "active texture set") +
                    " before generation.",
                    MessageType.Warning
                );

                EditorUtility.SetDirty(_state);
                RequestRepaint();
                return false;
            }

            _state.SetValidationMessage(
                "Evaluation passed. " + readyCount + " " +
                (processEnabledSets ? "enabled texture set(s)" : "active texture set") +
                " ready for generation.",
                MessageType.Info
            );

            EditorUtility.SetDirty(_state);
            RequestRepaint();

            return readyCount > 0;
        }

        private void ResetTargetSetStatuses(List<TextureMapGenInputSet> sets)
        {
            if (sets == null)
            {
                return;
            }

            for (int i = 0; i < sets.Count; i++)
            {
                if (sets[i] != null)
                {
                    sets[i].ResetStatus();
                }
            }
        }

        private bool ValidateEnabledQueueInputStructure(
            List<TextureMapGenInputSet> enabledSets,
            out string error)
        {
            error = "";

            if (enabledSets == null || enabledSets.Count == 0)
            {
                error = "No enabled texture sets are available for queue generation.";
                return false;
            }

            int emptyCount = 0;

            for (int i = 0; i < enabledSets.Count; i++)
            {
                TextureMapGenInputSet set = enabledSets[i];

                if (set == null || !set.HasAnyInput())
                {
                    emptyCount++;

                    if (set != null)
                    {
                        set.Status = TextureMapGenStatus.Error;
                        set.ErrorMessage = "This enabled queue set has no source texture assigned.";
                    }
                }
            }

            if (emptyCount > 0)
            {
                error =
                    "The enabled queue contains " + emptyCount +
                    " empty texture set(s). Assign source textures to them or disable them before generating enabled sets.";

                return false;
            }

            TextureMapGenInputStructure expectedStructure = TextureMapGenInputStructure.None;
            bool hasMismatch = false;

            for (int i = 0; i < enabledSets.Count; i++)
            {
                TextureMapGenInputSet set = enabledSets[i];

                if (set == null || !set.HasAnyInput())
                {
                    continue;
                }

                TextureMapGenInputStructure currentStructure = set.GetInputStructure();

                if (expectedStructure == TextureMapGenInputStructure.None)
                {
                    expectedStructure = currentStructure;
                    continue;
                }

                if (currentStructure != expectedStructure)
                {
                    hasMismatch = true;

                    set.Status = TextureMapGenStatus.Error;
                    set.ErrorMessage =
                        "This enabled set uses " +
                        TextureMapGenInputSet.GetInputStructureLabel(currentStructure) +
                        ", but the enabled queue expects " +
                        TextureMapGenInputSet.GetInputStructureLabel(expectedStructure) + ".";
                }
            }

            if (expectedStructure == TextureMapGenInputStructure.None)
            {
                error = "No enabled texture sets have source textures assigned.";
                return false;
            }

            if (hasMismatch)
            {
                error =
                    "Enabled texture sets must use the same input structure before queue generation. " +
                    "Make all enabled sets use " +
                    TextureMapGenInputSet.GetInputStructureLabel(expectedStructure) +
                    ", or process the sets one at a time with Generate Active Set.";

                return false;
            }

            return true;
        }
        private bool ValidateRequiredTextureCopyAccess(
    TextureMapGenInputSet set,
    bool requiresAlbedo,
    bool requiresNormal,
    out string error)
        {
            error = "";

            if (set == null)
            {
                error = "Texture set is null.";
                return false;
            }

            if (requiresAlbedo && set.Albedo != null)
            {
                if (!TextureMapGenProcessor.CanCreateReadableCopyForValidation(
                        set.Albedo,
                        false,
                        out string albedoCopyMessage))
                {
                    error = "Albedo / Color texture copy validation failed: " + albedoCopyMessage;
                    return false;
                }
            }

            if (requiresNormal && set.Normal != null)
            {
                if (!TextureMapGenProcessor.CanCreateReadableCopyForValidation(
                        set.Normal,
                        true,
                        out string normalCopyMessage))
                {
                    error = "Normal texture copy validation failed: " + normalCopyMessage;
                    return false;
                }
            }

            return true;
        }
        private bool EvaluateSingleInputSet(TextureMapGenInputSet set, out string error)
        {
            error = "";

            if (set == null)
            {
                error = "Texture set is null.";
                return false;
            }

            set.ResetStatus();

            if (!set.HasAnyInput())
            {
                error = "No texture assigned.";
                return false;
            }

            if (HasBlockingPackedOutputRequest())
            {
                error = GetPackedOutputValidationMessage();
                return false;
            }

            bool separateMapsEnabled =
                _state.OutputSettings != null &&
                _state.OutputSettings.SaveSeparateMaps;

            bool needsHeightEstimate =
                separateMapsEnabled &&
                _state.OutputSettings != null &&
                _state.OutputSettings.SaveHeightEstimate;

            bool smoothnessFromNormal =
                _state.SmoothnessSettings != null &&
                _state.SmoothnessSettings.GenerateSmoothness &&
                _state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail;

            bool smoothnessFromMetallic =
                _state.SmoothnessSettings != null &&
                _state.SmoothnessSettings.GenerateSmoothness &&
                _state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.MetallicMask;

            bool cavityCanUseNormal =
                _state.CavityAOSettings != null &&
                _state.CavityAOSettings.GenerateCavityAO &&
                _state.CavityAOSettings.PreferNormalInputWhenAvailable &&
                set.Normal != null;

            bool needsGeneratedNormalFromAlbedo =
                separateMapsEnabled &&
                _state.NormalSettings != null &&
                _state.NormalSettings.GenerateNormal;

            bool needsProcessedNormal =
                separateMapsEnabled &&
                _state.NormalInputSettings != null &&
                _state.NormalInputSettings.ProcessNormalInput;

            bool requiresAlbedo =
                needsHeightEstimate ||
                needsGeneratedNormalFromAlbedo ||
                (
                    _state.MetallicMaskSettings != null &&
                    _state.MetallicMaskSettings.GenerateMetallic
                ) ||
                smoothnessFromMetallic ||
                (
                    _state.SmoothnessSettings != null &&
                    _state.SmoothnessSettings.GenerateSmoothness &&
                    !smoothnessFromNormal
                ) ||
                (
                    _state.CavityAOSettings != null &&
                    _state.CavityAOSettings.GenerateCavityAO &&
                    !cavityCanUseNormal
                );

            bool requiresNormal =
                needsProcessedNormal ||
                smoothnessFromNormal ||
                (
                    _state.CavityAOSettings != null &&
                    _state.CavityAOSettings.GenerateCavityAO &&
                    set.Albedo == null &&
                    _state.CavityAOSettings.PreferNormalInputWhenAvailable
                );

            if (requiresAlbedo && set.Albedo == null)
            {
                error = "The selected output settings require an albedo / color texture.";
                return false;
            }

            if (requiresNormal && set.Normal == null)
            {
                error = "The selected output settings require a normal texture.";
                return false;
            }

            if (smoothnessFromMetallic &&
                (_state.MetallicMaskSettings == null || !_state.MetallicMaskSettings.GenerateMetallic))
            {
                error = "Smoothness Source is set to Metallic Mask, but Color-to-Metallic Mask generation is disabled.";
                return false;
            }

            if (!ValidateRequiredTextureCopyAccess(
                    set,
                    requiresAlbedo,
                    requiresNormal,
                    out string copyError))
            {
                error = copyError;
                return false;
            }

            string outputPath = _state.OutputSettings != null
                ? _state.OutputSettings.OutputPath
                : "";

            if (!TextureMapGenGUIUtility.TryNormalizeProjectAssetPath(outputPath, out _))
            {
                error = "Output path must be inside the Assets folder.";
                return false;
            }

            set.Status = TextureMapGenStatus.Ready;
            set.ErrorMessage = "";

            return true;
        }
        public void GenerateProcessedNormalPreview()
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            if (activeSet == null || activeSet.Normal == null)
            {
                _state.SetValidationMessage(
                    "Assign a normal texture before generating a processed normal preview.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            Texture2D processedPreview = null;

            try
            {
                EditorUtility.DisplayProgressBar(
                    "Texture Map Gen",
                    "Processing normal preview...",
                    0.5f
                );

                processedPreview = TextureMapGenProcessor.ProcessNormalInput(
                    activeSet.Normal,
                    _state.NormalInputSettings
                );

                _state.SetGeneratedProcessedNormalPreview(
                    processedPreview,
                    activeSet.GetDisplayName() + " - Processed Normal Preview"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.ProcessedNormal;
                _state.SetValidationMessage(
                    "Processed normal preview generated. This preview is not saved until you click Generate Selected Map(s).",
                    MessageType.Info
                );

                processedPreview = null;
            }
            catch (System.Exception ex)
            {
                _state.SetValidationMessage(
                    "Processed normal preview failed: " + ex.Message,
                    MessageType.Error
                );

                Debug.LogError("[Texture Map Gen] Processed normal preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                if (processedPreview != null)
                {
                    Object.DestroyImmediate(processedPreview);
                }

                EditorUtility.SetDirty(_state);
                RequestRepaint();
            }
        }

        public void GenerateNormalPreview()
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            if (activeSet == null || activeSet.Albedo == null)
            {
                _state.SetValidationMessage(
                    "Assign an albedo texture before generating a normal preview.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            Texture2D normalPreview = null;

            try
            {
                EditorUtility.DisplayProgressBar(
                    "Texture Map Gen",
                    "Generating normal preview...",
                    0.5f
                );

                normalPreview = TextureMapGenProcessor.GenerateNormalFromAlbedo(
                    activeSet.Albedo,
                    _state.NormalSettings
                );

                _state.SetGeneratedNormalPreview(
                    normalPreview,
                    activeSet.GetDisplayName() + " - Generated Normal Preview"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.GeneratedNormal;
                _state.SetValidationMessage(
                    "Normal preview generated. This preview is not saved until you click Generate Selected Map(s).",
                    MessageType.Info
                );

                normalPreview = null;
            }
            catch (System.Exception ex)
            {
                _state.SetValidationMessage(
                    "Normal preview failed: " + ex.Message,
                    MessageType.Error
                );

                Debug.LogError("[Texture Map Gen] Normal preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                if (normalPreview != null)
                {
                    Object.DestroyImmediate(normalPreview);
                }

                EditorUtility.SetDirty(_state);
                RequestRepaint();
            }
        }

        public void GenerateSmoothnessPreview()
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            if (activeSet == null)
            {
                return;
            }

            bool useNormalDetail =
                _state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail;

            if (useNormalDetail && activeSet.Normal == null)
            {
                _state.SetValidationMessage(
                    "Assign a normal texture before generating normal-detail smoothness.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            if (!useNormalDetail && activeSet.Albedo == null)
            {
                _state.SetValidationMessage(
                    "Assign an albedo texture before generating this smoothness preview.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            Texture2D smoothnessPreview = null;

            try
            {
                EditorUtility.DisplayProgressBar(
                    "Texture Map Gen",
                    "Generating smoothness preview...",
                    0.5f
                );

                if (useNormalDetail)
                {
                    smoothnessPreview = TextureMapGenProcessor.GenerateSmoothnessFromNormal(
                        activeSet.Normal,
                        _state.NormalInputSettings,
                        _state.SmoothnessSettings,
                        _state.CavityAOSettings
                    );
                }
                else
                {
                    smoothnessPreview = TextureMapGenProcessor.GenerateSmoothnessFromAlbedo(
                        activeSet.Albedo,
                        _state.NormalSettings,
                        _state.SmoothnessSettings,
                        _state.CavityAOSettings,
                        _state.MetallicMaskSettings
                    );
                }

                _state.SetGeneratedSmoothnessPreview(
                    smoothnessPreview,
                    activeSet.GetDisplayName() + " - Smoothness Preview"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.Smoothness;
                _state.SetValidationMessage(
                    "Smoothness preview generated. This preview is not saved until you click Generate Selected Map(s).",
                    MessageType.Info
                );

                smoothnessPreview = null;
            }
            catch (System.Exception ex)
            {
                _state.SetValidationMessage(
                    "Smoothness preview failed: " + ex.Message,
                    MessageType.Error
                );

                Debug.LogError("[Texture Map Gen] Smoothness preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                if (smoothnessPreview != null)
                {
                    Object.DestroyImmediate(smoothnessPreview);
                }

                EditorUtility.SetDirty(_state);
                RequestRepaint();
            }
        }
        public void GenerateMetallicPreview()
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            if (activeSet == null || activeSet.Albedo == null)
            {
                _state.SetValidationMessage(
                    "Assign an albedo texture before generating a metallic mask preview.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            Texture2D metallicPreview = null;

            try
            {
                EditorUtility.DisplayProgressBar(
                    "Texture Map Gen",
                    "Generating metallic mask preview...",
                    0.5f
                );

                metallicPreview = TextureMapGenProcessor.GenerateMetallicMaskFromAlbedo(
                    activeSet.Albedo,
                    _state.MetallicMaskSettings
                );

                _state.SetGeneratedMetallicPreview(
                    metallicPreview,
                    activeSet.GetDisplayName() + " - Metallic Mask Preview"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.Metallic;
                _state.SetValidationMessage(
                    "Metallic mask preview generated. This preview is not saved until you click Generate Selected Map(s).",
                    MessageType.Info
                );

                metallicPreview = null;
            }
            catch (System.Exception ex)
            {
                _state.SetValidationMessage(
                    "Metallic mask preview failed: " + ex.Message,
                    MessageType.Error
                );

                Debug.LogError("[Texture Map Gen] Metallic mask preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                if (metallicPreview != null)
                {
                    Object.DestroyImmediate(metallicPreview);
                }

                EditorUtility.SetDirty(_state);
                RequestRepaint();
            }
        }
        public void GenerateCavityAOPreview()
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            if (activeSet == null)
            {
                return;
            }

            bool useNormal =
                _state.CavityAOSettings.PreferNormalInputWhenAvailable &&
                activeSet.Normal != null;

            if (!useNormal && activeSet.Albedo == null)
            {
                _state.SetValidationMessage(
                    "Assign an albedo texture, or assign a normal texture and enable Prefer Normal Input, before generating cavity/AO.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            Texture2D cavityPreview = null;

            try
            {
                EditorUtility.DisplayProgressBar(
                    "Texture Map Gen",
                    "Generating cavity/AO preview...",
                    0.5f
                );

                if (useNormal)
                {
                    cavityPreview = TextureMapGenProcessor.GenerateCavityAOFromNormal(
                        activeSet.Normal,
                        _state.NormalInputSettings,
                        _state.CavityAOSettings
                    );
                }
                else
                {
                    cavityPreview = TextureMapGenProcessor.GenerateCavityAOFromAlbedo(
                        activeSet.Albedo,
                        _state.NormalSettings,
                        _state.CavityAOSettings
                    );
                }

                _state.SetGeneratedCavityAOPreview(
                    cavityPreview,
                    activeSet.GetDisplayName() + " - Cavity / AO Preview"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.CavityAO;
                _state.SetValidationMessage(
                    "Cavity/AO preview generated. This preview is not saved until you click Generate Selected Map(s).",
                    MessageType.Info
                );

                cavityPreview = null;
            }
            catch (System.Exception ex)
            {
                _state.SetValidationMessage(
                    "Cavity/AO preview failed: " + ex.Message,
                    MessageType.Error
                );

                Debug.LogError("[Texture Map Gen] Cavity/AO preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                EditorUtility.ClearProgressBar();

                if (cavityPreview != null)
                {
                    Object.DestroyImmediate(cavityPreview);
                }

                EditorUtility.SetDirty(_state);
                RequestRepaint();
            }
        }

        public void RunGenerationPipeline()
        {
            RunGenerationPipeline(false);
        }

        public void RunGenerationPipeline(bool processEnabledSets)
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            if (processEnabledSets && !_state.UseMultipleTextureSets)
            {
                _state.SetValidationMessage(
                    "Enable Apply Same Settings to Multiple Sets before generating the enabled queue.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            if (!HasAnyOutputEnabled())
            {
                _state.SetValidationMessage(
                    "Enable at least one output before running generation.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            if (HasBlockingPackedOutputRequest())
            {
                _state.SetValidationMessage(
                    GetPackedOutputValidationMessage(),
                    MessageType.Error
                );

                RequestRepaint();
                return;
            }

            bool evaluationPassed = EvaluateSetupForTargets(processEnabledSets);

            if (!evaluationPassed)
            {
                RequestRepaint();
                return;
            }

            List<TextureMapGenInputSet> setsToProcess = GetInputSetsForProcessingMode(
                processEnabledSets,
                true
            );

            if (setsToProcess.Count == 0)
            {
                _state.SetValidationMessage(
                    processEnabledSets
                        ? "No enabled texture sets are ready for generation."
                        : "The active texture set is not ready for generation.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            _state.History.Clear();

            string outputDirectory = TextureMapGenAssetWriter.ResolveOutputDirectory(
                _state.OutputSettings,
                _state.History
            );

            if (string.IsNullOrEmpty(outputDirectory))
            {
                _state.SetValidationMessage(
                    "Could not create or resolve the output directory.",
                    MessageType.Error
                );

                RequestRepaint();
                return;
            }

            _state.LastGeneratedOutputDirectory = outputDirectory;

            int savedMapCount = 0;
            int failedMapCount = 0;
            int completedSetCount = 0;
            bool cancelled = false;

            try
            {
                for (int i = 0; i < setsToProcess.Count; i++)
                {
                    TextureMapGenInputSet set = setsToProcess[i];

                    if (set == null)
                    {
                        continue;
                    }

                    float progress = setsToProcess.Count <= 1
                        ? 0.5f
                        : (float)i / setsToProcess.Count;

                    bool cancel = EditorUtility.DisplayCancelableProgressBar(
                        "Texture Map Gen",
                        "Generating outputs " + (i + 1) + " / " + setsToProcess.Count + ": " + set.GetDisplayName(),
                        progress
                    );

                    if (cancel)
                    {
                        cancelled = true;
                        break;
                    }

                    set.Status = TextureMapGenStatus.Processing;
                    set.ErrorMessage = "";
                    RequestRepaint();

                    bool setHadFailure = false;
                    int setSavedCount = 0;
                    List<string> setErrors = new List<string>();
                    string error;

                    if (_state.OutputSettings.SaveSeparateMaps)
                    {
                        if (_state.OutputSettings.SaveHeightEstimate)
                        {
                            if (GenerateAndSaveHeightEstimate(set, outputDirectory, out error))
                            {
                                savedMapCount++;
                                setSavedCount++;
                            }
                            else
                            {
                                failedMapCount++;
                                setHadFailure = true;
                                setErrors.Add(error);
                            }
                        }

                        if (_state.NormalSettings.GenerateNormal)
                        {
                            if (GenerateAndSaveNormal(set, outputDirectory, out error))
                            {
                                savedMapCount++;
                                setSavedCount++;
                            }
                            else
                            {
                                failedMapCount++;
                                setHadFailure = true;
                                setErrors.Add(error);
                            }
                        }

                        if (_state.NormalInputSettings.ProcessNormalInput)
                        {
                            if (GenerateAndSaveProcessedNormal(set, outputDirectory, out error))
                            {
                                savedMapCount++;
                                setSavedCount++;
                            }
                            else
                            {
                                failedMapCount++;
                                setHadFailure = true;
                                setErrors.Add(error);
                            }
                        }

                        if (_state.SmoothnessSettings.GenerateSmoothness)
                        {
                            if (GenerateAndSaveSmoothness(set, outputDirectory, out error))
                            {
                                savedMapCount++;
                                setSavedCount++;
                            }
                            else
                            {
                                failedMapCount++;
                                setHadFailure = true;
                                setErrors.Add(error);
                            }
                        }

                        if (_state.CavityAOSettings.GenerateCavityAO)
                        {
                            if (GenerateAndSaveCavityAO(set, outputDirectory, out error))
                            {
                                savedMapCount++;
                                setSavedCount++;
                            }
                            else
                            {
                                failedMapCount++;
                                setHadFailure = true;
                                setErrors.Add(error);
                            }
                        }

                        if (_state.MetallicMaskSettings.GenerateMetallic)
                        {
                            if (GenerateAndSaveMetallic(set, outputDirectory, out error))
                            {
                                savedMapCount++;
                                setSavedCount++;
                            }
                            else
                            {
                                failedMapCount++;
                                setHadFailure = true;
                                setErrors.Add(error);
                            }
                        }
                    }

                    bool needsURPPacked =
                        OutputTargetAllowsURP() &&
                        (
                            _state.OutputSettings.SaveUnityMetallicSmoothnessMap ||
                            _state.OutputSettings.GenerateURPLitMaterial
                        );

                    bool needsHDRPMask =
                        OutputTargetAllowsHDRP() &&
                        (
                            _state.OutputSettings.SaveHDRPMaskMap ||
                            _state.OutputSettings.GenerateHDRPLitMaterial
                        );

                    if (needsURPPacked)
                    {
                        if (GenerateAndSaveURPLitPacked(set, outputDirectory, out error))
                        {
                            savedMapCount++;
                            setSavedCount++;
                        }
                        else
                        {
                            failedMapCount++;
                            setHadFailure = true;
                            setErrors.Add(error);
                        }
                    }

                    if (needsHDRPMask)
                    {
                        if (GenerateAndSaveHDRPMaskMap(set, outputDirectory, out error))
                        {
                            savedMapCount++;
                            setSavedCount++;
                        }
                        else
                        {
                            failedMapCount++;
                            setHadFailure = true;
                            setErrors.Add(error);
                        }
                    }

                    if (OutputTargetAllowsURP() && _state.OutputSettings.GenerateURPLitMaterial)
                    {
                        if (GenerateAndSaveURPLitMaterial(set, outputDirectory, out error))
                        {
                            savedMapCount++;
                            setSavedCount++;
                        }
                        else
                        {
                            failedMapCount++;
                            setHadFailure = true;
                            setErrors.Add(error);
                        }
                    }

                    if (OutputTargetAllowsHDRP() && _state.OutputSettings.GenerateHDRPLitMaterial)
                    {
                        if (GenerateAndSaveHDRPLitMaterial(set, outputDirectory, out error))
                        {
                            savedMapCount++;
                            setSavedCount++;
                        }
                        else
                        {
                            failedMapCount++;
                            setHadFailure = true;
                            setErrors.Add(error);
                        }
                    }

                    if (setHadFailure)
                    {
                        set.Status = TextureMapGenStatus.Error;
                        set.ErrorMessage = string.Join("\n", setErrors.Where(e => !string.IsNullOrEmpty(e)));
                    }
                    else if (setSavedCount > 0)
                    {
                        set.Status = TextureMapGenStatus.Generated;
                        set.ErrorMessage = "";
                        completedSetCount++;
                    }
                    else
                    {
                        set.Status = TextureMapGenStatus.Error;
                        set.ErrorMessage = "No maps or materials were generated for this texture set.";
                        failedMapCount++;
                    }

                    EditorUtility.SetDirty(_state);
                    RequestRepaint();
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }

            if (savedMapCount > 0)
            {
                Object folderObject = AssetDatabase.LoadAssetAtPath<Object>(outputDirectory);

                if (folderObject != null)
                {
                    EditorGUIUtility.PingObject(folderObject);
                }
            }

            string generationTargetLabel = processEnabledSets
                ? "enabled texture set(s)"
                : "active texture set";

            if (cancelled)
            {
                _state.SetValidationMessage(
                    "Generation cancelled. Saved " + savedMapCount + " output(s) before cancellation in: " + outputDirectory,
                    savedMapCount > 0 ? MessageType.Warning : MessageType.Info
                );
            }
            else if (savedMapCount > 0 && failedMapCount == 0)
            {
                _state.SetValidationMessage(
                    "Generated " + savedMapCount + " output(s) across " + completedSetCount + " " +
                    generationTargetLabel + " in: " + outputDirectory,
                    MessageType.Info
                );
            }
            else if (savedMapCount > 0 && failedMapCount > 0)
            {
                _state.SetValidationMessage(
                    "Generated " + savedMapCount + " output(s), but " + failedMapCount +
                    " operation(s) failed. See the marked texture sets and Console.",
                    MessageType.Warning
                );
            }
            else if (failedMapCount > 0)
            {
                _state.SetValidationMessage(
                    "Generation failed for " + failedMapCount + " operation(s). See the marked texture sets and Console.",
                    MessageType.Error
                );
            }

            EditorUtility.SetDirty(_state);
            RequestRepaint();
        }
        private List<TextureMapGenInputSet> GetInputSetsForProcessingMode(
    bool processEnabledSets,
    bool onlyReady)
        {
            List<TextureMapGenInputSet> sets = new List<TextureMapGenInputSet>();

            if (_state == null)
            {
                return sets;
            }

            _state.Initialize();

            if (processEnabledSets)
            {
                if (_state.InputSets != null)
                {
                    for (int i = 0; i < _state.InputSets.Count; i++)
                    {
                        TextureMapGenInputSet set = _state.InputSets[i];

                        if (set == null || !set.Enabled)
                        {
                            continue;
                        }

                        sets.Add(set);
                    }
                }
            }
            else
            {
                TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

                if (activeSet != null)
                {
                    sets.Add(activeSet);
                }
            }

            if (onlyReady)
            {
                sets = sets
                    .Where(s => s != null && s.Status == TextureMapGenStatus.Ready)
                    .ToList();
            }

            return sets;
        }
        private bool GenerateAndSaveProcessedNormal(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;

            try
            {
                if (set.Normal == null)
                {
                    error = "Processed normal generation requires a normal texture.";
                    return false;
                }

                generated = TextureMapGenProcessor.ProcessNormalInput(
                    set.Normal,
                    _state.NormalInputSettings
                );

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildProcessedNormalFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    true,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "Processed normal generation completed, but saving failed.";
                    return false;
                }

                set.LastProcessedNormalPath = savedPath;

                _state.SetGeneratedProcessedNormalPreview(
                    generated,
                    set.GetDisplayName() + " - Processed Normal"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.ProcessedNormal;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "Processed normal generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }
            }
        }
        public void DeleteLastGeneration()
        {
            if (_state == null || _state.History == null || !_state.History.HasHistory)
            {
                return;
            }

            _state.History.DeleteLastGeneration();
            _state.ClearPreviewTextures();
            RequestRepaint();
        }

        public List<Texture2D> GetInputTextures()
        {
            if (_state == null)
            {
                return new List<Texture2D>();
            }

            return _state.GetAllSourceTextures();
        }
        private bool GenerateAndSaveNormal(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;

            try
            {
                if (set == null || set.Albedo == null)
                {
                    error = "Normal generation requires an albedo / color texture.";
                    return false;
                }

                generated = TextureMapGenProcessor.GenerateNormalFromAlbedo(
                    set.Albedo,
                    _state.NormalSettings
                );

                string baseName = _state.GetResolvedBaseName(set);

                string filename = TextureMapGenAssetWriter.BuildNormalFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    true,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "Normal texture generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedNormalPath = savedPath;

                _state.SetGeneratedNormalPreview(
                    generated,
                    set.GetDisplayName() + " - Generated Normal"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.GeneratedNormal;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "Normal generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }
            }
        }
        private bool GenerateAndSaveHeightEstimate(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;

            try
            {
                if (set == null || set.Albedo == null)
                {
                    error = "Height estimate generation requires an albedo / color texture.";
                    return false;
                }

                generated = TextureMapGenProcessor.GenerateHeightEstimateFromAlbedo(
                    set.Albedo,
                    _state.NormalSettings,
                    set.GetDisplayName() + "_HeightEstimate"
                );

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildHeightEstimateFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    false,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "Height estimate generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedHeightPath = savedPath;

                _state.SetGeneratedHeightPreview(
                    generated,
                    set.GetDisplayName() + " - Generated Height Estimate"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.Height;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "Height estimate generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }
            }
        }

        private bool GenerateAndSaveSmoothness(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;

            try
            {
                bool useNormalDetail =
                    _state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail;

                if (useNormalDetail)
                {
                    if (set.Normal == null)
                    {
                        error = "Normal-detail smoothness requires a normal texture.";
                        return false;
                    }

                    generated = TextureMapGenProcessor.GenerateSmoothnessFromNormal(
                        set.Normal,
                        _state.NormalInputSettings,
                        _state.SmoothnessSettings,
                        _state.CavityAOSettings
                    );
                }
                else
                {
                    if (set.Albedo == null)
                    {
                        error = "This smoothness source requires an albedo texture.";
                        return false;
                    }

                    generated = TextureMapGenProcessor.GenerateSmoothnessFromAlbedo(
                        set.Albedo,
                        _state.NormalSettings,
                        _state.SmoothnessSettings,
                        _state.CavityAOSettings,
                        _state.MetallicMaskSettings
                    );
                }

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildSmoothnessFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    false,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "Smoothness generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedSmoothnessPath = savedPath;

                _state.SetGeneratedSmoothnessPreview(
                    generated,
                    set.GetDisplayName() + " - Generated Smoothness"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.Smoothness;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "Smoothness generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }
            }
        }
        private bool GenerateAndSaveMetallic(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;

            try
            {
                generated = TextureMapGenProcessor.GenerateMetallicMaskFromAlbedo(
                    set.Albedo,
                    _state.MetallicMaskSettings
                );

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildMetallicFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    false,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "Metallic mask generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedMetallicPath = savedPath;

                _state.SetGeneratedMetallicPreview(
                    generated,
                    set.GetDisplayName() + " - Generated Metallic Mask"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.Metallic;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "Metallic mask generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }
            }
        }
        public bool CanGenerateUnifiedPreview()
        {
            if (_state == null)
            {
                return false;
            }

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            return activeSet != null && activeSet.HasAnyInput();
        }

        public void QueuePreviewUpdateIfAutoEnabled()
        {
            if (_state == null)
            {
                return;
            }

            _state.MarkPreviewStale("Preview-relevant settings changed.");
            RequestRepaint();
        }



        public void GenerateUnifiedPreview()
        {
            GenerateUnifiedPreview(true);
        }

        public void GenerateUnifiedPreview(bool showProgress)
        {
            if (_state == null)
            {
                return;
            }

            _state.Initialize();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            if (activeSet == null || !activeSet.HasAnyInput())
            {
                _state.MarkPreviewError("Assign an albedo texture, a normal texture, or both before updating the preview.");

                _state.SetValidationMessage(
                    "Assign an albedo texture, a normal texture, or both before updating the preview.",
                    MessageType.Warning
                );

                RequestRepaint();
                return;
            }

            string previewSignature = _state.BuildPreviewSignature();

            int generatedCount = 0;
            List<string> errors = new List<string>();
            List<Texture2D> temporaryPreviewSources = new List<Texture2D>();
            TextureMapGenInputSet previewSet = null;

            try
            {
                previewSet = CreatePreviewProcessingSet(
                    activeSet,
                    temporaryPreviewSources
                );

                _state.ClearPreviewTextures(false);
                _state.MarkPreviewGenerating(
                    "Generating preview maps at up to " +
                    _state.GetClampedPreviewMaxResolution() +
                    " px. Saved outputs still use source resolution."
                );

                EditorUtility.SetDirty(_state);
                RequestRepaint();

                if (showProgress)
                {
                    EditorUtility.DisplayProgressBar(
                        "Texture Map Gen",
                        "Generating preview maps...",
                        0.05f
                    );
                }

                if (previewSet.Albedo != null)
                {
                    TryGenerateHeightPreview(previewSet, ref generatedCount, errors);
                }

                if (previewSet.Albedo != null && _state.NormalSettings.GenerateNormal)
                {
                    TryGenerateNormalPreview(previewSet, ref generatedCount, errors);
                }

                if (previewSet.Normal != null && _state.NormalInputSettings.ProcessNormalInput)
                {
                    TryGenerateProcessedNormalPreview(previewSet, ref generatedCount, errors);
                }

                if (_state.SmoothnessSettings.GenerateSmoothness)
                {
                    TryGenerateSmoothnessPreview(previewSet, ref generatedCount, errors);
                }

                if (_state.CavityAOSettings.GenerateCavityAO)
                {
                    TryGenerateCavityAOPreview(previewSet, ref generatedCount, errors);
                }

                if (previewSet.Albedo != null && _state.MetallicMaskSettings.GenerateMetallic)
                {
                    TryGenerateMetallicPreview(previewSet, ref generatedCount, errors);
                }

                bool shouldPreviewURP =
                    OutputTargetAllowsURP() &&
                    (
                        _state.OutputSettings.SaveUnityMetallicSmoothnessMap ||
                        _state.OutputSettings.GenerateURPLitMaterial
                    ) &&
                    HasAnyMeaningfulPackedDataSource();

                bool shouldPreviewHDRP =
                    OutputTargetAllowsHDRP() &&
                    (
                        _state.OutputSettings.SaveHDRPMaskMap ||
                        _state.OutputSettings.GenerateHDRPLitMaterial
                    ) &&
                    HasAnyMeaningfulPackedDataSource();

                if (shouldPreviewURP)
                {
                    TryGenerateURPLitPackedPreview(previewSet, ref generatedCount, errors);
                }

                if (shouldPreviewHDRP)
                {
                    TryGenerateHDRPMaskMapPreview(previewSet, ref generatedCount, errors);
                }
            }
            catch (System.Exception ex)
            {
                errors.Add("Preview source preparation failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Preview source preparation failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (showProgress)
                {
                    EditorUtility.ClearProgressBar();
                }

                DestroyTemporaryPreviewSources(temporaryPreviewSources);
            }

            SelectFirstAvailablePreviewMode();

            if (errors.Count > 0 && generatedCount > 0)
            {
                string message =
                    "Preview updated with " + errors.Count + " issue(s). Generated " +
                    generatedCount + " temporary preview map(s).";

                _state.MarkPreviewCurrent(message, previewSignature);

                _state.SetValidationMessage(
                    message + "\n" + string.Join("\n", errors),
                    MessageType.Warning
                );
            }
            else if (errors.Count > 0)
            {
                string message =
                    "Preview generation failed with " + errors.Count + " issue(s):\n" +
                    string.Join("\n", errors);

                _state.MarkPreviewError(message);

                _state.SetValidationMessage(
                    message,
                    MessageType.Error
                );
            }
            else if (generatedCount > 0)
            {
                string message =
                    "Preview is current. Generated " + generatedCount +
                    " temporary preview map(s) at up to " +
                    _state.GetClampedPreviewMaxResolution() + " px.";

                _state.MarkPreviewCurrent(message, previewSignature);

                _state.SetValidationMessage(
                    "Preview updated. Generated " + generatedCount + " temporary preview map(s).",
                    MessageType.Info
                );
            }
            else
            {
                string message =
                    "No preview maps were generated. Enable at least one generated map or assign a supported source texture.";

                _state.MarkPreviewError(message);

                _state.SetValidationMessage(
                    message,
                    MessageType.Warning
                );
            }

            SendResultsToPreviewWindow();

            EditorUtility.SetDirty(_state);
            RequestRepaint();
        }

        private TextureMapGenInputSet CreatePreviewProcessingSet(
    TextureMapGenInputSet sourceSet,
    List<Texture2D> temporaryTextures)
        {
            if (sourceSet == null)
            {
                throw new System.ArgumentNullException(nameof(sourceSet));
            }

            if (temporaryTextures == null)
            {
                temporaryTextures = new List<Texture2D>();
            }

            int maxResolution = _state != null
                ? _state.GetClampedPreviewMaxResolution()
                : 1024;

            Texture2D previewAlbedo = null;
            Texture2D previewNormal = null;

            if (sourceSet.Albedo != null)
            {
                previewAlbedo = TextureMapGenProcessor.CreatePreviewSizedCopy(
                    sourceSet.Albedo,
                    maxResolution,
                    false,
                    sourceSet.Albedo.name + "_PreviewSource"
                );

                temporaryTextures.Add(previewAlbedo);
            }

            if (sourceSet.Normal != null)
            {
                previewNormal = TextureMapGenProcessor.CreatePreviewSizedCopy(
                    sourceSet.Normal,
                    maxResolution,
                    true,
                    sourceSet.Normal.name + "_PreviewSource"
                );

                temporaryTextures.Add(previewNormal);
            }

            return new TextureMapGenInputSet
            {
                Enabled = true,
                Albedo = previewAlbedo,
                Normal = previewNormal,
                BaseNameOverride = sourceSet.GetDisplayName()
            };
        }

        private void DestroyTemporaryPreviewSources(List<Texture2D> temporaryTextures)
        {
            if (temporaryTextures == null)
            {
                return;
            }

            for (int i = 0; i < temporaryTextures.Count; i++)
            {
                if (temporaryTextures[i] != null)
                {
                    Object.DestroyImmediate(temporaryTextures[i]);
                }
            }

            temporaryTextures.Clear();
        }
        private void TryGenerateURPLitPackedPreview(
    TextureMapGenInputSet activeSet,
    ref int generatedCount,
    List<string> errors)
        {
            Texture2D preview = null;
            PackedSourceTextures sources = null;

            try
            {
                sources = BuildPackedSourceTextures(activeSet);

                preview = TextureMapGenProcessor.GenerateURPLitPackedMap(
                    sources.Metallic,
                    sources.CavityAO,
                    sources.Smoothness,
                    sources.Width,
                    sources.Height,
                    _state.OutputSettings,
                    activeSet.GetDisplayName() + "_URPLitPackedPreview"
                );

                _state.SetGeneratedURPLitPackedPreview(
                    preview,
                    activeSet.GetDisplayName() + " - URP Lit Packed"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("URP packed preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] URP packed preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }

                if (sources != null)
                {
                    sources.Cleanup();
                }
            }
        }

        private void TryGenerateHDRPMaskMapPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;
            PackedSourceTextures sources = null;

            try
            {
                sources = BuildPackedSourceTextures(activeSet);

                preview = TextureMapGenProcessor.GenerateHDRPMaskMap(
                    sources.Metallic,
                    sources.CavityAO,
                    sources.Smoothness,
                    sources.Width,
                    sources.Height,
                    _state.OutputSettings,
                    activeSet.GetDisplayName() + "_HDRPMaskMapPreview"
                );

                _state.SetGeneratedHDRPMaskMapPreview(
                    preview,
                    activeSet.GetDisplayName() + " - HDRP Mask Map"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("HDRP mask-map preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] HDRP mask-map preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }

                if (sources != null)
                {
                    sources.Cleanup();
                }
            }
        }

        private bool GenerateAndSaveURPLitPacked(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;
            PackedSourceTextures sources = null;

            try
            {
                sources = BuildPackedSourceTextures(set);

                generated = TextureMapGenProcessor.GenerateURPLitPackedMap(
                    sources.Metallic,
                    sources.CavityAO,
                    sources.Smoothness,
                    sources.Width,
                    sources.Height,
                    _state.OutputSettings,
                    set.GetDisplayName() + "_URPLitPacked"
                );

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildURPLitPackedFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    false,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "URP Lit packed map generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedURPLitPackedPath = savedPath;

                _state.SetGeneratedURPLitPackedPreview(
                    generated,
                    set.GetDisplayName() + " - URP Lit Packed"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.URPLitPacked;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "URP Lit packed map generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }

                if (sources != null)
                {
                    sources.Cleanup();
                }
            }
        }

        private bool GenerateAndSaveHDRPMaskMap(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;
            PackedSourceTextures sources = null;

            try
            {
                sources = BuildPackedSourceTextures(set);

                generated = TextureMapGenProcessor.GenerateHDRPMaskMap(
                    sources.Metallic,
                    sources.CavityAO,
                    sources.Smoothness,
                    sources.Width,
                    sources.Height,
                    _state.OutputSettings,
                    set.GetDisplayName() + "_HDRPMaskMap"
                );

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildHDRPMaskMapFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    false,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "HDRP mask-map generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedHDRPMaskMapPath = savedPath;

                _state.SetGeneratedHDRPMaskMapPreview(
                    generated,
                    set.GetDisplayName() + " - HDRP Mask Map"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.HDRPMaskMap;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "HDRP mask-map generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }

                if (sources != null)
                {
                    sources.Cleanup();
                }
            }
        }

        private bool GenerateAndSaveURPLitMaterial(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;

            try
            {
                if (string.IsNullOrEmpty(set.LastGeneratedURPLitPackedPath))
                {
                    error = "URP Lit material requires a saved URP Lit packed map.";
                    return false;
                }

                Texture2D packed = AssetDatabase.LoadAssetAtPath<Texture2D>(set.LastGeneratedURPLitPackedPath);
                Texture2D normal = LoadBestNormalTextureForMaterial(set);

                string baseName = _state.GetResolvedBaseName(set);
                string materialName = TextureMapGenAssetWriter.BuildURPLitMaterialFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string materialPath = TextureMapGenMaterialBuilder.CreateURPLitMaterial(
                    outputDirectory,
                    materialName,
                    set.Albedo,
                    normal,
                    packed,
                    _state.History,
                    out error
                );

                if (string.IsNullOrEmpty(materialPath))
                {
                    if (string.IsNullOrEmpty(error))
                    {
                        error = "URP Lit material creation failed.";
                    }

                    return false;
                }

                set.LastGeneratedURPMaterialPath = materialPath;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "URP Lit material creation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
        }

        private bool GenerateAndSaveHDRPLitMaterial(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;

            try
            {
                if (string.IsNullOrEmpty(set.LastGeneratedHDRPMaskMapPath))
                {
                    error = "HDRP Lit material requires a saved HDRP mask map.";
                    return false;
                }

                Texture2D maskMap = AssetDatabase.LoadAssetAtPath<Texture2D>(set.LastGeneratedHDRPMaskMapPath);
                Texture2D normal = LoadBestNormalTextureForMaterial(set);

                string baseName = _state.GetResolvedBaseName(set);
                string materialName = TextureMapGenAssetWriter.BuildHDRPLitMaterialFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string materialPath = TextureMapGenMaterialBuilder.CreateHDRPLitMaterial(
                    outputDirectory,
                    materialName,
                    set.Albedo,
                    normal,
                    maskMap,
                    _state.History,
                    out error
                );

                if (string.IsNullOrEmpty(materialPath))
                {
                    if (string.IsNullOrEmpty(error))
                    {
                        error = "HDRP Lit material creation failed.";
                    }

                    return false;
                }

                set.LastGeneratedHDRPMaterialPath = materialPath;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "HDRP Lit material creation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
        }
        private PackedSourceTextures BuildPackedSourceTextures(TextureMapGenInputSet set)
        {
            if (set == null || !set.HasAnyInput())
            {
                throw new System.InvalidOperationException("Packed output generation requires at least one source texture.");
            }

            PackedSourceTextures sources = new PackedSourceTextures();

            Vector2Int resolution = GetPackedTargetResolution(set);
            sources.Width = resolution.x;
            sources.Height = resolution.y;

            try
            {
                if (_state.MetallicMaskSettings.GenerateMetallic)
                {
                    if (set.Albedo == null)
                    {
                        throw new System.InvalidOperationException("Metallic mask generation requires an albedo texture.");
                    }

                    sources.Metallic = TextureMapGenProcessor.GenerateMetallicMaskFromAlbedo(
                        set.Albedo,
                        _state.MetallicMaskSettings
                    );
                }

                if (_state.SmoothnessSettings.GenerateSmoothness)
                {
                    bool useNormalDetail =
                        _state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail;

                    if (useNormalDetail)
                    {
                        if (set.Normal == null)
                        {
                            throw new System.InvalidOperationException("Normal-detail smoothness requires a normal texture.");
                        }

                        sources.Smoothness = TextureMapGenProcessor.GenerateSmoothnessFromNormal(
                            set.Normal,
                            _state.NormalInputSettings,
                            _state.SmoothnessSettings,
                            _state.CavityAOSettings
                        );
                    }
                    else
                    {
                        if (set.Albedo == null)
                        {
                            throw new System.InvalidOperationException("The selected smoothness source requires an albedo texture.");
                        }

                        sources.Smoothness = TextureMapGenProcessor.GenerateSmoothnessFromAlbedo(
                            set.Albedo,
                            _state.NormalSettings,
                            _state.SmoothnessSettings,
                            _state.CavityAOSettings,
                            _state.MetallicMaskSettings
                        );
                    }
                }

                if (_state.CavityAOSettings.GenerateCavityAO)
                {
                    bool useNormal =
                        _state.CavityAOSettings.PreferNormalInputWhenAvailable &&
                        set.Normal != null;

                    if (useNormal)
                    {
                        sources.CavityAO = TextureMapGenProcessor.GenerateCavityAOFromNormal(
                            set.Normal,
                            _state.NormalInputSettings,
                            _state.CavityAOSettings
                        );
                    }
                    else
                    {
                        if (set.Albedo == null)
                        {
                            throw new System.InvalidOperationException("Cavity/AO generation requires an albedo texture, or a normal texture with Prefer Normal Input enabled.");
                        }

                        sources.CavityAO = TextureMapGenProcessor.GenerateCavityAOFromAlbedo(
                            set.Albedo,
                            _state.NormalSettings,
                            _state.CavityAOSettings
                        );
                    }
                }

                return sources;
            }
            catch
            {
                sources.Cleanup();
                throw;
            }
        }

        private Vector2Int GetPackedTargetResolution(TextureMapGenInputSet set)
        {
            if (set != null && set.Albedo != null)
            {
                return new Vector2Int(set.Albedo.width, set.Albedo.height);
            }

            if (set != null && set.Normal != null)
            {
                return new Vector2Int(set.Normal.width, set.Normal.height);
            }

            return new Vector2Int(1024, 1024);
        }

        private Texture2D LoadBestNormalTextureForMaterial(TextureMapGenInputSet set)
        {
            if (set == null)
            {
                return null;
            }

            if (!string.IsNullOrEmpty(set.LastProcessedNormalPath))
            {
                Texture2D processedNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(set.LastProcessedNormalPath);

                if (processedNormal != null)
                {
                    return processedNormal;
                }
            }

            if (!string.IsNullOrEmpty(set.LastGeneratedNormalPath))
            {
                Texture2D generatedNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(set.LastGeneratedNormalPath);

                if (generatedNormal != null)
                {
                    return generatedNormal;
                }
            }

            return set.Normal;
        }

        private void TryGenerateHeightPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;

            try
            {
                preview = TextureMapGenProcessor.GenerateHeightPreviewFromAlbedo(
                    activeSet.Albedo,
                    _state.NormalSettings
                );

                _state.SetGeneratedHeightPreview(
                    preview,
                    activeSet.GetDisplayName() + " - Height Estimate"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("Height preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Height preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }
            }
        }

        private void TryGenerateNormalPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;

            try
            {
                preview = TextureMapGenProcessor.GenerateNormalFromAlbedo(
                    activeSet.Albedo,
                    _state.NormalSettings
                );

                _state.SetGeneratedNormalPreview(
                    preview,
                    activeSet.GetDisplayName() + " - Generated Normal"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("Normal preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Normal preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }
            }
        }

        private void TryGenerateProcessedNormalPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;

            try
            {
                preview = TextureMapGenProcessor.ProcessNormalInput(
                    activeSet.Normal,
                    _state.NormalInputSettings
                );

                _state.SetGeneratedProcessedNormalPreview(
                    preview,
                    activeSet.GetDisplayName() + " - Processed Normal"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("Processed normal preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Processed normal preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }
            }
        }

        private void TryGenerateSmoothnessPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;

            try
            {
                bool useNormalDetail =
                    _state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail;

                if (useNormalDetail)
                {
                    if (activeSet.Normal == null)
                    {
                        errors.Add("Smoothness preview requires a normal texture because Source is Normal Detail.");
                        return;
                    }

                    preview = TextureMapGenProcessor.GenerateSmoothnessFromNormal(
                        activeSet.Normal,
                        _state.NormalInputSettings,
                        _state.SmoothnessSettings,
                        _state.CavityAOSettings
                    );
                }
                else
                {
                    if (activeSet.Albedo == null)
                    {
                        errors.Add("Smoothness preview requires an albedo texture for the selected source.");
                        return;
                    }

                    preview = TextureMapGenProcessor.GenerateSmoothnessFromAlbedo(
                        activeSet.Albedo,
                        _state.NormalSettings,
                        _state.SmoothnessSettings,
                        _state.CavityAOSettings,
                        _state.MetallicMaskSettings
                    );
                }

                _state.SetGeneratedSmoothnessPreview(
                    preview,
                    activeSet.GetDisplayName() + " - Smoothness"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("Smoothness preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Smoothness preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }
            }
        }

        private void TryGenerateCavityAOPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;

            try
            {
                bool useNormal =
                    _state.CavityAOSettings.PreferNormalInputWhenAvailable &&
                    activeSet.Normal != null;

                if (useNormal)
                {
                    preview = TextureMapGenProcessor.GenerateCavityAOFromNormal(
                        activeSet.Normal,
                        _state.NormalInputSettings,
                        _state.CavityAOSettings
                    );
                }
                else
                {
                    if (activeSet.Albedo == null)
                    {
                        errors.Add("Cavity/AO preview requires an albedo texture, or a normal texture with Prefer Normal Input enabled.");
                        return;
                    }

                    preview = TextureMapGenProcessor.GenerateCavityAOFromAlbedo(
                        activeSet.Albedo,
                        _state.NormalSettings,
                        _state.CavityAOSettings
                    );
                }

                _state.SetGeneratedCavityAOPreview(
                    preview,
                    activeSet.GetDisplayName() + " - Cavity / AO"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("Cavity/AO preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Cavity/AO preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }
            }
        }

        private void TryGenerateMetallicPreview(
            TextureMapGenInputSet activeSet,
            ref int generatedCount,
            List<string> errors)
        {
            Texture2D preview = null;

            try
            {
                preview = TextureMapGenProcessor.GenerateMetallicMaskFromAlbedo(
                    activeSet.Albedo,
                    _state.MetallicMaskSettings
                );

                _state.SetGeneratedMetallicPreview(
                    preview,
                    activeSet.GetDisplayName() + " - Metallic Mask"
                );

                preview = null;
                generatedCount++;
            }
            catch (System.Exception ex)
            {
                errors.Add("Metallic preview failed: " + ex.Message);
                Debug.LogError("[Texture Map Gen] Metallic preview failed: " + ex.Message + "\n" + ex.StackTrace);
            }
            finally
            {
                if (preview != null)
                {
                    Object.DestroyImmediate(preview);
                }
            }
        }

        private void SelectFirstAvailablePreviewMode()
        {
            if (_state == null)
            {
                return;
            }

            if (PreviewModeHasTexture(_state.PreviewMode))
            {
                return;
            }

            if (_state.PreviewGeneratedURPLitPacked != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.URPLitPacked;
            }
            else if (_state.PreviewGeneratedHDRPMaskMap != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.HDRPMaskMap;
            }
            else if (_state.PreviewGeneratedHeight != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.Height;
            }
            else if (_state.PreviewGeneratedNormal != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.GeneratedNormal;
            }
            else if (_state.PreviewGeneratedProcessedNormal != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.ProcessedNormal;
            }
            else if (_state.PreviewGeneratedSmoothness != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.Smoothness;
            }
            else if (_state.PreviewGeneratedCavityAO != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.CavityAO;
            }
            else if (_state.PreviewGeneratedMetallic != null)
            {
                _state.PreviewMode = TextureMapGenPreviewMode.Metallic;
            }
            else
            {
                TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

                if (activeSet != null && activeSet.Albedo != null)
                {
                    _state.PreviewMode = TextureMapGenPreviewMode.SourceAlbedo;
                }
                else if (activeSet != null && activeSet.Normal != null)
                {
                    _state.PreviewMode = TextureMapGenPreviewMode.SourceNormal;
                }
            }
        }

        private bool PreviewModeHasTexture(TextureMapGenPreviewMode mode)
        {
            if (_state == null)
            {
                return false;
            }

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            switch (mode)
            {
                case TextureMapGenPreviewMode.SourceAlbedo:
                    return activeSet != null && activeSet.Albedo != null;

                case TextureMapGenPreviewMode.SourceNormal:
                    return activeSet != null && activeSet.Normal != null;

                case TextureMapGenPreviewMode.Height:
                    return _state.PreviewGeneratedHeight != null;

                case TextureMapGenPreviewMode.GeneratedNormal:
                    return _state.PreviewGeneratedNormal != null;

                case TextureMapGenPreviewMode.ProcessedNormal:
                    return _state.PreviewGeneratedProcessedNormal != null;

                case TextureMapGenPreviewMode.Smoothness:
                    return _state.PreviewGeneratedSmoothness != null;

                case TextureMapGenPreviewMode.CavityAO:
                    return _state.PreviewGeneratedCavityAO != null;

                case TextureMapGenPreviewMode.Metallic:
                    return _state.PreviewGeneratedMetallic != null;

                case TextureMapGenPreviewMode.URPLitPacked:
                    return _state.PreviewGeneratedURPLitPacked != null;

                case TextureMapGenPreviewMode.HDRPMaskMap:
                    return _state.PreviewGeneratedHDRPMaskMap != null;

                default:
                    return false;
            }
        }
        private bool GenerateAndSaveCavityAO(TextureMapGenInputSet set, string outputDirectory, out string error)
        {
            error = null;
            Texture2D generated = null;

            try
            {
                bool useNormal =
                    _state.CavityAOSettings.PreferNormalInputWhenAvailable &&
                    set.Normal != null;

                if (useNormal)
                {
                    generated = TextureMapGenProcessor.GenerateCavityAOFromNormal(
                        set.Normal,
                        _state.NormalInputSettings,
                        _state.CavityAOSettings
                    );
                }
                else
                {
                    if (set.Albedo == null)
                    {
                        error = "Cavity/AO generation requires an albedo texture, or a normal texture with Prefer Normal Input enabled.";
                        return false;
                    }

                    generated = TextureMapGenProcessor.GenerateCavityAOFromAlbedo(
                        set.Albedo,
                        _state.NormalSettings,
                        _state.CavityAOSettings
                    );
                }

                string baseName = _state.GetResolvedBaseName(set);
                string filename = TextureMapGenAssetWriter.BuildCavityAOFilename(
                    baseName,
                    _state.OutputSettings.OutputSuffix
                );

                string savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    generated,
                    outputDirectory,
                    filename,
                    false,
                    false,
                    _state.History,
                    _state.OutputSettings.SkipExistingFiles
                );

                if (string.IsNullOrEmpty(savedPath))
                {
                    error = "Cavity/AO generation completed, but saving failed.";
                    return false;
                }

                set.LastGeneratedCavityAOPath = savedPath;

                _state.SetGeneratedCavityAOPreview(
                    generated,
                    set.GetDisplayName() + " - Generated Cavity / AO"
                );

                _state.PreviewMode = TextureMapGenPreviewMode.CavityAO;

                generated = null;
                return true;
            }
            catch (System.Exception ex)
            {
                error = "Cavity/AO generation failed: " + ex.Message;
                Debug.LogError("[Texture Map Gen] " + error + "\n" + ex.StackTrace);
                return false;
            }
            finally
            {
                if (generated != null)
                {
                    Object.DestroyImmediate(generated);
                }
            }
        }

        private bool HasAnyOutputEnabled()
        {
            if (_state == null || _state.OutputSettings == null)
            {
                return false;
            }

            bool hasSeparateMapOutput =
                _state.OutputSettings.SaveSeparateMaps &&
                (
                    _state.OutputSettings.SaveHeightEstimate ||
                    _state.NormalSettings.GenerateNormal ||
                    _state.NormalInputSettings.ProcessNormalInput ||
                    _state.SmoothnessSettings.GenerateSmoothness ||
                    _state.CavityAOSettings.GenerateCavityAO ||
                    _state.MetallicMaskSettings.GenerateMetallic
                );

            bool hasURPOutput =
                OutputTargetAllowsURP() &&
                (
                    _state.OutputSettings.SaveUnityMetallicSmoothnessMap ||
                    _state.OutputSettings.GenerateURPLitMaterial
                );

            bool hasHDRPOutput =
                OutputTargetAllowsHDRP() &&
                (
                    _state.OutputSettings.SaveHDRPMaskMap ||
                    _state.OutputSettings.GenerateHDRPLitMaterial
                );

            return hasSeparateMapOutput || hasURPOutput || hasHDRPOutput;
        }


        public void HandleTextureSlotDragAndDrop(
     Rect dropArea,
     TextureMapGenInputSet targetSet,
     TextureMapGenInputRole targetRole)
        {
            Event currentEvent = Event.current;

            if (!dropArea.Contains(currentEvent.mousePosition))
            {
                return;
            }

            if (currentEvent.type != EventType.DragUpdated &&
                currentEvent.type != EventType.DragPerform)
            {
                return;
            }

            if (_state == null || targetSet == null)
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
                currentEvent.Use();
                return;
            }

            Object[] draggedObjects = DragAndDrop.objectReferences;

            bool hasExactlyOneObject =
                draggedObjects != null &&
                draggedObjects.Length == 1;

            Texture2D draggedTexture = hasExactlyOneObject
                ? draggedObjects[0] as Texture2D
                : null;

            bool canAccept =
                draggedTexture != null &&
                (targetRole == TextureMapGenInputRole.Albedo || targetRole == TextureMapGenInputRole.Normal);

            DragAndDrop.visualMode = canAccept
                ? DragAndDropVisualMode.Copy
                : DragAndDropVisualMode.Rejected;

            if (currentEvent.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();

                if (!canAccept)
                {
                    EditorUtility.DisplayDialog(
                        "Texture Slot Assignment",
                        "Drop exactly one Texture2D asset into this slot.\n\nFolders, materials, and multiple dragged assets are intentionally not accepted because this tool does not guess texture roles.",
                        "OK"
                    );

                    currentEvent.Use();
                    return;
                }

                _state.AssignTextureToInputSet(targetSet, draggedTexture, targetRole);

                RequestRepaint();
                currentEvent.Use();
            }
            else
            {
                currentEvent.Use();
            }
        }

        public void InjectAlbedoTextures(IEnumerable<Texture2D> textures)
        {
            if (_state == null || textures == null)
            {
                return;
            }

            _state.Initialize();

            List<Texture2D> validTextures = textures
                .Where(t => t != null)
                .Distinct()
                .ToList();

            if (validTextures.Count == 0)
            {
                return;
            }

            if (_state.UseMultipleTextureSets)
            {
                for (int i = 0; i < validTextures.Count; i++)
                {
                    _state.AddExplicitInputSet(validTextures[i], null, "");
                }

                _state.SetValidationMessage(
                    "Added " + validTextures.Count + " known albedo texture(s). No filename-based role guessing was used.",
                    MessageType.Info
                );
            }
            else
            {
                TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

                _state.AssignTextureToInputSet(
                    activeSet,
                    validTextures[0],
                    TextureMapGenInputRole.Albedo
                );

                if (validTextures.Count > 1)
                {
                    _state.SetValidationMessage(
                        "Assigned the first texture as Albedo. Additional textures were not assigned because multiple-set mode is off.",
                        MessageType.Warning
                    );
                }
                else
                {
                    _state.SetValidationMessage(
                        "Assigned texture as Albedo. No filename-based role guessing was used.",
                        MessageType.Info
                    );
                }
            }

            EditorUtility.SetDirty(_state);
            RequestRepaint();
        }

        private class PackedSourceTextures
        {
            public Texture2D Metallic;
            public Texture2D CavityAO;
            public Texture2D Smoothness;
            public int Width;
            public int Height;

            public void Cleanup()
            {
                if (Metallic != null)
                {
                    Object.DestroyImmediate(Metallic);
                    Metallic = null;
                }

                if (CavityAO != null)
                {
                    Object.DestroyImmediate(CavityAO);
                    CavityAO = null;
                }

                if (Smoothness != null)
                {
                    Object.DestroyImmediate(Smoothness);
                    Smoothness = null;
                }
            }
        }
        private bool OutputTargetAllowsURP()
        {
            if (_state == null || _state.OutputSettings == null)
            {
                return true;
            }

            return _state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.URP ||
                   _state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.Both;
        }

        private bool OutputTargetAllowsHDRP()
        {
            if (_state == null || _state.OutputSettings == null)
            {
                return false;
            }

            return _state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.HDRP ||
                   _state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.Both;
        }

        private bool HasRequestedPackedOutput()
        {
            if (_state == null || _state.OutputSettings == null)
            {
                return false;
            }

            bool requestsURP =
                OutputTargetAllowsURP() &&
                (
                    _state.OutputSettings.SaveUnityMetallicSmoothnessMap ||
                    _state.OutputSettings.GenerateURPLitMaterial
                );

            bool requestsHDRP =
                OutputTargetAllowsHDRP() &&
                (
                    _state.OutputSettings.SaveHDRPMaskMap ||
                    _state.OutputSettings.GenerateHDRPLitMaterial
                );

            return requestsURP || requestsHDRP;
        }

        public bool HasBlockingPackedOutputRequest()
        {
            return HasRequestedPackedOutput() && !HasAnyMeaningfulPackedDataSource();
        }

        public bool WillCreateDefaultOnlyPackedOutput()
        {
            return HasBlockingPackedOutputRequest();
        }

        public string GetPackedOutputValidationMessage()
        {
            if (!HasRequestedPackedOutput())
            {
                return "";
            }

            if (!HasAnyMeaningfulPackedDataSource())
            {
                return
                    "Packed output is blocked. Enable at least one generated packed-channel source first: " +
                    "Color-to-Metallic Mask, Cavity / AO Estimate, or Smoothness Estimate. " +
                    "This tool does not create URP/HDRP packed maps that contain only fallback constants.";
            }

            return GetPackedChannelSummary();
        }

        public string GetPackedChannelSummary()
        {
            if (_state == null)
            {
                return "";
            }

            string metallic = _state.MetallicMaskSettings != null && _state.MetallicMaskSettings.GenerateMetallic
                ? "generated Metallic"
                : "default Metallic";

            string ao = _state.CavityAOSettings != null && _state.CavityAOSettings.GenerateCavityAO
                ? "generated Cavity/AO"
                : "default AO";

            string smoothness = _state.SmoothnessSettings != null && _state.SmoothnessSettings.GenerateSmoothness
                ? "generated Smoothness"
                : "default Smoothness";

            return "Packed output will use " + metallic + ", " + ao + ", and " + smoothness + ".";
        }

        

        private bool HasAnyMeaningfulPackedDataSource()
        {
            if (_state == null)
            {
                return false;
            }

            bool hasMetallic =
                _state.MetallicMaskSettings != null &&
                _state.MetallicMaskSettings.GenerateMetallic;

            bool hasAO =
                _state.CavityAOSettings != null &&
                _state.CavityAOSettings.GenerateCavityAO;

            bool hasSmoothness =
                _state.SmoothnessSettings != null &&
                _state.SmoothnessSettings.GenerateSmoothness;

            return hasMetallic || hasAO || hasSmoothness;
        }


        public bool ConfirmPackedOutputGeneration()
        {
            if (!HasBlockingPackedOutputRequest())
            {
                return true;
            }

            string message = GetPackedOutputValidationMessage();

            if (_state != null)
            {
                _state.SetValidationMessage(message, MessageType.Error);
            }

            RequestRepaint();
            return false;
        }


    }
}