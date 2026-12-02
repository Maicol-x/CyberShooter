using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
namespace Veridian.TextureMapGen.Editor
{
    public class TextureMapGenDrawer
    {
        private readonly TextureMapGenPanel _panel;

        private Vector2 _scrollPosition;

        private bool _showInputs = true;
        private bool _showGeneration = true;
        private bool _showNormalSettings = true;
        private bool _showSmoothnessSettings = true;
        private bool _showCavityAOSettings = true;
        private bool _showMetallicSettings = false;
        private bool _showPreview = true;
        private bool _showOutput = true;
        private bool _showNormalInputSettings = true;
        private bool _showPackedOutputSettings = true;
        public TextureMapGenDrawer(TextureMapGenPanel panel)
        {
            _panel = panel;
        }

        public void DrawGUI(TextureMapGenState state)
        {
            if (state == null)
            {
                return;
            }

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            TextureMapGenGUIUtility.DrawQuickStartGuide("Veridian_TextureMapGen_QuickStart", () =>
            {
                EditorGUILayout.LabelField("Texture Map Gen", EditorStyles.boldLabel);

                EditorGUILayout.LabelField(
                    "Use this tool to generate editable starter maps from explicitly assigned albedo and/or normal textures. It is intended for AI-generated textures, photo textures, and incomplete texture sets.",
                    EditorStyles.wordWrappedLabel
                );

                GUILayout.Space(5);

                EditorGUILayout.LabelField("Suggested workflow:", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "1. Assign an albedo texture to the Albedo / Color slot.\n" +
                    "2. Optionally assign an existing normal map to the Normal Map slot.\n" +
                    "3. Enable the maps you want to estimate.\n" +
                    "4. Click Update Preview and inspect the result.\n" +
                    "5. Adjust settings manually, then generate the enabled outputs.",
                    EditorStyles.wordWrappedLabel
                );

                GUILayout.Space(5);

                EditorGUILayout.HelpBox(
                    "This tool does not guess texture roles from filenames and does not scan folders. Assign textures to the intended slots manually.",
                    MessageType.Info
                );

                EditorGUILayout.HelpBox(
                    "Generated maps are estimates. They cannot recover true geometry, true ambient occlusion, or physically accurate material identity from albedo alone.",
                    MessageType.Info
                );
            });

            int step = 1;

            DrawInputSection(state, ref step);
            DrawGenerationSection(state, ref step);
            DrawPreviewSection(state, ref step);
            DrawOutputSection(state, ref step);

            TextureMapGenGUIUtility.DrawPromotionalFooter();

            EditorGUILayout.EndScrollView();
        }

        private void DrawInputSection(TextureMapGenState state, ref int step)
        {
            if (TextureMapGenGUIUtility.DrawGroupHeader(ref _showInputs, step++ + ". Source Textures"))
            {
                EditorGUILayout.HelpBox(
                    "Assign textures manually. Filename guessing, folder scanning, and automatic material-style texture grouping are intentionally not used.",
                    MessageType.Info
                );

                EditorGUI.BeginChangeCheck();

                bool newUseMultipleTextureSets = DrawSpacedToggle(
                    new GUIContent(
                        "Apply Same Settings to Multiple Sets",
                        "Enables a small manual queue. All enabled sets use the same generation settings and must use the same input structure: all albedo-only, all normal-only, or all albedo + normal."
                    ),
                    state.UseMultipleTextureSets
                );

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(state, "Toggle Texture Map Gen Manual Queue");
                    state.UseMultipleTextureSets = newUseMultipleTextureSets;
                    state.ResetValidationMessage();
                    EditorUtility.SetDirty(state);
                }

                GUILayout.Space(5);

                if (state.UseMultipleTextureSets)
                {
                    DrawMultiInputSetList(state);
                }
                else
                {
                    TextureMapGenInputSet activeSet = state.GetActiveInputSet();
                    DrawInputSetBox(state, activeSet, 0, false);
                }

                GUILayout.Space(5);

                EditorGUILayout.BeginHorizontal();

                Color oldColor = GUI.backgroundColor;
                GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

                if (GUILayout.Button("Add Queue Set", EditorStyles.miniButton))
                {
                    state.UseMultipleTextureSets = true;
                    state.AddEmptyInputSet();
                }

                GUI.backgroundColor = oldColor;

                if (GUILayout.Button("Reset Status", EditorStyles.miniButton))
                {
                    state.ResetStatuses();
                }

                if (TextureMapGenGUIUtility.DrawDestructiveButton(
                        "Clear Inputs",
                        "Clears all assigned source textures.",
                        "Clear Inputs",
                        "Are you sure you want to clear all assigned source textures?",
                        GUILayout.Height(20)))
                {
                    state.ClearInputSets();
                }

                EditorGUILayout.EndHorizontal();
            }

            TextureMapGenGUIUtility.EndGroup();
        }
        private bool DrawSpacedToggle(GUIContent label, bool value)
        {
            EditorGUILayout.BeginHorizontal();

            bool newValue = EditorGUILayout.Toggle(
                value,
                GUILayout.Width(18)
            );

            GUILayout.Space(6);

            GUIStyle labelStyle = new GUIStyle(EditorStyles.label)
            {
                wordWrap = false,
                clipping = TextClipping.Clip
            };

            EditorGUILayout.LabelField(
                label,
                labelStyle,
                GUILayout.ExpandWidth(true)
            );

            EditorGUILayout.EndHorizontal();

            return newValue;
        }
        private void DrawMultiInputSetList(TextureMapGenState state)
        {
            if (state == null)
            {
                return;
            }

            state.EnsureOneInputSet();

            DrawMultiSetQueueSummary(state);

            GUILayout.Space(4);

            for (int i = 0; i < state.InputSets.Count; i++)
            {
                TextureMapGenInputSet set = state.InputSets[i];

                if (set == null)
                {
                    continue;
                }

                DrawInputSetBox(state, set, i, true);
            }
        }
        private void DrawMultiSetQueueSummary(TextureMapGenState state)
        {
            if (state == null)
            {
                return;
            }

            TextureMapGenInputStructure structure;
            string message;

            bool queueIsValid = state.TryGetEnabledQueueInputStructure(
                out structure,
                out message
            );

            MessageType messageType = queueIsValid
                ? MessageType.Info
                : MessageType.Warning;

            EditorGUILayout.HelpBox(
                message +
                "\n\nGenerate Active Set ignores the queue and processes only the focused set. Generate Enabled Sets processes the enabled queue only after this validation passes.",
                messageType
            );
        }
        private void DrawInputSetBox(TextureMapGenState state, TextureMapGenInputSet set, int index, bool showQueueControls)
        {
            if (state == null || set == null)
            {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();

            if (showQueueControls)
            {
                EditorGUI.BeginChangeCheck();

                bool newEnabled = EditorGUILayout.Toggle(set.Enabled, GUILayout.Width(20));

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(state, "Toggle Texture Map Gen Queue Set");
                    set.Enabled = newEnabled;
                    set.ResetStatus();
                    state.ResetValidationMessage();
                    EditorUtility.SetDirty(state);
                }

                string enabledPrefix = set.Enabled ? "" : "[Disabled] ";
                string title =
                    enabledPrefix +
                    "Set " + (index + 1) + ": " +
                    set.GetDisplayName() +
                    "  (" + set.GetInputStructureLabel() + ")";

                bool isActive = state.ActiveInputIndex == index;

                GUIStyle titleStyle = isActive ? EditorStyles.boldLabel : EditorStyles.label;

                if (!set.Enabled)
                {
                    titleStyle = EditorStyles.miniLabel;
                }

                EditorGUILayout.LabelField(title, titleStyle);

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Focus", EditorStyles.miniButton, GUILayout.Width(55)))
                {
                    state.SetActiveInputIndex(index);
                    EditorUtility.SetDirty(state);
                }

                Color oldColor = GUI.backgroundColor;
                GUI.backgroundColor = TextureMapGenGUIUtility.ColorDelete;

                if (GUILayout.Button("X", GUILayout.Width(24)))
                {
                    state.RemoveInputSetAt(index);
                    GUI.backgroundColor = oldColor;
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return;
                }

                GUI.backgroundColor = oldColor;
            }
            else
            {
                EditorGUILayout.LabelField(
                    "Primary Texture Set  (" + set.GetInputStructureLabel() + ")",
                    EditorStyles.boldLabel
                );
            }

            EditorGUILayout.EndHorizontal();

            GUILayout.Space(4);

            DrawTextureSlotObjectField(
                state,
                set,
                TextureMapGenInputRole.Albedo,
                new GUIContent(
                    "Albedo / Color",
                    "Primary source texture. Used for normal-from-height, smoothness estimate, cavity/AO estimate, and color-to-metallic masking."
                )
            );

            DrawTextureSlotDropZone(
                set,
                TextureMapGenInputRole.Albedo,
                "Drop Albedo / Color Texture Here",
                "Drop exactly one Texture2D asset here. It will be assigned as Albedo / Color. Folders and multiple dragged assets are not accepted."
            );

            DrawTextureSlotObjectField(
                state,
                set,
                TextureMapGenInputRole.Normal,
                new GUIContent(
                    "Normal Map",
                    "Optional. Used for normal processing, cavity/AO estimation, and normal-detail smoothness."
                )
            );

            DrawTextureSlotDropZone(
                set,
                TextureMapGenInputRole.Normal,
                "Drop Normal Texture Here",
                "Drop exactly one Texture2D asset here. It will be assigned as a Normal Map. Folders and multiple dragged assets are not accepted."
            );

            DrawBaseNameOverrideField(state, set);

            DrawInputSetStatus(set);

            if (!set.HasAnyInput())
            {
                EditorGUILayout.HelpBox(
                    "Assign an albedo texture, a normal texture, or both. Texture roles are not guessed from filenames.",
                    MessageType.None
                );
            }
            else if (set.Albedo == null)
            {
                EditorGUILayout.HelpBox(
                    "This set has no albedo. Metallic color masking and albedo-derived normal/smoothness maps will be unavailable.",
                    MessageType.Warning
                );
            }
            else if (set.Normal == null)
            {
                EditorGUILayout.HelpBox(
                    "Normal input is optional. Use the Normal Map slot only for textures you want decoded or processed as normal maps.",
                    MessageType.None
                );
            }

            EditorGUILayout.EndVertical();
            GUILayout.Space(4);
        }
        private void DrawTextureSlotObjectField(
       TextureMapGenState state,
       TextureMapGenInputSet set,
       TextureMapGenInputRole role,
       GUIContent label)
        {
            if (state == null || set == null)
            {
                return;
            }

            Texture2D currentTexture =
                role == TextureMapGenInputRole.Normal
                    ? set.Normal
                    : set.Albedo;

            EditorGUI.BeginChangeCheck();

            Texture2D newTexture = (Texture2D)EditorGUILayout.ObjectField(
                label,
                currentTexture,
                typeof(Texture2D),
                false
            );

            if (EditorGUI.EndChangeCheck())
            {
                state.AssignTextureToInputSet(set, newTexture, role);
                currentTexture = newTexture;
            }

            DrawTextureSlotDiagnostic(currentTexture, role);
        }

        private void DrawTextureSlotDiagnostic(Texture2D texture, TextureMapGenInputRole role)
        {
            TextureMapGenTextureSlotDiagnostic diagnostic = GetTextureSlotDiagnostic(texture, role);

            if (!diagnostic.HasMessage)
            {
                return;
            }

            Color oldColor = GUI.color;

            switch (diagnostic.Severity)
            {
                case TextureMapGenTextureDiagnosticSeverity.Good:
                    GUI.color = new Color(0.45f, 0.9f, 0.45f);
                    break;

                case TextureMapGenTextureDiagnosticSeverity.Warning:
                    GUI.color = Color.yellow;
                    break;

                case TextureMapGenTextureDiagnosticSeverity.Error:
                    GUI.color = Color.red;
                    break;

                case TextureMapGenTextureDiagnosticSeverity.Empty:
                default:
                    GUI.color = Color.gray;
                    break;
            }

            EditorGUILayout.LabelField(
                "Input Status",
                diagnostic.Message,
                EditorStyles.wordWrappedMiniLabel
            );

            GUI.color = oldColor;
        }

        private TextureMapGenTextureSlotDiagnostic GetTextureSlotDiagnostic(
            Texture2D texture,
            TextureMapGenInputRole role)
        {
            if (texture == null)
            {
                return new TextureMapGenTextureSlotDiagnostic(
                    TextureMapGenTextureDiagnosticSeverity.Empty,
                    "No texture assigned."
                );
            }

            string assetPath = AssetDatabase.GetAssetPath(texture);

            if (string.IsNullOrEmpty(assetPath))
            {
                return new TextureMapGenTextureSlotDiagnostic(
                    TextureMapGenTextureDiagnosticSeverity.Warning,
                    "Texture has no AssetDatabase path. The tool will attempt to process it, but project-asset importer diagnostics are unavailable."
                );
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;

            if (importer == null)
            {
                return new TextureMapGenTextureSlotDiagnostic(
                    TextureMapGenTextureDiagnosticSeverity.Warning,
                    "TextureImporter was not available. The tool will validate copy/read access during Evaluate."
                );
            }

            List<string> notes = new List<string>();
            TextureMapGenTextureDiagnosticSeverity severity = TextureMapGenTextureDiagnosticSeverity.Good;

            if (role == TextureMapGenInputRole.Normal)
            {
                if (importer.textureType == TextureImporterType.NormalMap)
                {
                    notes.Add("Normal slot: importer type is Normal Map.");
                }
                else
                {
                    severity = TextureMapGenTextureDiagnosticSeverity.Warning;

                    notes.Add(
                        "Normal slot: importer type is " + importer.textureType +
                        ", not Normal Map. This is allowed, but use the Normal Input Read Mode if decoding looks wrong."
                    );
                }
            }
            else if (role == TextureMapGenInputRole.Albedo)
            {
                if (importer.textureType == TextureImporterType.NormalMap)
                {
                    severity = TextureMapGenTextureDiagnosticSeverity.Warning;

                    notes.Add(
                        "Albedo slot: this texture is imported as a Normal Map. Assign a color/albedo texture here unless this is intentional."
                    );
                }
                else
                {
                    notes.Add("Albedo slot: importer type is " + importer.textureType + ".");
                }
            }

            if (!importer.isReadable)
            {
                if (severity == TextureMapGenTextureDiagnosticSeverity.Good)
                {
                    severity = TextureMapGenTextureDiagnosticSeverity.Warning;
                }

                notes.Add(
                    "Read/Write is disabled. This is usually fine; the tool validates a RenderTexture copy path during Evaluate."
                );
            }
            else
            {
                notes.Add("Read/Write is enabled.");
            }

            notes.Add("Size: " + texture.width + "x" + texture.height + ".");

            return new TextureMapGenTextureSlotDiagnostic(
                severity,
                string.Join(" ", notes)
            );
        }

        private void DrawTextureSlotDropZone(
            TextureMapGenInputSet set,
            TextureMapGenInputRole role,
            string text,
            string tooltip)
        {
            Rect dropRect = TextureMapGenGUIUtility.DrawDragAndDropZone(text, tooltip);
            _panel.HandleTextureSlotDragAndDrop(dropRect, set, role);
        }

        private void DrawBaseNameOverrideField(TextureMapGenState state, TextureMapGenInputSet set)
        {
            if (state == null || set == null)
            {
                return;
            }

            EditorGUI.BeginChangeCheck();

            string newBaseNameOverride = EditorGUILayout.TextField(
                new GUIContent(
                    "Base Name Override",
                    "Optional output base name for this set. If empty, the albedo or normal texture name is used exactly as assigned."
                ),
                set.BaseNameOverride
            );

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(state, "Edit Texture Map Gen Base Name Override");

                set.BaseNameOverride = newBaseNameOverride;
                set.ResetStatus();
                state.ResetValidationMessage();

                EditorUtility.SetDirty(state);
            }
        }
        private void DrawInputSetStatus(TextureMapGenInputSet set)
        {
            if (set == null)
            {
                return;
            }

            string label = set.Status.ToString();
            Color oldColor = GUI.color;

            switch (set.Status)
            {
                case TextureMapGenStatus.Pending:
                    GUI.color = Color.gray;
                    break;

                case TextureMapGenStatus.Ready:
                    GUI.color = Color.green;
                    break;

                case TextureMapGenStatus.Processing:
                    GUI.color = Color.yellow;
                    break;

                case TextureMapGenStatus.Generated:
                    GUI.color = new Color(0.5f, 0.8f, 1f);
                    break;

                case TextureMapGenStatus.Error:
                    GUI.color = Color.red;
                    break;
            }

            EditorGUILayout.LabelField("Status", label, EditorStyles.miniBoldLabel);
            GUI.color = oldColor;

            if (set.Status == TextureMapGenStatus.Error && !string.IsNullOrEmpty(set.ErrorMessage))
            {
                EditorGUILayout.HelpBox(set.ErrorMessage, MessageType.Error);
            }

            if (set.Status == TextureMapGenStatus.Generated)
            {
                if (!string.IsNullOrEmpty(set.LastGeneratedHeightPath))
                {
                    EditorGUILayout.LabelField("Generated Height", set.LastGeneratedHeightPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedNormalPath))
                {
                    EditorGUILayout.LabelField("Generated Normal", set.LastGeneratedNormalPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastProcessedNormalPath))
                {
                    EditorGUILayout.LabelField("Processed Normal", set.LastProcessedNormalPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedSmoothnessPath))
                {
                    EditorGUILayout.LabelField("Generated Smoothness", set.LastGeneratedSmoothnessPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedCavityAOPath))
                {
                    EditorGUILayout.LabelField("Generated Cavity / AO", set.LastGeneratedCavityAOPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedMetallicPath))
                {
                    EditorGUILayout.LabelField("Generated Metallic", set.LastGeneratedMetallicPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedURPLitPackedPath))
                {
                    EditorGUILayout.LabelField("URP Lit Packed", set.LastGeneratedURPLitPackedPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedHDRPMaskMapPath))
                {
                    EditorGUILayout.LabelField("HDRP Mask Map", set.LastGeneratedHDRPMaskMapPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedURPMaterialPath))
                {
                    EditorGUILayout.LabelField("URP Material", set.LastGeneratedURPMaterialPath, EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(set.LastGeneratedHDRPMaterialPath))
                {
                    EditorGUILayout.LabelField("HDRP Material", set.LastGeneratedHDRPMaterialPath, EditorStyles.miniLabel);
                }
            }
        }

        private void DrawGenerationSection(TextureMapGenState state, ref int step)
        {
            if (TextureMapGenGUIUtility.DrawGroupHeader(ref _showGeneration, step++ + ". Map Generation Settings"))
            {
                EditorGUILayout.HelpBox(
                    "Enable only the maps you want to estimate from the assigned source textures. These settings should usually be adjusted per texture after inspecting the preview.",
                    MessageType.Info
                );

                DrawNormalSettings(state);
                DrawNormalInputSettings(state);
                DrawSmoothnessSettings(state);
                DrawCavityAOSettings(state);
                DrawMetallicMaskSettings(state);
            }

            TextureMapGenGUIUtility.EndGroup();
        }
        private void DrawNormalInputSettings(TextureMapGenState state)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();

            state.NormalInputSettings.ProcessNormalInput = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Process Existing Normal Map",
                    "Processes the assigned normal map by applying read-mode handling, green-channel flipping, strength adjustment, blue-channel rebuilding, and normalization."
                ),
                state.NormalInputSettings.ProcessNormalInput,
                EditorStyles.boldLabel
            );

            bool normalInputRelevant =
                state.NormalInputSettings.ProcessNormalInput ||
                (
                    state.SmoothnessSettings.GenerateSmoothness &&
                    state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail
                ) ||
                (
                    state.CavityAOSettings.GenerateCavityAO &&
                    state.CavityAOSettings.PreferNormalInputWhenAvailable
                );

            if (normalInputRelevant)
            {
                _showNormalInputSettings = EditorGUILayout.Foldout(
                    _showNormalInputSettings,
                    " Normal Input Processing Settings",
                    true
                );

                if (_showNormalInputSettings)
                {
                    EditorGUI.indentLevel++;

                    EditorGUILayout.HelpBox(
                        "Use Auto Detect first. If a Unity-imported normal appears broken, try Standard RGB Normal, Red / Green Packed, or Unity Packed A/G manually.",
                        MessageType.None
                    );

                    state.NormalInputSettings.ReadMode = (TextureMapGenNormalInputReadMode)EditorGUILayout.EnumPopup(
                        new GUIContent("Read Mode", "How the source normal texture should be decoded before processing."),
                        state.NormalInputSettings.ReadMode
                    );

                    state.NormalInputSettings.Strength = EditorGUILayout.Slider(
                        new GUIContent("Strength", "Scales the tangent-space X/Y normal detail. 1.0 preserves source strength. 0.0 flattens the map."),
                        state.NormalInputSettings.Strength,
                        0.0f,
                        4.0f
                    );

                    state.NormalInputSettings.FlipGreenChannel = EditorGUILayout.Toggle(
                        new GUIContent("Flip Green Channel", "Switches between common DirectX/OpenGL normal Y orientation conventions."),
                        state.NormalInputSettings.FlipGreenChannel
                    );

                    state.NormalInputSettings.RebuildBlueChannel = EditorGUILayout.Toggle(
                        new GUIContent("Rebuild Blue Channel", "Recalculates the Z/up channel from X/Y. Useful for repairing packed or strength-adjusted normal maps."),
                        state.NormalInputSettings.RebuildBlueChannel
                    );

                    state.NormalInputSettings.NormalizeOutput = EditorGUILayout.Toggle(
                        new GUIContent("Normalize Output", "Normalizes each output normal vector before encoding it back to RGB."),
                        state.NormalInputSettings.NormalizeOutput
                    );

                    EditorGUI.indentLevel--;
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(state, "Edit Normal Input Settings");
                state.ResetValidationMessage();
                EditorUtility.SetDirty(state);
            }

            EditorGUILayout.EndVertical();
        }
        private void DrawNormalSettings(TextureMapGenState state)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            float oldLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Max(oldLabelWidth, 180f);

            EditorGUI.BeginChangeCheck();

            state.NormalSettings.GenerateNormal = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Generate Normal Map",
                    "Creates a blue/purple tangent-space normal map from an estimated height field."
                ),
                state.NormalSettings.GenerateNormal,
                EditorStyles.boldLabel
            );

            if (state.NormalSettings.GenerateNormal)
            {
                _showNormalSettings = EditorGUILayout.Foldout(
                    _showNormalSettings,
                    " Normal from Height Estimate Settings",
                    true
                );

                if (_showNormalSettings)
                {
                    EditorGUI.indentLevel++;

                    state.NormalSettings.HeightExtractionMode =
                        (TextureMapGenHeightExtractionMode)EditorGUILayout.EnumPopup(
                            new GUIContent(
                                "Height Extraction Mode",
                                "Controls how the albedo texture is converted into an estimated height field before normal generation."
                            ),
                            state.NormalSettings.HeightExtractionMode
                        );

                    if (state.NormalSettings.HeightExtractionMode == TextureMapGenHeightExtractionMode.HybridLuminanceColorEdges)
                    {
                        EditorGUILayout.HelpBox(
                            "Hybrid mode uses perceived brightness for broad height and RGB color differences to emphasize seams, cracks, grout lines, panel edges, and AI-generated texture boundaries.",
                            MessageType.None
                        );
                    }
                    else if (state.NormalSettings.HeightExtractionMode == TextureMapGenHeightExtractionMode.ColorDifferenceEdges)
                    {
                        EditorGUILayout.HelpBox(
                            "Color Difference mode ignores broad brightness and focuses on local RGB changes. This is useful for seams and tile/cobble divisions, but may exaggerate painted color boundaries.",
                            MessageType.None
                        );
                    }
                    else if (state.NormalSettings.HeightExtractionMode == TextureMapGenHeightExtractionMode.CustomChannelMix)
                    {
                        EditorGUILayout.HelpBox(
                            "Custom Channel Mix lets you build the height estimate from several channels at once. Luminance is roughly R 0.2126, G 0.7152, B 0.0722.",
                            MessageType.None
                        );
                    }

                    if (state.NormalSettings.HeightExtractionMode == TextureMapGenHeightExtractionMode.CustomChannelMix)
                    {
                        GUILayout.Space(4);
                        EditorGUILayout.LabelField("Custom Height Mix", EditorStyles.miniBoldLabel);

                        state.NormalSettings.CustomRedWeight = EditorGUILayout.Slider(
                            new GUIContent("Red Weight", "Contribution of the red channel."),
                            state.NormalSettings.CustomRedWeight,
                            -4.0f,
                            4.0f
                        );

                        state.NormalSettings.CustomGreenWeight = EditorGUILayout.Slider(
                            new GUIContent("Green Weight", "Contribution of the green channel."),
                            state.NormalSettings.CustomGreenWeight,
                            -4.0f,
                            4.0f
                        );

                        state.NormalSettings.CustomBlueWeight = EditorGUILayout.Slider(
                            new GUIContent("Blue Weight", "Contribution of the blue channel."),
                            state.NormalSettings.CustomBlueWeight,
                            -4.0f,
                            4.0f
                        );

                        state.NormalSettings.CustomAlphaWeight = EditorGUILayout.Slider(
                            new GUIContent("Alpha Weight", "Contribution of the alpha channel."),
                            state.NormalSettings.CustomAlphaWeight,
                            -4.0f,
                            4.0f
                        );

                        state.NormalSettings.CustomSaturationWeight = EditorGUILayout.Slider(
                            new GUIContent("Saturation Weight", "Contribution of RGB saturation."),
                            state.NormalSettings.CustomSaturationWeight,
                            -4.0f,
                            4.0f
                        );

                        state.NormalSettings.NormalizeCustomWeights = EditorGUILayout.Toggle(
                            new GUIContent("Normalize Weights", "Normalizes absolute custom weights so the result stays in a more stable range."),
                            state.NormalSettings.NormalizeCustomWeights
                        );
                    }

                    bool showColorEdgeControls =
                        state.NormalSettings.HeightExtractionMode == TextureMapGenHeightExtractionMode.HybridLuminanceColorEdges ||
                        state.NormalSettings.HeightExtractionMode == TextureMapGenHeightExtractionMode.ColorDifferenceEdges;

                    if (showColorEdgeControls)
                    {
                        GUILayout.Space(4);
                        EditorGUILayout.LabelField("Color Edge / Seam Emphasis", EditorStyles.miniBoldLabel);

                        state.NormalSettings.ColorEdgeInfluence = EditorGUILayout.Slider(
                            new GUIContent("Color Edge Influence", "How strongly local RGB differences affect the height estimate."),
                            state.NormalSettings.ColorEdgeInfluence,
                            0.0f,
                            4.0f
                        );

                        state.NormalSettings.ColorEdgeRadius = EditorGUILayout.IntSlider(
                            new GUIContent("Color Edge Radius", "Pixel radius used to detect local RGB differences."),
                            state.NormalSettings.ColorEdgeRadius,
                            1,
                            8
                        );

                        state.NormalSettings.TreatColorEdgesAsGrooves = EditorGUILayout.Toggle(
                            new GUIContent("Treat Edges as Grooves", "When enabled, color boundaries are interpreted as recessed seams/cracks rather than raised ridges."),
                            state.NormalSettings.TreatColorEdgesAsGrooves
                        );
                    }

                    GUILayout.Space(4);
                    EditorGUILayout.LabelField("Broad Shape", EditorStyles.miniBoldLabel);

                    state.NormalSettings.Strength = EditorGUILayout.Slider(
                        new GUIContent("Normal Strength", "Controls how strongly the height estimate affects the final normal direction."),
                        state.NormalSettings.Strength,
                        0.05f,
                        40.0f
                    );

                    state.NormalSettings.SmoothRadius = EditorGUILayout.Slider(
                        new GUIContent("Broad Smooth Radius", "Blurs the height estimate before normal generation. Higher values emphasize larger forms like cobbles, bricks, tiles, and planks."),
                        state.NormalSettings.SmoothRadius,
                        0.0f,
                        32.0f
                    );

                    state.NormalSettings.DetailContrast = EditorGUILayout.Slider(
                        new GUIContent("Height Contrast", "Increases or decreases contrast in the estimated height field."),
                        state.NormalSettings.DetailContrast,
                        0.0f,
                        8.0f
                    );

                    GUILayout.Space(4);
                    EditorGUILayout.LabelField("Fine Detail", EditorStyles.miniBoldLabel);

                    state.NormalSettings.FineDetailStrength = EditorGUILayout.Slider(
                        new GUIContent("Fine Detail Strength", "Adds high-frequency albedo detail back into the height estimate after broad smoothing."),
                        state.NormalSettings.FineDetailStrength,
                        0.0f,
                        8.0f
                    );

                    state.NormalSettings.FineDetailRadius = EditorGUILayout.Slider(
                        new GUIContent("Fine Detail Radius", "Controls the local smoothing radius used to isolate fine detail."),
                        state.NormalSettings.FineDetailRadius,
                        0.0f,
                        8.0f
                    );

                    GUILayout.Space(4);
                    EditorGUILayout.LabelField("Orientation", EditorStyles.miniBoldLabel);

                    state.NormalSettings.InvertHeight = EditorGUILayout.Toggle(
                        new GUIContent("Invert Height", "Swaps raised and recessed areas."),
                        state.NormalSettings.InvertHeight
                    );

                    state.NormalSettings.FlipGreenChannel = EditorGUILayout.Toggle(
                        new GUIContent("Flip Green Channel", "Switches between common DirectX/OpenGL normal Y orientation conventions."),
                        state.NormalSettings.FlipGreenChannel
                    );

                    state.NormalSettings.NormalizeOutput = EditorGUILayout.Toggle(
                        new GUIContent("Normalize Output", "Normalizes the final encoded normal vector."),
                        state.NormalSettings.NormalizeOutput
                    );

                    EditorGUI.indentLevel--;
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(state, "Edit Normal Generation Settings");
                state.ResetValidationMessage();
                EditorUtility.SetDirty(state);
                _panel.QueuePreviewUpdateIfAutoEnabled();
            }

            EditorGUIUtility.labelWidth = oldLabelWidth;
            EditorGUILayout.EndVertical();
        }

        private void DrawSmoothnessSettings(TextureMapGenState state)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();

            state.SmoothnessSettings.GenerateSmoothness = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Generate Smoothness Estimate",
                    "Creates an editable grayscale smoothness estimate from albedo-derived data, normal detail, or the generated metallic mask."
                ),
                state.SmoothnessSettings.GenerateSmoothness,
                EditorStyles.boldLabel
            );

            if (state.SmoothnessSettings.GenerateSmoothness)
            {
                _showSmoothnessSettings = EditorGUILayout.Foldout(_showSmoothnessSettings, " Smoothness Estimate Settings", true);

                if (_showSmoothnessSettings)
                {
                    EditorGUI.indentLevel++;

                    state.SmoothnessSettings.Source = (TextureMapGenSmoothnessSource)EditorGUILayout.EnumPopup(
                        new GUIContent("Source", "The source rule used to estimate smoothness."),
                        state.SmoothnessSettings.Source
                    );

                    if (state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.NormalDetail)
                    {
                        EditorGUILayout.HelpBox(
                            "Uses the Normal Map input. Flatter regions become smoother, and stronger normal-detail variation becomes rougher.",
                            MessageType.None
                        );
                    }
                    else if (state.SmoothnessSettings.Source == TextureMapGenSmoothnessSource.MetallicMask)
                    {
                        if (!state.MetallicMaskSettings.GenerateMetallic)
                        {
                            EditorGUILayout.HelpBox(
                                "This source requires Color-to-Metallic Mask generation to be enabled.",
                                MessageType.Warning
                            );
                        }
                        else
                        {
                            EditorGUILayout.HelpBox(
                                "Smoothness will be derived from the generated metallic mask values. Selected metallic regions will tend toward the higher smoothness range.",
                                MessageType.None
                            );
                        }
                    }

                    if (state.SmoothnessSettings.Source != TextureMapGenSmoothnessSource.MetallicMask)
                    {
                        state.SmoothnessSettings.BrighterIsSmoother = EditorGUILayout.Toggle(
                            new GUIContent("Brighter Is Smoother", "When enabled, brighter source values produce higher smoothness."),
                            state.SmoothnessSettings.BrighterIsSmoother
                        );
                    }

                    state.SmoothnessSettings.MinimumSmoothness = EditorGUILayout.Slider(
                        new GUIContent("Minimum Smoothness", "Lowest smoothness value allowed in the output."),
                        state.SmoothnessSettings.MinimumSmoothness,
                        0.0f,
                        1.0f
                    );

                    state.SmoothnessSettings.MaximumSmoothness = EditorGUILayout.Slider(
                        new GUIContent("Maximum Smoothness", "Highest smoothness value allowed in the output."),
                        state.SmoothnessSettings.MaximumSmoothness,
                        0.0f,
                        1.0f
                    );

                    if (state.SmoothnessSettings.MaximumSmoothness < state.SmoothnessSettings.MinimumSmoothness)
                    {
                        state.SmoothnessSettings.MaximumSmoothness = state.SmoothnessSettings.MinimumSmoothness;
                    }

                    state.SmoothnessSettings.Contrast = EditorGUILayout.Slider(
                        new GUIContent("Contrast", "Adjusts output smoothness contrast."),
                        state.SmoothnessSettings.Contrast,
                        0.1f,
                        4.0f
                    );

                    state.SmoothnessSettings.BlurRadius = EditorGUILayout.Slider(
                        new GUIContent("Blur Radius", "Softens the generated smoothness map."),
                        state.SmoothnessSettings.BlurRadius,
                        0.0f,
                        12.0f
                    );

                    state.SmoothnessSettings.ReduceSmoothnessInCavities = EditorGUILayout.Toggle(
                        new GUIContent("Reduce Smoothness in Cavities", "Makes estimated cavity/AO regions slightly rougher."),
                        state.SmoothnessSettings.ReduceSmoothnessInCavities
                    );

                    if (state.MetallicMaskSettings.GenerateMetallic &&
                        state.SmoothnessSettings.Source != TextureMapGenSmoothnessSource.MetallicMask)
                    {
                        state.SmoothnessSettings.BoostSmoothnessOnMetallicMask = EditorGUILayout.Toggle(
                            new GUIContent("Boost Selected Metallic Smoothness", "Raises smoothness in areas selected by the Color-to-Metallic Mask."),
                            state.SmoothnessSettings.BoostSmoothnessOnMetallicMask
                        );

                        if (state.SmoothnessSettings.BoostSmoothnessOnMetallicMask)
                        {
                            state.SmoothnessSettings.MetallicSmoothnessBoost = EditorGUILayout.Slider(
                                new GUIContent("Metallic Smoothness Boost", "Additional smoothness added to selected metallic areas after the base smoothness estimate is calculated."),
                                state.SmoothnessSettings.MetallicSmoothnessBoost,
                                0.0f,
                                1.0f
                            );
                        }
                    }

                    EditorGUI.indentLevel--;
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(state, "Edit Smoothness Generation Settings");
                state.ResetValidationMessage();
                EditorUtility.SetDirty(state);
            }

            EditorGUILayout.EndVertical();
        }
        private void DrawCavityAOSettings(TextureMapGenState state)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();

            state.CavityAOSettings.GenerateCavityAO = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Generate Cavity / AO Estimate",
                    "Creates a subtle grayscale cavity or AO-like map from albedo-derived height or normal detail. This is not true baked AO."
                ),
                state.CavityAOSettings.GenerateCavityAO,
                EditorStyles.boldLabel
            );

            if (state.CavityAOSettings.GenerateCavityAO)
            {
                _showCavityAOSettings = EditorGUILayout.Foldout(
                    _showCavityAOSettings,
                    " Cavity / AO Estimate Settings",
                    true
                );

                if (_showCavityAOSettings)
                {
                    EditorGUI.indentLevel++;

                    EditorGUILayout.HelpBox(
                        "This estimate is stronger by default than the earlier version. Use Darkest Output and Lightest Output to keep the AO visible without crushing it to black.",
                        MessageType.None
                    );

                    state.CavityAOSettings.PreferNormalInputWhenAvailable = EditorGUILayout.Toggle(
                        new GUIContent("Prefer Normal Input", "Uses the assigned normal map as the preferred source for cavity/AO estimation when available."),
                        state.CavityAOSettings.PreferNormalInputWhenAvailable
                    );

                    state.CavityAOSettings.Strength = EditorGUILayout.Slider(
                        new GUIContent("Strength", "Controls how dark the estimated cavity/AO result can become."),
                        state.CavityAOSettings.Strength,
                        0.0f,
                        5.0f
                    );

                    state.CavityAOSettings.Radius = EditorGUILayout.Slider(
                        new GUIContent("Radius", "Controls the local neighborhood size used for cavity/AO estimation."),
                        state.CavityAOSettings.Radius,
                        1.0f,
                        64.0f
                    );

                    state.CavityAOSettings.Bias = EditorGUILayout.Slider(
                        new GUIContent("Bias", "Offsets the cavity/AO response toward lighter or darker output."),
                        state.CavityAOSettings.Bias,
                        -2.0f,
                        2.0f
                    );

                    state.CavityAOSettings.Contrast = EditorGUILayout.Slider(
                        new GUIContent("Contrast", "Adjusts contrast in the cavity/AO estimate. Extreme values can crush detail."),
                        state.CavityAOSettings.Contrast,
                        0.1f,
                        8.0f
                    );

                    state.CavityAOSettings.BlurRadius = EditorGUILayout.Slider(
                        new GUIContent("Blur Radius", "Softens the cavity/AO estimate."),
                        state.CavityAOSettings.BlurRadius,
                        0.0f,
                        32.0f
                    );

                    state.CavityAOSettings.KeepMostlyWhite = EditorGUILayout.Toggle(
                        new GUIContent("Keep Mostly White", "Keeps the output subtle and prevents over-dark fake AO."),
                        state.CavityAOSettings.KeepMostlyWhite
                    );

                    state.CavityAOSettings.RemoveBroadLighting = EditorGUILayout.Toggle(
                        new GUIContent("Reduce Broad Lighting", "For albedo-derived AO, attempts to focus on local cavity-like detail rather than broad brightness."),
                        state.CavityAOSettings.RemoveBroadLighting
                    );

                    GUILayout.Space(4);
                    EditorGUILayout.LabelField("Output Range", EditorStyles.miniBoldLabel);

                    state.CavityAOSettings.DarkestOutput = EditorGUILayout.Slider(
                        new GUIContent("Darkest Output", "The lowest value allowed in the AO estimate."),
                        state.CavityAOSettings.DarkestOutput,
                        0.0f,
                        1.0f
                    );

                    state.CavityAOSettings.LightestOutput = EditorGUILayout.Slider(
                        new GUIContent("Lightest Output", "The highest value allowed in the AO estimate."),
                        state.CavityAOSettings.LightestOutput,
                        0.0f,
                        1.0f
                    );

                    if (state.CavityAOSettings.LightestOutput < state.CavityAOSettings.DarkestOutput)
                    {
                        state.CavityAOSettings.LightestOutput = state.CavityAOSettings.DarkestOutput;
                    }

                    EditorGUI.indentLevel--;
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(state, "Edit Cavity AO Settings");
                state.ResetValidationMessage();
                EditorUtility.SetDirty(state);
                _panel.QueuePreviewUpdateIfAutoEnabled();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawMetallicMaskSettings(TextureMapGenState state)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();

            state.MetallicMaskSettings.GenerateMetallic = EditorGUILayout.ToggleLeft(
                new GUIContent(
                    "Generate Color-to-Metallic Mask",
                    "Creates a metallic mask by selecting pixels similar to a user-chosen color. This is user-guided masking, not automatic metal detection."
                ),
                state.MetallicMaskSettings.GenerateMetallic,
                EditorStyles.boldLabel
            );

            if (state.MetallicMaskSettings.GenerateMetallic)
            {
                _showMetallicSettings = EditorGUILayout.Foldout(_showMetallicSettings, " Color-to-Metallic Mask Settings", true);

                if (_showMetallicSettings)
                {
                    EditorGUI.indentLevel++;

                    EditorGUILayout.HelpBox(
                        "Metallic cannot be reliably inferred from albedo alone. This section creates a useful metallic mask by selecting color regions such as gold trim, screws, copper wires, silver panels, or painted metal details.",
                        MessageType.Info
                    );

                    state.MetallicMaskSettings.TargetColor = EditorGUILayout.ColorField(
                        new GUIContent("Target Color", "Pixels similar to this color become metallic according to the selected metallic value."),
                        state.MetallicMaskSettings.TargetColor
                    );

                    state.MetallicMaskSettings.ColorTolerance = EditorGUILayout.Slider(
                        new GUIContent("Color Tolerance", "How close a pixel must be to the target color to become selected."),
                        state.MetallicMaskSettings.ColorTolerance,
                        0.0f,
                        1.0f
                    );

                    state.MetallicMaskSettings.EdgeSoftness = EditorGUILayout.Slider(
                        new GUIContent("Edge Softness", "Softens the transition around selected color regions."),
                        state.MetallicMaskSettings.EdgeSoftness,
                        0.0f,
                        1.0f
                    );

                    state.MetallicMaskSettings.SelectedMetallicValue = EditorGUILayout.Slider(
                        new GUIContent("Selected Metallic", "Metallic value for selected color areas."),
                        state.MetallicMaskSettings.SelectedMetallicValue,
                        0.0f,
                        1.0f
                    );

                    state.MetallicMaskSettings.UnselectedMetallicValue = EditorGUILayout.Slider(
                        new GUIContent("Unselected Metallic", "Metallic value for all non-selected areas."),
                        state.MetallicMaskSettings.UnselectedMetallicValue,
                        0.0f,
                        1.0f
                    );

                    if (state.SmoothnessSettings.GenerateSmoothness)
                    {
                        state.MetallicMaskSettings.AlsoBoostSmoothnessOnSelectedColor = EditorGUILayout.Toggle(
                            new GUIContent("Allow Smoothness Boost", "Allows selected metallic regions to become smoother when smoothness generation and smoothness boost are enabled."),
                            state.MetallicMaskSettings.AlsoBoostSmoothnessOnSelectedColor
                        );
                    }

                    EditorGUI.indentLevel--;
                }
            }

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(state, "Edit Metallic Mask Settings");
                state.ResetValidationMessage();
                EditorUtility.SetDirty(state);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawPreviewSection(TextureMapGenState state, ref int step)
        {
            if (TextureMapGenGUIUtility.DrawGroupHeader(ref _showPreview, step++ + ". External Preview"))
            {
                EditorGUILayout.HelpBox(
                    "Preview updates are manual. Preview generation uses temporary downsampled source copies for responsiveness. Saved outputs still use the original source texture resolution.",
                    MessageType.Info
                );

                EditorGUI.BeginChangeCheck();

                int newPreviewMaxResolution = EditorGUILayout.IntSlider(
                    new GUIContent(
                        "Preview Max Resolution",
                        "Maximum width or height used for temporary preview generation. This does not change saved output size."
                    ),
                    state.GetClampedPreviewMaxResolution(),
                    128,
                    4096
                );

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(state, "Edit Texture Map Gen Preview Resolution");
                    state.SetPreviewMaxResolution(newPreviewMaxResolution);
                    EditorUtility.SetDirty(state);
                }

                EditorGUI.BeginChangeCheck();

                bool showPreviewWindow = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Show Preview Window",
                        "Opens a dedicated external preview window for source, height, normal, smoothness, cavity/AO, metallic, and processed normal previews."
                    ),
                    state.ShowPreviewWindow
                );

                if (EditorGUI.EndChangeCheck())
                {
                    _panel.TogglePreviewWindow(showPreviewWindow);
                }

                GUILayout.Space(5);

                DrawPreviewLifecycleStatus(state);

                if (state.ShowPreviewWindow)
                {
                    GUILayout.Space(5);

                    using (new EditorGUI.DisabledScope(!_panel.CanGenerateUnifiedPreview()))
                    {
                        Color oldColor = GUI.backgroundColor;
                        GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

                        if (GUILayout.Button(
                                new GUIContent(
                                    "Update Preview",
                                    "Manually regenerates all currently relevant preview maps for the active texture set."
                                ),
                                TextureMapGenGUIUtility.GetActionButtonStyle(),
                                GUILayout.Height(30)))
                        {
                            _panel.GenerateUnifiedPreview();
                        }

                        GUI.backgroundColor = oldColor;
                    }

                    GUILayout.Space(5);

                    DrawPreviewStatusSummary(state);
                }
                else
                {
                    GUILayout.Space(5);
                    EditorGUILayout.HelpBox(
                        "Enable Show Preview Window to inspect the height estimate, generated normal map, smoothness, cavity/AO, metallic mask, packed maps, and processed normal outputs before saving.",
                        MessageType.None
                    );
                }
            }

            TextureMapGenGUIUtility.EndGroup();
        }
        private void DrawPreviewLifecycleStatus(TextureMapGenState state)
        {
            if (state == null)
            {
                return;
            }

            MessageType messageType;

            switch (state.PreviewState)
            {
                case TextureMapGenPreviewState.Current:
                    messageType = MessageType.Info;
                    break;

                case TextureMapGenPreviewState.Stale:
                    messageType = MessageType.Warning;
                    break;

                case TextureMapGenPreviewState.Generating:
                    messageType = MessageType.Info;
                    break;

                case TextureMapGenPreviewState.Error:
                    messageType = MessageType.Error;
                    break;

                case TextureMapGenPreviewState.NotGenerated:
                default:
                    messageType = MessageType.None;
                    break;
            }

            string label = GetPreviewLifecycleLabel(state);

            if (!string.IsNullOrWhiteSpace(state.PreviewStatusMessage))
            {
                label += "\n" + state.PreviewStatusMessage;
            }

            if (state.PreviewState == TextureMapGenPreviewState.Current &&
                state.LastPreviewUpdateTime != default)
            {
                label += "\nLast updated: " + state.LastPreviewUpdateTime.ToString("HH:mm:ss");
            }

            EditorGUILayout.HelpBox(label, messageType);
        }
        private string GetPreviewLifecycleLabel(TextureMapGenState state)
        {
            if (state == null)
            {
                return "Preview: Unknown";
            }

            switch (state.PreviewState)
            {
                case TextureMapGenPreviewState.Current:
                    return "Preview Status: Current";

                case TextureMapGenPreviewState.Stale:
                    return "Preview Status: Stale";

                case TextureMapGenPreviewState.Generating:
                    return "Preview Status: Generating";

                case TextureMapGenPreviewState.Error:
                    return "Preview Status: Error";

                case TextureMapGenPreviewState.NotGenerated:
                default:
                    return "Preview Status: Not Generated";
            }
        }
        private void DrawPreviewStatusSummary(TextureMapGenState state)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            TextureMapGenInputSet activeSet = state.GetActiveInputSet();

            if (activeSet == null || !activeSet.HasAnyInput())
            {
                EditorGUILayout.LabelField("Active Set", "No source textures assigned.", EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.LabelField("Active Set", activeSet.GetDisplayName(), EditorStyles.miniBoldLabel);

            string available =
                (activeSet.Albedo != null ? "Albedo " : "") +
                (activeSet.Normal != null ? "Normal " : "");

            EditorGUILayout.LabelField("Sources", string.IsNullOrEmpty(available) ? "None" : available, EditorStyles.miniLabel);

            GUILayout.Space(3);

            EditorGUILayout.LabelField("Preview Buffers", EditorStyles.miniBoldLabel);

            DrawPreviewBufferLine("Height", state.PreviewGeneratedHeight, state.PreviewState);
            DrawPreviewBufferLine("Generated Normal", state.PreviewGeneratedNormal, state.PreviewState);
            DrawPreviewBufferLine("Processed Normal", state.PreviewGeneratedProcessedNormal, state.PreviewState);
            DrawPreviewBufferLine("Smoothness", state.PreviewGeneratedSmoothness, state.PreviewState);
            DrawPreviewBufferLine("Cavity / AO", state.PreviewGeneratedCavityAO, state.PreviewState);
            DrawPreviewBufferLine("Metallic", state.PreviewGeneratedMetallic, state.PreviewState);
            DrawPreviewBufferLine("URP Lit Packed", state.PreviewGeneratedURPLitPacked, state.PreviewState);
            DrawPreviewBufferLine("HDRP Mask Map", state.PreviewGeneratedHDRPMaskMap, state.PreviewState);

            EditorGUILayout.EndVertical();
        }

        private void DrawPreviewBufferLine(
     string label,
     Texture2D texture,
     TextureMapGenPreviewState previewState)
        {
            string status;

            if (texture == null)
            {
                status = "Not generated";
            }
            else
            {
                string resolution = texture.width + "x" + texture.height;

                switch (previewState)
                {
                    case TextureMapGenPreviewState.Stale:
                        status = "Stale (" + resolution + ")";
                        break;

                    case TextureMapGenPreviewState.Generating:
                        status = "Updating previous buffer (" + resolution + ")";
                        break;

                    case TextureMapGenPreviewState.Error:
                        status = "Previous buffer available (" + resolution + ")";
                        break;

                    case TextureMapGenPreviewState.Current:
                        status = "Current (" + resolution + ")";
                        break;

                    case TextureMapGenPreviewState.NotGenerated:
                    default:
                        status = "Ready (" + resolution + ")";
                        break;
                }
            }

            EditorGUILayout.LabelField(label, status, EditorStyles.miniLabel);
        }

        private void DrawOutputSection(TextureMapGenState state, ref int step)
        {
            if (TextureMapGenGUIUtility.DrawGroupHeader(ref _showOutput, step++ + ". Evaluate & Output"))
            {
                EditorGUI.BeginChangeCheck();

                EditorGUILayout.BeginHorizontal();

                state.OutputSettings.OutputPath = EditorGUILayout.TextField(
                    new GUIContent(
                        "Save Directory",
                        "Generated maps and optional materials will be saved here. Must be inside Assets/."
                    ),
                    state.OutputSettings.OutputPath
                );

                if (GUILayout.Button("Browse", GUILayout.Width(70)))
                {
                    string newPath = TextureMapGenGUIUtility.BrowseForOutputDirectory(state.OutputSettings.OutputPath);

                    if (newPath != state.OutputSettings.OutputPath)
                    {
                        state.OutputSettings.OutputPath = newPath;
                        TextureMapGenGUIUtility.SetOutputPath(newPath);
                    }
                }

                EditorGUILayout.EndHorizontal();

                state.OutputSettings.UseInputNameAsBaseName = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Use Input Name as Base",
                        "Uses the albedo or normal texture name as the generated output base name."
                    ),
                    state.OutputSettings.UseInputNameAsBaseName
                );

                if (!state.OutputSettings.UseInputNameAsBaseName)
                {
                    state.OutputSettings.BaseName = EditorGUILayout.TextField(
                        new GUIContent("Base Name", "Base filename used for generated outputs."),
                        state.OutputSettings.BaseName
                    );
                }

                state.OutputSettings.OutputSuffix = EditorGUILayout.TextField(
                    new GUIContent("Output Suffix", "Suffix appended to generated output names."),
                    state.OutputSettings.OutputSuffix
                );

                state.OutputSettings.AppendTimestampFolder = EditorGUILayout.Toggle(
                    new GUIContent("Append Timestamp Folder", "Creates a unique timestamped folder for each generation run."),
                    state.OutputSettings.AppendTimestampFolder
                );

                state.OutputSettings.SkipExistingFiles = EditorGUILayout.Toggle(
                    new GUIContent("Skip Existing Files", "Skips outputs that already exist instead of generating a unique path."),
                    state.OutputSettings.SkipExistingFiles
                );

                GUILayout.Space(5);

                state.OutputSettings.RenderPipelineTarget =
                    (TextureMapGenRenderPipelineTarget)EditorGUILayout.EnumPopup(
                        new GUIContent(
                            "Render Pipeline Target",
                            "Controls which pipeline-specific packed maps, materials, and preview shader are preferred. URP is the default."
                        ),
                        state.OutputSettings.RenderPipelineTarget
                    );

                bool allowURP =
                    state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.URP ||
                    state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.Both;

                bool allowHDRP =
                    state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.HDRP ||
                    state.OutputSettings.RenderPipelineTarget == TextureMapGenRenderPipelineTarget.Both;

                if (!allowURP)
                {
                    state.OutputSettings.SaveUnityMetallicSmoothnessMap = false;
                    state.OutputSettings.GenerateURPLitMaterial = false;
                }

                if (!allowHDRP)
                {
                    state.OutputSettings.SaveHDRPMaskMap = false;
                    state.OutputSettings.GenerateHDRPLitMaterial = false;
                }

                GUILayout.Space(5);
                EditorGUILayout.LabelField("Texture Outputs", EditorStyles.miniBoldLabel);

                state.OutputSettings.SaveSeparateMaps = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Save Separate Maps",
                        "Saves individual generated map textures. Height output is controlled here; normal, processed normal, smoothness, cavity/AO, and metallic outputs are controlled by their generation settings above."
                    ),
                    state.OutputSettings.SaveSeparateMaps
                );

                using (new EditorGUI.DisabledScope(!state.OutputSettings.SaveSeparateMaps))
                {
                    EditorGUI.indentLevel++;

                    state.OutputSettings.SaveHeightEstimate = EditorGUILayout.Toggle(
                        new GUIContent(
                            "Save Height Estimate",
                            "Saves the grayscale height estimate used by albedo-derived normal generation. Requires an albedo / color texture."
                        ),
                        state.OutputSettings.SaveHeightEstimate
                    );

                    EditorGUI.indentLevel--;
                }

                using (new EditorGUI.DisabledScope(!allowURP))
                {
                    state.OutputSettings.SaveUnityMetallicSmoothnessMap = EditorGUILayout.Toggle(
                        new GUIContent(
                            "Save URP Lit Packed Map",
                            "Saves R = Metallic, G = AO/Occlusion, B = unused, A = Smoothness."
                        ),
                        state.OutputSettings.SaveUnityMetallicSmoothnessMap
                    );
                }

                using (new EditorGUI.DisabledScope(!allowHDRP))
                {
                    state.OutputSettings.SaveHDRPMaskMap = EditorGUILayout.Toggle(
                        new GUIContent(
                            "Save HDRP Mask Map",
                            "Saves R = Metallic, G = AO, B = Detail Mask, A = Smoothness."
                        ),
                        state.OutputSettings.SaveHDRPMaskMap
                    );
                }

                string packedMessage = _panel.GetPackedOutputValidationMessage();

                if (!string.IsNullOrWhiteSpace(packedMessage))
                {
                    EditorGUILayout.HelpBox(
                        packedMessage,
                        _panel.HasBlockingPackedOutputRequest()
                            ? MessageType.Error
                            : MessageType.Info
                    );
                }

                GUILayout.Space(5);
                EditorGUILayout.LabelField("Optional Material Creation", EditorStyles.miniBoldLabel);

                EditorGUILayout.HelpBox(
                    "Material creation is optional. This asset primarily generates textures; generated materials are only a convenience for quick testing or assignment.",
                    MessageType.None
                );

                using (new EditorGUI.DisabledScope(!allowURP))
                {
                    state.OutputSettings.GenerateURPLitMaterial = EditorGUILayout.Toggle(
                        new GUIContent(
                            "Generate URP Lit Material",
                            "Creates a URP Lit material and assigns the source albedo, normal if available, and generated URP packed map."
                        ),
                        state.OutputSettings.GenerateURPLitMaterial
                    );
                }

                using (new EditorGUI.DisabledScope(!allowHDRP))
                {
                    state.OutputSettings.GenerateHDRPLitMaterial = EditorGUILayout.Toggle(
                        new GUIContent(
                            "Generate HDRP Lit Material",
                            "Creates an HDRP Lit material and assigns the source albedo, normal if available, and generated HDRP mask map."
                        ),
                        state.OutputSettings.GenerateHDRPLitMaterial
                    );
                }

                bool showPackedFallbackDefaults =
                    state.OutputSettings.GenerateURPLitMaterial ||
                    state.OutputSettings.GenerateHDRPLitMaterial ||
                    state.OutputSettings.SaveUnityMetallicSmoothnessMap ||
                    state.OutputSettings.SaveHDRPMaskMap;

                if (showPackedFallbackDefaults)
                {
                    GUILayout.Space(5);

                    _showPackedOutputSettings = EditorGUILayout.Foldout(
                        _showPackedOutputSettings,
                        " Packed Channel Fallback Defaults",
                        true
                    );

                    if (_showPackedOutputSettings)
                    {
                        EditorGUI.indentLevel++;

                        EditorGUILayout.HelpBox(
                            "These defaults fill missing packed channels only when at least one packed channel is generated. Packed maps with only default constants are blocked.",
                            MessageType.None
                        );

                        state.OutputSettings.DefaultMetallicValue = EditorGUILayout.Slider(
                            new GUIContent("Default Metallic", "Used when no metallic mask is generated."),
                            state.OutputSettings.DefaultMetallicValue,
                            0.0f,
                            1.0f
                        );

                        state.OutputSettings.DefaultAOValue = EditorGUILayout.Slider(
                            new GUIContent("Default AO", "Used when no cavity/AO estimate is generated. 1.0 means unoccluded."),
                            state.OutputSettings.DefaultAOValue,
                            0.0f,
                            1.0f
                        );

                        state.OutputSettings.DefaultSmoothnessValue = EditorGUILayout.Slider(
                            new GUIContent("Default Smoothness", "Used when no smoothness estimate is generated."),
                            state.OutputSettings.DefaultSmoothnessValue,
                            0.0f,
                            1.0f
                        );

                        if (allowURP)
                        {
                            state.OutputSettings.URPUnusedBlueValue = EditorGUILayout.Slider(
                                new GUIContent("URP Blue Channel", "URP Lit does not use the blue channel in the packed map. Usually leave this at 0."),
                                state.OutputSettings.URPUnusedBlueValue,
                                0.0f,
                                1.0f
                            );
                        }

                        if (allowHDRP)
                        {
                            state.OutputSettings.HDRPDetailMaskValue = EditorGUILayout.Slider(
                                new GUIContent("HDRP Detail Mask", "Blue channel value for HDRP mask maps. 0.5 is a neutral default."),
                                state.OutputSettings.HDRPDetailMaskValue,
                                0.0f,
                                1.0f
                            );
                        }

                        EditorGUI.indentLevel--;
                    }
                }

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(state, "Edit Texture Map Gen Output Settings");

                    state.OutputSettings.OutputPath = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                        state.OutputSettings.OutputPath,
                        TextureMapGenGUIUtility.DefaultGeneratedPath
                    );

                    TextureMapGenGUIUtility.SetOutputPath(state.OutputSettings.OutputPath);

                    state.ResetValidationMessage();
                    EditorUtility.SetDirty(state);

                    _panel.QueuePreviewUpdateIfAutoEnabled();
                }

                if (!string.IsNullOrEmpty(state.LastValidationMessage))
                {
                    EditorGUILayout.HelpBox(state.LastValidationMessage, state.LastValidationMessageType);
                }

                GUILayout.Space(10);

                DrawActionButtons(state);
            }

            TextureMapGenGUIUtility.EndGroup();
        }
        private void DrawActionButtons(TextureMapGenState state)
        {
            if (state == null)
            {
                return;
            }

            TextureMapGenInputSet activeSet = state.GetActiveInputSet();
            bool canProcessActiveSet = activeSet != null && activeSet.HasAnyInput();
            bool hasBlockingPackedRequest = _panel.HasBlockingPackedOutputRequest();

            EditorGUILayout.BeginVertical();

            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(!canProcessActiveSet))
            {
                Color oldColor = GUI.backgroundColor;

                GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

                GUIStyle evaluateStyle = TextureMapGenGUIUtility.GetActionButtonStyle();
                evaluateStyle.fontSize = 12;

                if (GUILayout.Button(
                        new GUIContent(
                            "Evaluate Active Set",
                            "Validates only the focused texture set. This ignores the enabled/disabled queue checkboxes."
                        ),
                        evaluateStyle,
                        GUILayout.Height(40),
                        GUILayout.Width(160)))
                {
                    _panel.EvaluateCurrentSetup();
                }

                GUI.backgroundColor = oldColor;
            }

            using (new EditorGUI.DisabledScope(!canProcessActiveSet || hasBlockingPackedRequest))
            {
                Color oldColor = GUI.backgroundColor;

                GUI.backgroundColor = TextureMapGenGUIUtility.ColorGenerate;

                GUIStyle generateStyle = TextureMapGenGUIUtility.GetActionButtonStyle();
                generateStyle.fontSize = 14;

                if (GUILayout.Button(
                        new GUIContent(
                            "Generate Active Set",
                            "Generates and saves enabled outputs only for the focused texture set. This is the recommended default workflow."
                        ),
                        generateStyle,
                        GUILayout.Height(40)))
                {
                    if (_panel.ConfirmPackedOutputGeneration())
                    {
                        _panel.RunGenerationPipeline(false);
                    }
                }

                GUI.backgroundColor = oldColor;
            }

            EditorGUILayout.EndHorizontal();

            if (hasBlockingPackedRequest)
            {
                EditorGUILayout.HelpBox(
                    _panel.GetPackedOutputValidationMessage(),
                    MessageType.Error
                );
            }

            if (state.UseMultipleTextureSets)
            {
                GUILayout.Space(6);
                DrawQueueActionButtons(state);
            }

            EditorGUILayout.EndVertical();

            if (state.History != null && state.History.HasHistory)
            {
                GUILayout.Space(5);

                if (TextureMapGenGUIUtility.DrawDeleteLastGenerationButton(state.History.GeneratedAssetPaths.Count))
                {
                    _panel.DeleteLastGeneration();
                }
            }
        }
        private void DrawQueueActionButtons(TextureMapGenState state)
        {
            if (state == null)
            {
                return;
            }

            TextureMapGenInputStructure queueStructure;
            string queueMessage;

            bool queueStructureOk = state.TryGetEnabledQueueInputStructure(
                out queueStructure,
                out queueMessage
            );

            bool hasAnyEnabledSet = state.GetEnabledInputSets().Count > 0;
            bool hasBlockingPackedRequest = _panel.HasBlockingPackedOutputRequest();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Enabled Queue", EditorStyles.miniBoldLabel);

            EditorGUILayout.HelpBox(
                queueMessage,
                queueStructureOk ? MessageType.Info : MessageType.Warning
            );

            if (hasBlockingPackedRequest)
            {
                EditorGUILayout.HelpBox(
                    _panel.GetPackedOutputValidationMessage(),
                    MessageType.Error
                );
            }

            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(!hasAnyEnabledSet))
            {
                Color oldColor = GUI.backgroundColor;

                GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

                if (GUILayout.Button(
                        new GUIContent(
                            "Evaluate Enabled Sets",
                            "Validates the enabled queue. Empty enabled sets and mixed input structures will be reported as errors."
                        ),
                        TextureMapGenGUIUtility.GetActionButtonStyle(),
                        GUILayout.Height(34),
                        GUILayout.Width(170)))
                {
                    _panel.EvaluateEnabledSetQueue();
                }

                GUI.backgroundColor = oldColor;
            }

            using (new EditorGUI.DisabledScope(!queueStructureOk || hasBlockingPackedRequest))
            {
                Color oldColor = GUI.backgroundColor;

                GUI.backgroundColor = TextureMapGenGUIUtility.ColorGenerate;

                if (GUILayout.Button(
                        new GUIContent(
                            "Generate Enabled Sets",
                            "Generates enabled outputs for every enabled queued set. All enabled sets must have the same input structure."
                        ),
                        TextureMapGenGUIUtility.GetActionButtonStyle(),
                        GUILayout.Height(34)))
                {
                    if (_panel.ConfirmPackedOutputGeneration())
                    {
                        _panel.RunGenerationPipeline(true);
                    }
                }

                GUI.backgroundColor = oldColor;
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }
    }
}