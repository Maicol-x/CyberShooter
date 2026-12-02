using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public class TextureMapGenPreviewWindow : EditorWindow
    {
        private struct PreviewTab
        {
            public TextureMapGenPreviewMode Mode;
            public string Label;
            public Texture Texture;
        }
        private const float PreviewBaseSmoothness = 0.35f;
        private const float PreviewPackedSmoothnessScale = 0.55f;
        private bool _showInfoDetails = false;
        private const int MeshCube = 0;
        private const int MeshCylinder = 1;
        private const int MeshPlane = 2;

        private readonly string[] _mainViewNames =
        {
            "2D Map Inspection",
            "3D Material Inspection"
        };

        private readonly string[] _meshNames =
  {
    "Cube",
    "Cylinder",
    "Plane"
};
        private readonly string[] _tilingNames =
{
    "1x",
    "2x",
    "3x",
    "4x"
};
        private TextureMapGenPanel _panel;
        private TextureMapGenState _state;

        private bool _view3x3Tiled = false;
        private bool _previewUpdateQueued = false;

        private int _mainViewMode = 0;
        private int _selectedMeshIndex = MeshCube;
        private int _materialTiling = 1;
        private string _previewShaderName = "";

        private Vector2 _sourceTabScroll;
        private Vector2 _generatedTabScroll;

        private PreviewRenderUtility _previewUtility;
        private Material _previewMaterial;

        private Mesh _cubeMesh;
        private Mesh _cylinderMesh;
        private Mesh _twoSidedPlaneMesh;

        private Vector2 _previewRotation = new Vector2(25f, -35f);
        private Vector2 _lightRotation = new Vector2(40f, 40f);
        private float _cameraDistance = 3.4f;

        public static TextureMapGenPreviewWindow OpenWindow(TextureMapGenPanel panel, TextureMapGenState state)
        {
            TextureMapGenPreviewWindow window = GetWindow<TextureMapGenPreviewWindow>("Texture Map Gen Preview");
            window.minSize = new Vector2(540, 600);
            window.AssignState(panel, state);
            window.Show();
            return window;
        }

        private void OnEnable()
        {
            Initialize3DUtility();

            AssemblyReloadEvents.beforeAssemblyReload -= DestroyPreviewResources;
            AssemblyReloadEvents.beforeAssemblyReload += DestroyPreviewResources;
        }

        private void OnDisable()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= DestroyPreviewResources;

            _panel = null;
            _state = null;

            DestroyPreviewResources();
        }

        public void AssignState(TextureMapGenPanel panel, TextureMapGenState state)
        {
            _panel = panel;
            _state = state;

            if (_mainViewMode == 1)
            {
                BuildPreviewMaterial();
            }

            Repaint();
        }

        public void UpdatePreviewData()
        {
            BuildPreviewMaterial();
            Repaint();
        }

        private void OnGUI()
        {
            if (_state == null || _panel == null)
            {
                DrawDisconnectedMessage();
                return;
            }

            DrawHeaderRow();
            DrawInputTabRow();
            DrawGeneratedTabRow();
            DrawViewControlRow();
            DrawInfoBar();

            if (_mainViewMode == 0)
            {
                Draw2DPreviewArea();
            }
            else
            {
                Draw3DPreviewArea();
            }
        }

        private void DrawDisconnectedMessage()
        {
            Rect fullRect = GUILayoutUtility.GetRect(
                GUIContent.none,
                GUIStyle.none,
                GUILayout.ExpandHeight(true),
                GUILayout.ExpandWidth(true)
            );

            EditorGUI.LabelField(
                fullRect,
                "Preview disconnected.\nPlease interact with the Texture Map Gen main window to reconnect.",
                EditorStyles.centeredGreyMiniLabel
            );
        }

        private void DrawHeaderRow()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(38));

            EditorGUI.BeginChangeCheck();

            int newViewMode = GUILayout.Toolbar(
                _mainViewMode,
                _mainViewNames,
                EditorStyles.toolbarButton,
                GUILayout.Width(250),
                GUILayout.Height(24)
            );

            if (EditorGUI.EndChangeCheck())
            {
                _mainViewMode = Mathf.Clamp(newViewMode, 0, _mainViewNames.Length - 1);

                if (_mainViewMode == 1)
                {
                    BuildPreviewMaterial();
                }

                Repaint();
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUI.DisabledScope(!_panel.CanGenerateUnifiedPreview() || _previewUpdateQueued))
            {
                Color oldColor = GUI.backgroundColor;
                GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

                GUIStyle updateStyle = GetPreviewToolbarActionButtonStyle();

                string buttonText = _previewUpdateQueued ? "Updating..." : "Update Preview";

                if (GUILayout.Button(
                        new GUIContent(
                            buttonText,
                            "Regenerates all relevant preview maps from the active texture set."
                        ),
                        updateStyle,
                        GUILayout.Width(158),
                        GUILayout.Height(28)))
                {
                    QueuePreviewUpdateFromWindow();
                }

                GUI.backgroundColor = oldColor;
            }

            if (GUILayout.Button(
                    new GUIContent("Reset View", "Resets preview display, camera, and tiling options."),
                    EditorStyles.toolbarButton,
                    GUILayout.Width(86),
                    GUILayout.Height(24)))
            {
                ResetView();
            }

            EditorGUILayout.EndHorizontal();
        }
        private GUIStyle GetPreviewToolbarActionButtonStyle()
        {
            GUIStyle style = new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 3, 3)
            };

            if (EditorGUIUtility.isProSkin)
            {
                style.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
                style.hover.textColor = Color.white;
                style.active.textColor = Color.white;
                style.focused.textColor = Color.white;
            }
            else
            {
                style.normal.textColor = new Color(0.1f, 0.1f, 0.1f);
                style.hover.textColor = Color.black;
                style.active.textColor = Color.black;
                style.focused.textColor = Color.black;
            }

            return style;
        }
        private void DrawInputTabRow()
        {
            List<PreviewTab> sourceTabs = BuildSourceTabs();

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(26));

            GUILayout.Label("Inputs", EditorStyles.miniBoldLabel, GUILayout.Width(58));

            _sourceTabScroll = GUILayout.BeginScrollView(
                _sourceTabScroll,
                GUIStyle.none,
                GUIStyle.none,
                GUILayout.Height(24)
            );

            EditorGUILayout.BeginHorizontal();

            if (sourceTabs.Count == 0)
            {
                GUILayout.Label("No source textures assigned", EditorStyles.miniLabel);
            }
            else
            {
                DrawTabButtons(sourceTabs);
            }

            EditorGUILayout.EndHorizontal();
            GUILayout.EndScrollView();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawGeneratedTabRow()
        {
            List<PreviewTab> generatedTabs = BuildGeneratedTabs();

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(26));

            GUILayout.Label("Generated", EditorStyles.miniBoldLabel, GUILayout.Width(68));

            _generatedTabScroll = GUILayout.BeginScrollView(
                _generatedTabScroll,
                GUIStyle.none,
                GUIStyle.none,
                GUILayout.Height(24)
            );

            EditorGUILayout.BeginHorizontal();

            if (generatedTabs.Count == 0)
            {
                GUILayout.Label("No generated preview buffers yet", EditorStyles.miniLabel);
            }
            else
            {
                DrawTabButtons(generatedTabs);
            }

            EditorGUILayout.EndHorizontal();
            GUILayout.EndScrollView();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawViewControlRow()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(28));

            if (_mainViewMode == 0)
            {
                _view3x3Tiled = GUILayout.Toggle(
                    _view3x3Tiled,
                    new GUIContent("View 3x3 Tile", "Draws the selected texture as a 3x3 repeated grid."),
                    EditorStyles.toolbarButton,
                    GUILayout.Width(110)
                );

                GUILayout.Label(
                    "2D map inspection shows the full selected texture by default.",
                    EditorStyles.miniLabel
                );
            }
            else
            {
                GUILayout.Label("Model", EditorStyles.miniLabel, GUILayout.Width(40));

                EditorGUI.BeginChangeCheck();

                int newMeshIndex = GUILayout.Toolbar(
                    _selectedMeshIndex,
                    _meshNames,
                    EditorStyles.toolbarButton,
                    GUILayout.Width(230)
                );

                if (EditorGUI.EndChangeCheck())
                {
                    _selectedMeshIndex = Mathf.Clamp(newMeshIndex, 0, _meshNames.Length - 1);

                    if (_selectedMeshIndex == MeshPlane)
                    {
                        _previewRotation = Vector2.zero;
                        _cameraDistance = 4.3f;
                    }
                    else
                    {
                        _previewRotation = new Vector2(25f, -35f);
                        _cameraDistance = 3.4f;
                    }

                    BuildPreviewMaterial();
                    Repaint();
                }

                GUILayout.Space(8);
                GUILayout.Label("Tiling", EditorStyles.miniLabel, GUILayout.Width(42));

                EditorGUI.BeginChangeCheck();

                int selectedTilingIndex = Mathf.Clamp(_materialTiling - 1, 0, _tilingNames.Length - 1);

                selectedTilingIndex = GUILayout.Toolbar(
                    selectedTilingIndex,
                    _tilingNames,
                    EditorStyles.toolbarButton,
                    GUILayout.Width(150)
                );

                if (EditorGUI.EndChangeCheck())
                {
                    _materialTiling = Mathf.Clamp(selectedTilingIndex + 1, 1, 4);
                    BuildPreviewMaterial();
                    Repaint();
                }

                GUILayout.Label(
                    "3D material preview defaults to 1x tiling.",
                    EditorStyles.miniLabel
                );
            }

            GUILayout.FlexibleSpace();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawTabButtons(List<PreviewTab> tabs)
        {
            if (tabs == null)
            {
                return;
            }

            for (int i = 0; i < tabs.Count; i++)
            {
                PreviewTab tab = tabs[i];
                bool selected = _state.PreviewMode == tab.Mode;

                float width = Mathf.Clamp(EditorStyles.toolbarButton.CalcSize(new GUIContent(tab.Label)).x + 18f, 70f, 150f);

                EditorGUI.BeginChangeCheck();

                bool newSelected = GUILayout.Toggle(
                    selected,
                    new GUIContent(tab.Label),
                    EditorStyles.toolbarButton,
                    GUILayout.Width(width)
                );

                if (EditorGUI.EndChangeCheck() && newSelected && !selected)
                {
                    Undo.RecordObject(_state, "Change Texture Map Gen Preview Tab");
                    _state.PreviewMode = tab.Mode;
                    EditorUtility.SetDirty(_state);
                    Repaint();
                }
            }
        }

        private void DrawInfoBar()
        {
            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();

            _showInfoDetails = EditorGUILayout.Foldout(
                _showInfoDetails,
                "Info",
                true,
                EditorStyles.foldout
            );

            GUILayout.Label(
                GetCompactInfoBarText(activeSet),
                EditorStyles.miniLabel
            );

            GUILayout.FlexibleSpace();

            EditorGUILayout.EndHorizontal();

            if (_showInfoDetails)
            {
                GUILayout.Space(2);

                if (activeSet == null || !activeSet.HasAnyInput())
                {
                    EditorGUILayout.LabelField(
                        "No active texture set. Assign an albedo and/or normal texture in the main window.",
                        EditorStyles.wordWrappedMiniLabel
                    );
                }
                else
                {
                    EditorGUILayout.LabelField(
                        "Active Set: " + activeSet.GetDisplayName(),
                        EditorStyles.miniBoldLabel
                    );

                    EditorGUILayout.LabelField(
                        "Preview textures are temporary editor-memory data. Use Generate Active Set in the main window to save real assets.",
                        EditorStyles.wordWrappedMiniLabel
                    );
                }

                if (_state != null && !string.IsNullOrWhiteSpace(_state.PreviewStatusMessage))
                {
                    GUILayout.Space(2);

                    EditorGUILayout.LabelField(
                        GetPreviewStateShortLabel() + ": " + _state.PreviewStatusMessage,
                        EditorStyles.wordWrappedMiniLabel
                    );
                }
            }

            if (!string.IsNullOrEmpty(_state.LastValidationMessage) &&
                _state.LastValidationMessageType == MessageType.Error)
            {
                GUILayout.Space(3);
                EditorGUILayout.HelpBox(_state.LastValidationMessage, MessageType.Error);
            }

            EditorGUILayout.EndVertical();
        }

        private string GetCompactInfoBarText(TextureMapGenInputSet activeSet)
        {
            string activeName =
                activeSet != null && activeSet.HasAnyInput()
                    ? activeSet.GetDisplayName()
                    : "No active set";

            return activeName + "  |  " + GetPreviewStateShortLabel();
        }

        private string GetPreviewStateShortLabel()
        {
            if (_state == null)
            {
                return "Preview";
            }

            switch (_state.PreviewState)
            {
                case TextureMapGenPreviewState.Current:
                    return "Current";

                case TextureMapGenPreviewState.Stale:
                    return "Stale";

                case TextureMapGenPreviewState.Generating:
                    return "Generating";

                case TextureMapGenPreviewState.Error:
                    return "Error";

                case TextureMapGenPreviewState.NotGenerated:
                default:
                    return "No Preview";
            }
        }
        
     
        private void Draw2DPreviewArea()
        {
            Texture selectedTexture = GetSelectedTexture();
            string selectedLabel = GetSelectedLabel();

            Rect previewRect = GUILayoutUtility.GetRect(
                GUIContent.none,
                GUIStyle.none,
                GUILayout.ExpandHeight(true),
                GUILayout.ExpandWidth(true)
            );

            if (selectedTexture == null)
            {
                string message;

                if (_state != null && _state.PreviewState == TextureMapGenPreviewState.Stale)
                {
                    message = "No generated preview texture is available for the selected tab.\nPreview is stale. Click Update Preview.";
                }
                else if (_state != null && _state.PreviewState == TextureMapGenPreviewState.Error)
                {
                    message = "No preview texture available.\nPreview generation failed. Check the main window or Console.";
                }
                else
                {
                    message = "No preview texture available.\nClick Update Preview here or in the main window.";
                }

                EditorGUI.LabelField(
                    previewRect,
                    message,
                    EditorStyles.centeredGreyMiniLabel
                );

                return;
            }

            if (_view3x3Tiled)
            {
                DrawManualTiledTexture(previewRect, selectedTexture, 3);
            }
            else
            {
                Rect drawRect = GetAspectFitRect(
                    previewRect,
                    selectedTexture.width,
                    selectedTexture.height
                );

                EditorGUI.DrawPreviewTexture(
                    drawRect,
                    selectedTexture,
                    null,
                    ScaleMode.ScaleToFit
                );
            }

            DrawOverlayLabel(previewRect, selectedTexture, selectedLabel);
        }

        private void Draw3DPreviewArea()
        {
            Rect previewRect = GUILayoutUtility.GetRect(
                GUIContent.none,
                GUIStyle.none,
                GUILayout.ExpandHeight(true),
                GUILayout.ExpandWidth(true)
            );

            if (_previewUtility == null)
            {
                Initialize3DUtility();
            }

            if (_previewMaterial == null)
            {
                BuildPreviewMaterial();
            }

            if (_previewUtility == null || _previewMaterial == null)
            {
                EditorGUI.LabelField(
                    previewRect,
                    "Could not initialize material preview.\nA supported URP/HDRP preview shader was not found.",
                    EditorStyles.centeredGreyMiniLabel
                );

                return;
            }

            Mesh mesh = GetSelectedMesh();

            if (mesh == null)
            {
                EditorGUI.LabelField(
                    previewRect,
                    "Preview mesh was not available.",
                    EditorStyles.centeredGreyMiniLabel
                );

                return;
            }

            Handle3DInput(previewRect);
            BuildPreviewMaterial();

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            _previewUtility.BeginPreview(previewRect, GUIStyle.none);

            _previewUtility.camera.transform.position = -Vector3.forward * _cameraDistance;
            _previewUtility.camera.transform.rotation = Quaternion.identity;

            _previewUtility.lights[0].transform.rotation = Quaternion.Euler(_lightRotation.x, _lightRotation.y, 0f);
            _previewUtility.lights[1].transform.rotation = Quaternion.Euler(340f, 220f, 0f);

            Quaternion rotation = Quaternion.Euler(_previewRotation.y, 0f, 0f) *
                                  Quaternion.Euler(0f, _previewRotation.x, 0f);

            Vector3 scale = _selectedMeshIndex == MeshPlane
                ? new Vector3(2.7f, 2.7f, 2.7f)
                : Vector3.one;

            Matrix4x4 matrix = Matrix4x4.TRS(Vector3.zero, rotation, scale);

            _previewUtility.DrawMesh(mesh, matrix, _previewMaterial, 0);
            _previewUtility.camera.Render();

            Texture result = _previewUtility.EndPreview();
            GUI.DrawTexture(previewRect, result, ScaleMode.StretchToFill, false);

            GUIStyle labelStyle = new GUIStyle(EditorStyles.whiteMiniLabel)
            {
                normal =
        {
            textColor = new Color(0.85f, 0.85f, 0.85f, 1.0f)
        }
            };

            string label =
                "Left Drag: Rotate Object  |  Right Drag: Rotate Light  |  Scroll: Zoom  |  Tiling: " +
                Mathf.Clamp(_materialTiling, 1, 4) + "x";

            GUI.Label(
                new Rect(previewRect.x + 8, previewRect.y + 8, previewRect.width - 16, 20),
                label,
                labelStyle
            );
        }

        private void Handle3DInput(Rect previewRect)
        {
            int controlID = GUIUtility.GetControlID("TextureMapGen3DPreview".GetHashCode(), FocusType.Passive, previewRect);
            Event evt = Event.current;

            switch (evt.GetTypeForControl(controlID))
            {
                case EventType.MouseDown:
                    if (previewRect.Contains(evt.mousePosition))
                    {
                        GUIUtility.hotControl = controlID;
                        evt.Use();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlID)
                    {
                        GUIUtility.hotControl = 0;
                        evt.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == controlID)
                    {
                        if (evt.button == 1)
                        {
                            _lightRotation.y -= evt.delta.x * 0.5f;
                            _lightRotation.x -= evt.delta.y * 0.5f;
                        }
                        else
                        {
                            _previewRotation.x -= evt.delta.x * 0.5f;
                            _previewRotation.y -= evt.delta.y * 0.5f;
                        }

                        evt.Use();
                        Repaint();
                    }
                    break;

                case EventType.ScrollWheel:
                    if (previewRect.Contains(evt.mousePosition))
                    {
                        _cameraDistance += evt.delta.y * 0.06f;
                        _cameraDistance = Mathf.Clamp(_cameraDistance, 1.0f, 12.0f);
                        evt.Use();
                        Repaint();
                    }
                    break;
            }
        }

        private List<PreviewTab> BuildSourceTabs()
        {
            List<PreviewTab> tabs = new List<PreviewTab>();
            TextureMapGenInputSet activeSet = _state != null ? _state.GetActiveInputSet() : null;

            if (activeSet != null && activeSet.Albedo != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.SourceAlbedo,
                    Label = "Albedo",
                    Texture = activeSet.Albedo
                });
            }

            if (activeSet != null && activeSet.Normal != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.SourceNormal,
                    Label = "Source Normal",
                    Texture = activeSet.Normal
                });
            }

            return tabs;
        }

        private List<PreviewTab> BuildGeneratedTabs()
        {
            List<PreviewTab> tabs = new List<PreviewTab>();

            if (_state != null && _state.PreviewGeneratedHeight != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.Height,
                    Label = "Height",
                    Texture = _state.PreviewGeneratedHeight
                });
            }

            if (_state != null && _state.PreviewGeneratedNormal != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.GeneratedNormal,
                    Label = "Normal",
                    Texture = _state.PreviewGeneratedNormal
                });
            }

            if (_state != null && _state.PreviewGeneratedProcessedNormal != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.ProcessedNormal,
                    Label = "Processed Normal",
                    Texture = _state.PreviewGeneratedProcessedNormal
                });
            }

            if (_state != null && _state.PreviewGeneratedSmoothness != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.Smoothness,
                    Label = "Smoothness",
                    Texture = _state.PreviewGeneratedSmoothness
                });
            }

            if (_state != null && _state.PreviewGeneratedCavityAO != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.CavityAO,
                    Label = "Cavity/AO",
                    Texture = _state.PreviewGeneratedCavityAO
                });
            }

            if (_state != null && _state.PreviewGeneratedMetallic != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.Metallic,
                    Label = "Metallic",
                    Texture = _state.PreviewGeneratedMetallic
                });
            }

            if (_state != null && _state.PreviewGeneratedURPLitPacked != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.URPLitPacked,
                    Label = "URP Packed",
                    Texture = _state.PreviewGeneratedURPLitPacked
                });
            }

            if (_state != null && _state.PreviewGeneratedHDRPMaskMap != null)
            {
                tabs.Add(new PreviewTab
                {
                    Mode = TextureMapGenPreviewMode.HDRPMaskMap,
                    Label = "HDRP Mask",
                    Texture = _state.PreviewGeneratedHDRPMaskMap
                });
            }

            return tabs;
        }

        private List<PreviewTab> BuildAvailableTabs()
        {
            List<PreviewTab> tabs = new List<PreviewTab>();
            tabs.AddRange(BuildSourceTabs());
            tabs.AddRange(BuildGeneratedTabs());
            return tabs;
        }

        private Texture GetSelectedTexture()
        {
            List<PreviewTab> tabs = BuildAvailableTabs();

            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].Mode == _state.PreviewMode)
                {
                    return tabs[i].Texture;
                }
            }

            return tabs.Count > 0 ? tabs[0].Texture : null;
        }

        private string GetSelectedLabel()
        {
            List<PreviewTab> tabs = BuildAvailableTabs();

            for (int i = 0; i < tabs.Count; i++)
            {
                if (tabs[i].Mode == _state.PreviewMode)
                {
                    return tabs[i].Label;
                }
            }

            return tabs.Count > 0 ? tabs[0].Label : "";
        }

        private void QueuePreviewUpdateFromWindow()
        {
            if (_panel == null || _previewUpdateQueued)
            {
                return;
            }

            _previewUpdateQueued = true;
            Repaint();

            EditorApplication.delayCall += () =>
            {
                if (this == null)
                {
                    return;
                }

                _previewUpdateQueued = false;

                if (_panel != null)
                {
                    _panel.GenerateUnifiedPreview();
                }

                BuildPreviewMaterial();
                Repaint();
            };
        }

        private void ResetView()
        {
            _view3x3Tiled = false;
            _materialTiling = 1;

            _previewRotation = _selectedMeshIndex == MeshPlane
                ? Vector2.zero
                : new Vector2(25f, -35f);

            _lightRotation = new Vector2(40f, 40f);

            _cameraDistance = _selectedMeshIndex == MeshPlane
                ? 4.3f
                : 3.4f;

            BuildPreviewMaterial();
            Repaint();
        }

        private void Initialize3DUtility()
        {
            if (_previewUtility == null)
            {
                _previewUtility = new PreviewRenderUtility();
                _previewUtility.camera.fieldOfView = 30f;
                _previewUtility.camera.nearClipPlane = 0.01f;
                _previewUtility.camera.farClipPlane = 1000f;

                _previewUtility.ambientColor = new Color(0.55f, 0.55f, 0.55f, 0f);

                _previewUtility.lights[0].intensity = 1.1f;
                _previewUtility.lights[0].transform.rotation = Quaternion.Euler(40f, 40f, 0f);

                _previewUtility.lights[1].intensity = 0.65f;
                _previewUtility.lights[1].transform.rotation = Quaternion.Euler(340f, 220f, 0f);
            }

            if (_cubeMesh == null)
            {
                _cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            }

            if (_cylinderMesh == null)
            {
                _cylinderMesh = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            }

            if (_twoSidedPlaneMesh == null)
            {
                _twoSidedPlaneMesh = CreateTwoSidedPlaneMesh();
            }
        }

        private void DestroyPreviewResources()
        {
            if (_previewUtility != null)
            {
                _previewUtility.Cleanup();
                _previewUtility = null;
            }

            if (_previewMaterial != null)
            {
                DestroyImmediate(_previewMaterial);
                _previewMaterial = null;
            }

            if (_twoSidedPlaneMesh != null)
            {
                DestroyImmediate(_twoSidedPlaneMesh);
                _twoSidedPlaneMesh = null;
            }

            _cubeMesh = null;
            _cylinderMesh = null;
        }

        private Mesh GetSelectedMesh()
        {
            switch (_selectedMeshIndex)
            {
                case MeshCube:
                    return _cubeMesh;

                case MeshCylinder:
                    return _cylinderMesh;

                case MeshPlane:
                    return _twoSidedPlaneMesh;

                default:
                    return _cubeMesh;
            }
        }

        private Mesh CreateTwoSidedPlaneMesh()
        {
            Mesh mesh = new Mesh
            {
                name = "TextureMapGen_TwoSidedPreviewPlane",
                hideFlags = HideFlags.HideAndDontSave
            };

            Vector3[] vertices =
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),

                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };

            Vector2[] uvs =
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),

                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };

            Vector3[] normals =
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back,

                Vector3.forward,
                Vector3.forward,
                Vector3.forward,
                Vector3.forward
            };

            int[] triangles =
            {
                0, 2, 1,
                2, 3, 1,

                4, 5, 6,
                6, 5, 7
            };

            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();

            return mesh;
        }

        private void BuildPreviewMaterial()
        {
            if (_state == null)
            {
                return;
            }

            Shader shader = ResolvePreviewShader(out string resolvedShaderName);

            if (shader == null)
            {
                return;
            }

            if (_previewMaterial == null || _previewMaterial.shader != shader)
            {
                if (_previewMaterial != null)
                {
                    DestroyImmediate(_previewMaterial);
                    _previewMaterial = null;
                }

                _previewMaterial = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    name = "TextureMapGen_PreviewMaterial"
                };

                _previewShaderName = resolvedShaderName;
            }

            ResetPreviewMaterial();

            TextureMapGenInputSet activeSet = _state.GetActiveInputSet();

            Texture albedo = activeSet != null ? activeSet.Albedo : null;

            Texture normal =
                _state.PreviewGeneratedProcessedNormal != null ? _state.PreviewGeneratedProcessedNormal :
                _state.PreviewGeneratedNormal != null ? _state.PreviewGeneratedNormal :
                activeSet != null ? activeSet.Normal : null;

            Texture urpPacked = _state.PreviewGeneratedURPLitPacked;
            Texture hdrpMask = _state.PreviewGeneratedHDRPMaskMap;

            bool useHDRPWorkflow =
                _previewMaterial.shader != null &&
                _previewMaterial.shader.name.IndexOf("HDRP", System.StringComparison.OrdinalIgnoreCase) >= 0;

            AssignAlbedoTexture(albedo);
            AssignNormalTexture(normal);
            AssignPackedTexture(urpPacked, hdrpMask, useHDRPWorkflow);
            ApplyMaterialTiling();
        }
        private Shader ResolvePreviewShader(out string resolvedShaderName)
        {
            resolvedShaderName = "";

            TextureMapGenRenderPipelineTarget target =
                _state != null && _state.OutputSettings != null
                    ? _state.OutputSettings.RenderPipelineTarget
                    : TextureMapGenRenderPipelineTarget.URP;

            Shader shader = null;

            if (target == TextureMapGenRenderPipelineTarget.HDRP)
            {
                shader = Shader.Find("HDRP/Lit");

                if (shader != null)
                {
                    resolvedShaderName = "HDRP/Lit";
                    return shader;
                }
            }
            else
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");

                if (shader != null)
                {
                    resolvedShaderName = "Universal Render Pipeline/Lit";
                    return shader;
                }

                if (target == TextureMapGenRenderPipelineTarget.Both)
                {
                    shader = Shader.Find("HDRP/Lit");

                    if (shader != null)
                    {
                        resolvedShaderName = "HDRP/Lit";
                        return shader;
                    }
                }
            }

            shader = Shader.Find("Standard");

            if (shader != null)
            {
                resolvedShaderName = "Standard";
                return shader;
            }

            resolvedShaderName = "";
            return null;
        }
        private void ResetPreviewMaterial()
        {
            if (_previewMaterial == null)
            {
                return;
            }

            _previewMaterial.DisableKeyword("_NORMALMAP");
            _previewMaterial.DisableKeyword("_METALLICGLOSSMAP");
            _previewMaterial.DisableKeyword("_METALLICSPECGLOSSMAP");
            _previewMaterial.DisableKeyword("_OCCLUSIONMAP");
            _previewMaterial.DisableKeyword("_MASKMAP");

            ClearTexture("_MainTex");
            ClearTexture("_BaseMap");
            ClearTexture("_BaseColorMap");
            ClearTexture("_BumpMap");
            ClearTexture("_NormalMap");
            ClearTexture("_MetallicGlossMap");
            ClearTexture("_OcclusionMap");
            ClearTexture("_MaskMap");

            SetColorIfExists("_Color", Color.white);
            SetColorIfExists("_BaseColor", Color.white);

            SetFloatIfExists("_Metallic", 0f);
            SetFloatIfExists("_Smoothness", PreviewBaseSmoothness);
            SetFloatIfExists("_Glossiness", PreviewBaseSmoothness);
            SetFloatIfExists("_GlossMapScale", PreviewPackedSmoothnessScale);
            SetFloatIfExists("_BumpScale", 1f);
            SetFloatIfExists("_NormalScale", 1f);
            SetFloatIfExists("_OcclusionStrength", 1f);
            SetFloatIfExists("_SmoothnessTextureChannel", 0f);
        }

        private void AssignAlbedoTexture(Texture texture)
        {
            if (_previewMaterial == null || texture == null)
            {
                return;
            }

            SetTextureIfExists("_MainTex", texture);
            SetTextureIfExists("_BaseMap", texture);
            SetTextureIfExists("_BaseColorMap", texture);
        }

        private void AssignNormalTexture(Texture texture)
        {
            if (_previewMaterial == null || texture == null)
            {
                return;
            }

            SetTextureIfExists("_BumpMap", texture);
            SetTextureIfExists("_NormalMap", texture);

            SetFloatIfExists("_BumpScale", 1f);
            SetFloatIfExists("_NormalScale", 1f);

            _previewMaterial.EnableKeyword("_NORMALMAP");
        }

        private void AssignPackedTexture(Texture urpPacked, Texture hdrpMask, bool useHDRPWorkflow)
        {
            if (_previewMaterial == null)
            {
                return;
            }

            if (useHDRPWorkflow)
            {
                Texture maskMap = hdrpMask != null ? hdrpMask : urpPacked;

                if (maskMap == null)
                {
                    return;
                }

                SetTextureIfExists("_MaskMap", maskMap);

                SetFloatIfExists("_Metallic", 1f);
                SetFloatIfExists("_Smoothness", PreviewPackedSmoothnessScale);
                SetFloatIfExists("_MetallicRemapMin", 0f);
                SetFloatIfExists("_MetallicRemapMax", 1f);
                SetFloatIfExists("_AORemapMin", 0f);
                SetFloatIfExists("_AORemapMax", 1f);
                SetFloatIfExists("_SmoothnessRemapMin", 0f);
                SetFloatIfExists("_SmoothnessRemapMax", PreviewPackedSmoothnessScale);

                _previewMaterial.EnableKeyword("_MASKMAP");
                return;
            }

            Texture packedMap = urpPacked != null ? urpPacked : hdrpMask;

            if (packedMap == null)
            {
                return;
            }

            SetTextureIfExists("_MetallicGlossMap", packedMap);
            SetTextureIfExists("_OcclusionMap", packedMap);

            SetFloatIfExists("_Metallic", 1f);
            SetFloatIfExists("_Smoothness", PreviewPackedSmoothnessScale);
            SetFloatIfExists("_Glossiness", PreviewPackedSmoothnessScale);
            SetFloatIfExists("_GlossMapScale", PreviewPackedSmoothnessScale);
            SetFloatIfExists("_OcclusionStrength", 1f);
            SetFloatIfExists("_SmoothnessTextureChannel", 0f);

            _previewMaterial.EnableKeyword("_METALLICGLOSSMAP");
            _previewMaterial.EnableKeyword("_METALLICSPECGLOSSMAP");
            _previewMaterial.EnableKeyword("_OCCLUSIONMAP");
        }

        private void ApplyMaterialTiling()
{
    if (_previewMaterial == null)
    {
        return;
    }

    int tilingCount = Mathf.Clamp(_materialTiling, 1, 4);
    Vector2 tiling = new Vector2(tilingCount, tilingCount);

    string[] textureProperties =
    {
        "_MainTex",
        "_BaseMap",
        "_BaseColorMap",
        "_BumpMap",
        "_NormalMap",
        "_MetallicGlossMap",
        "_OcclusionMap",
        "_MaskMap"
    };

    for (int i = 0; i < textureProperties.Length; i++)
    {
        string property = textureProperties[i];

        if (_previewMaterial.HasProperty(property))
        {
            _previewMaterial.SetTextureScale(property, tiling);
            _previewMaterial.SetTextureOffset(property, Vector2.zero);
        }
    }
}

        private void ClearTexture(string propertyName)
        {
            if (_previewMaterial != null && _previewMaterial.HasProperty(propertyName))
            {
                _previewMaterial.SetTexture(propertyName, null);
            }
        }

        private void SetTextureIfExists(string propertyName, Texture texture)
        {
            if (_previewMaterial != null && _previewMaterial.HasProperty(propertyName))
            {
                _previewMaterial.SetTexture(propertyName, texture);
            }
        }

        private void SetFloatIfExists(string propertyName, float value)
        {
            if (_previewMaterial != null && _previewMaterial.HasProperty(propertyName))
            {
                _previewMaterial.SetFloat(propertyName, value);
            }
        }

        private void SetColorIfExists(string propertyName, Color value)
        {
            if (_previewMaterial != null && _previewMaterial.HasProperty(propertyName))
            {
                _previewMaterial.SetColor(propertyName, value);
            }
        }

        private void DrawManualTiledTexture(Rect previewRect, Texture texture, int repeats)
        {
            if (texture == null)
            {
                return;
            }

            repeats = Mathf.Max(1, repeats);

            Rect drawRect = GetAspectFitRect(previewRect, texture.width, texture.height);

            float cellWidth = drawRect.width / repeats;
            float cellHeight = drawRect.height / repeats;

            for (int y = 0; y < repeats; y++)
            {
                for (int x = 0; x < repeats; x++)
                {
                    Rect cellRect = new Rect(
                        drawRect.x + x * cellWidth,
                        drawRect.y + y * cellHeight,
                        cellWidth,
                        cellHeight
                    );

                    EditorGUI.DrawPreviewTexture(
                        cellRect,
                        texture,
                        null,
                        ScaleMode.StretchToFill
                    );
                }
            }
        }

        private Rect GetAspectFitRect(Rect container, int textureWidth, int textureHeight)
        {
            float texAspect = (float)Mathf.Max(1, textureWidth) / Mathf.Max(1, textureHeight);
            float rectAspect = container.width / Mathf.Max(1f, container.height);

            Rect drawRect = container;

            if (texAspect > rectAspect)
            {
                float height = container.width / texAspect;
                drawRect.y += (container.height - height) * 0.5f;
                drawRect.height = height;
            }
            else
            {
                float width = container.height * texAspect;
                drawRect.x += (container.width - width) * 0.5f;
                drawRect.width = width;
            }

            return drawRect;
        }

        private void DrawOverlayLabel(Rect previewRect, Texture texture, string label)
        {
            if (texture == null)
            {
                return;
            }

            string overlay = string.IsNullOrEmpty(label)
                ? texture.width + "x" + texture.height
                : label + "  " + texture.width + "x" + texture.height;

            GUIStyle labelStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            labelStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f, 0.85f);

            Vector2 size = labelStyle.CalcSize(new GUIContent(overlay));

            float width = Mathf.Min(size.x + 10f, previewRect.width - 12f);

            Rect backgroundRect = new Rect(
                previewRect.x + 6f,
                previewRect.yMax - 20f,
                width,
                16f
            );

            EditorGUI.DrawRect(
                backgroundRect,
                new Color(0f, 0f, 0f, 0.35f)
            );

            Rect labelRect = new Rect(
                backgroundRect.x + 5f,
                backgroundRect.y,
                backgroundRect.width - 8f,
                backgroundRect.height
            );

            GUI.Label(labelRect, overlay, labelStyle);
        }
    }
}