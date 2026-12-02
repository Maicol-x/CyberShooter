using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Veridian.TextureMapGen.Editor
{
    public class TextureMapGenMainWindow : EditorWindow
    {
        private TextureMapGenPanel _mainPanel;

        [MenuItem("Tools/Veridian/TextureMapGen/Main Window", false, 10)]
        public static void ShowWindow()
        {
            OpenWindow();
        }

        public static TextureMapGenMainWindow OpenWindow()
        {
            TextureMapGenMainWindow window = GetWindow<TextureMapGenMainWindow>("Texture Map Gen");
            window.minSize = new Vector2(560, 720);
            window.EnsureMainPanelInitialized();
            window.Show();
            window.Focus();
            return window;
        }
        public void InjectAlbedoTextures(IEnumerable<Texture2D> textures)
        {
            InjectAlbedoTextures(textures, false);
        }

        public void InjectAlbedoTextures(IEnumerable<Texture2D> textures, bool useMultipleTextureSets)
        {
            EnsureMainPanelInitialized();

            if (_mainPanel == null || _mainPanel.State == null || textures == null)
            {
                return;
            }

            List<Texture2D> validTextures = textures
                .Where(t => t != null)
                .Distinct()
                .ToList();

            if (validTextures.Count == 0)
            {
                return;
            }

            if (useMultipleTextureSets)
            {
                Undo.RecordObject(_mainPanel.State, "Enable Texture Map Gen Multi Set Demo Injection");
                _mainPanel.State.UseMultipleTextureSets = true;
                EditorUtility.SetDirty(_mainPanel.State);
            }

            _mainPanel.InjectAlbedoTextures(validTextures);
            Repaint();
        }


        public void ApplyDemoRecommendedSettings(Color metallicTargetColor, bool openPreviewWindow)
        {
            EnsureMainPanelInitialized();

            if (_mainPanel == null || _mainPanel.State == null)
            {
                return;
            }

            TextureMapGenState state = _mainPanel.State;
            state.Initialize();

            Undo.RecordObject(state, "Apply Texture Map Gen Demo Settings");

            state.NormalSettings.GenerateNormal = true;
            state.NormalSettings.HeightExtractionMode = TextureMapGenHeightExtractionMode.HybridLuminanceColorEdges;
            state.NormalSettings.Strength = 10.0f;
            state.NormalSettings.SmoothRadius = 4.0f;
            state.NormalSettings.DetailContrast = 3.0f;
            state.NormalSettings.FineDetailStrength = 1.25f;
            state.NormalSettings.FineDetailRadius = 1.0f;
            state.NormalSettings.ColorEdgeInfluence = 1.5f;
            state.NormalSettings.ColorEdgeRadius = 1;
            state.NormalSettings.TreatColorEdgesAsGrooves = true;
            state.NormalSettings.InvertHeight = false;
            state.NormalSettings.FlipGreenChannel = false;
            state.NormalSettings.NormalizeOutput = true;
            state.OutputSettings.SaveHeightEstimate = true;
            state.SmoothnessSettings.GenerateSmoothness = true;
            state.SmoothnessSettings.Source = TextureMapGenSmoothnessSource.AlbedoLuminance;
            state.SmoothnessSettings.BrighterIsSmoother = true;
            state.SmoothnessSettings.MinimumSmoothness = 0.18f;
            state.SmoothnessSettings.MaximumSmoothness = 0.60f;
         
            state.SmoothnessSettings.Contrast = 1.3f;
            state.SmoothnessSettings.BlurRadius = 1.0f;
            state.SmoothnessSettings.ReduceSmoothnessInCavities = true;
            state.SmoothnessSettings.BoostSmoothnessOnMetallicMask = true;
            state.SmoothnessSettings.MetallicSmoothnessBoost = 0.12f;

            state.CavityAOSettings.GenerateCavityAO = true;
            state.CavityAOSettings.PreferNormalInputWhenAvailable = true;
            state.CavityAOSettings.Strength = 1.35f;
            state.CavityAOSettings.Radius = 8.0f;
            state.CavityAOSettings.Bias = 0.1f;
            state.CavityAOSettings.Contrast = 1.0f;
            state.CavityAOSettings.BlurRadius = 1.0f;
            state.CavityAOSettings.KeepMostlyWhite = true;
            state.CavityAOSettings.RemoveBroadLighting = true;
            state.CavityAOSettings.DarkestOutput = 0.25f;
            state.CavityAOSettings.LightestOutput = 1.0f;

            state.MetallicMaskSettings.GenerateMetallic = true;
            state.MetallicMaskSettings.TargetColor = metallicTargetColor;
            state.MetallicMaskSettings.ColorTolerance = 0.18f;
            state.MetallicMaskSettings.EdgeSoftness = 0.08f;
            state.MetallicMaskSettings.SelectedMetallicValue = 1.0f;
            state.MetallicMaskSettings.UnselectedMetallicValue = 0.0f;
            state.MetallicMaskSettings.AlsoBoostSmoothnessOnSelectedColor = true;

            state.OutputSettings.SaveSeparateMaps = true;
            state.OutputSettings.SaveUnityMetallicSmoothnessMap = true;
            state.OutputSettings.SaveHDRPMaskMap = false;
            state.OutputSettings.GenerateURPLitMaterial = false;
            state.OutputSettings.GenerateHDRPLitMaterial = false;
            state.OutputSettings.DefaultMetallicValue = 0.0f;
            state.OutputSettings.DefaultAOValue = 1.0f;
            state.OutputSettings.DefaultSmoothnessValue = 0.3f;
            state.OutputSettings.URPUnusedBlueValue = 0.0f;
            state.OutputSettings.HDRPDetailMaskValue = 0.5f;

            state.ResetValidationMessage();
            state.MarkPreviewStale("Demo recommended settings were applied.");

            EditorUtility.SetDirty(state);

            if (openPreviewWindow)
            {
                _mainPanel.TogglePreviewWindow(true);
            }

            Repaint();
        }

        private void OnEnable()
        {
            EnsureMainPanelInitialized();
        }

        private void OnDisable()
        {
            if (_mainPanel != null)
            {
                _mainPanel.OnDisable();
                _mainPanel = null;
            }
        }

        private void OnGUI()
        {
            TextureMapGenGUIUtility.DrawToolHeader(
                "Texture Map Gen",
                "Editor-only derived map generator for albedo and normal texture workflows"
            );

            EnsureMainPanelInitialized();

            if (_mainPanel != null)
            {
                _mainPanel.OnGUI();
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Texture Map Gen panel failed to initialize. Close and reopen the window.",
                    MessageType.Error
                );
            }
        }

        private void EnsureMainPanelInitialized()
        {
            if (_mainPanel == null)
            {
                _mainPanel = new TextureMapGenPanel();
                _mainPanel.OnEnable(this);
            }
        }
    }
}