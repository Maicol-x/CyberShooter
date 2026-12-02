using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Veridian.TextureMapGen.Demo;
using Veridian.TextureMapGen.Editor;

namespace Veridian.TextureMapGen.Demo.Editor
{
    public class TextureMapGenDemoWindow : EditorWindow
    {
        private const string PrefResolution = "Veridian_TextureMapGen_Demo_Resolution";
        private const string PrefSeed = "Veridian_TextureMapGen_Demo_Seed";
        private const string PrefOutputPath = "Veridian_TextureMapGen_Demo_OutputPath";

        private const string DefaultOutputPath = "Assets/VeridianData/TextureMapGen/DemoGenerated";

        private Vector2 _scrollPosition;

        private int _resolution = 1024;
        private int _seed = 12345;
        private string _outputPath = DefaultOutputPath;

        private bool _sendToMainWindow = true;
        private bool _openPreviewAfterSending = true;

        private Color _metallicTargetColor = new Color(0.95f, 0.62f, 0.16f, 1.0f);

        private TextureMapGenGenerationHistory _history = new TextureMapGenGenerationHistory();

        [MenuItem("Tools/Veridian/TextureMapGen/Demo Window", false, 11)]
        public static void ShowWindow()
        {
            OpenWindow();
        }

        public static TextureMapGenDemoWindow OpenWindow()
        {
            TextureMapGenDemoWindow window = GetWindow<TextureMapGenDemoWindow>("Texture Map Gen Demo");
            window.minSize = new Vector2(520, 620);
            window.Show();
            window.Focus();
            return window;
        }

        public static void GenerateFromDemoComponent(TextureMapGenDemo demo)
        {
            TextureMapGenDemoWindow window = OpenWindow();

            if (demo != null)
            {
                window._resolution = Mathf.Clamp(demo.textureResolution, 64, 4096);
                window._seed = demo.seed;
                window._outputPath = string.IsNullOrWhiteSpace(demo.outputPath)
                    ? DefaultOutputPath
                    : demo.outputPath;

                window._sendToMainWindow = demo.sendToMainWindowAfterGeneration;
                window._openPreviewAfterSending = demo.openPreviewAfterSending;
                window._metallicTargetColor = demo.metallicTargetColor;
            }

            if (demo != null && demo.generateBothDemoTextures)
            {
                window.GenerateBothAndMaybeSend();
            }
            else
            {
                window.GenerateVoronoiAndMaybeSend();
            }
        }

        private void OnEnable()
        {
            _resolution = EditorPrefs.GetInt(PrefResolution, 1024);
            _seed = EditorPrefs.GetInt(PrefSeed, 12345);
            _outputPath = EditorPrefs.GetString(PrefOutputPath, DefaultOutputPath);

            _resolution = Mathf.Clamp(_resolution, 64, 4096);
            _outputPath = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                _outputPath,
                DefaultOutputPath
            );
        }

        private void OnGUI()
        {
            TextureMapGenGUIUtility.DrawToolHeader(
                "Texture Map Gen Demo",
                "Procedural demo texture generator for testing derived map workflows"
            );

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            TextureMapGenGUIUtility.DrawQuickStartGuide("Veridian_TextureMapGen_Demo_QuickStart", () =>
            {
                EditorGUILayout.LabelField("Purpose", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "This demo generates small procedural albedo textures entirely in the Editor. " +
                    "No texture assets are bundled with the package. Generated demo textures can be sent directly to the main Texture Map Gen window.",
                    EditorStyles.wordWrappedLabel
                );

                GUILayout.Space(5);

                EditorGUILayout.LabelField("Suggested Test", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Generate both demo textures, send them to the main window, then update the preview. " +
                    "Use the Height and Normal tabs to inspect how the albedo is converted into starter PBR maps.",
                    EditorStyles.wordWrappedLabel
                );
            });

            DrawSettings();
            DrawActions();
            DrawGeneratedHistory();

            TextureMapGenGUIUtility.DrawPromotionalFooter();

            EditorGUILayout.EndScrollView();
        }

        private void DrawSettings()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Demo Generation Settings", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            _resolution = EditorGUILayout.IntSlider(
                new GUIContent(
                    "Texture Resolution",
                    "Resolution of generated procedural demo textures."
                ),
                _resolution,
                128,
                2048
            );

            _seed = EditorGUILayout.IntField(
                new GUIContent(
                    "Seed",
                    "Seed used by the procedural texture generators."
                ),
                _seed
            );

            if (GUILayout.Button("Randomize Seed", EditorStyles.miniButton))
            {
                _seed = Random.Range(1, int.MaxValue);
                GUI.FocusControl(null);
            }

            EditorGUILayout.BeginHorizontal();

            _outputPath = EditorGUILayout.TextField(
                new GUIContent(
                    "Save Directory",
                    "Generated procedural demo albedos are saved here."
                ),
                _outputPath
            );

            if (GUILayout.Button("Browse", GUILayout.Width(70)))
            {
                string newPath = TextureMapGenGUIUtility.BrowseForOutputDirectory(_outputPath);

                if (!string.IsNullOrEmpty(newPath))
                {
                    _outputPath = newPath;
                }
            }

            EditorGUILayout.EndHorizontal();

            GUILayout.Space(5);

            _metallicTargetColor = EditorGUILayout.ColorField(
                new GUIContent(
                    "Metallic Target Color",
                    "Demo textures include small gold/copper-like regions. This color is sent to the main tool as the Color-to-Metallic target."
                ),
                _metallicTargetColor
            );

            GUILayout.Space(5);

            _sendToMainWindow = EditorGUILayout.Toggle(
                new GUIContent(
                    "Send to Main Window",
                    "After generating textures, assigns them explicitly as albedo inputs in the main Texture Map Gen window."
                ),
                _sendToMainWindow
            );

            using (new EditorGUI.DisabledScope(!_sendToMainWindow))
            {
                _openPreviewAfterSending = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Open Preview After Sending",
                        "Opens the external preview window on the main tool. Preview generation remains manual."
                    ),
                    _openPreviewAfterSending
                );
            }

            if (EditorGUI.EndChangeCheck())
            {
                _resolution = Mathf.Clamp(_resolution, 64, 4096);

                _outputPath = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                    _outputPath,
                    DefaultOutputPath
                );

                EditorPrefs.SetInt(PrefResolution, _resolution);
                EditorPrefs.SetInt(PrefSeed, _seed);
                EditorPrefs.SetString(PrefOutputPath, _outputPath);
            }

            EditorGUILayout.HelpBox(
                "Demo textures are sent as albedo inputs only. The main preview is not generated automatically; click Update Preview manually after inspecting or changing settings.",
                MessageType.None
            );

            EditorGUILayout.EndVertical();
        }

        private void DrawActions()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Generate Procedural Albedo Textures", EditorStyles.boldLabel);

            EditorGUILayout.HelpBox(
                "These are known color/albedo demo textures only. If sent to the main window, they are assigned explicitly as Albedo inputs. No filename-based role guessing is used.",
                MessageType.Info
            );

            Color oldColor = GUI.backgroundColor;

            GUI.backgroundColor = TextureMapGenGUIUtility.ColorGenerate;

            if (GUILayout.Button(
                    new GUIContent(
                        "Generate Both Demo Textures",
                        "Creates one Voronoi cobblestone-style albedo and one Perlin organic-stone albedo."
                    ),
                    TextureMapGenGUIUtility.GetActionButtonStyle(),
                    GUILayout.Height(38)))
            {
                GenerateBothAndMaybeSend();
            }

            GUI.backgroundColor = TextureMapGenGUIUtility.ColorUpdate;

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(
                    new GUIContent(
                        "Generate Voronoi Cobblestone",
                        "Creates a procedural cobblestone/tile albedo with seams and small metallic flecks."
                    ),
                    TextureMapGenGUIUtility.GetActionButtonStyle(),
                    GUILayout.Height(32)))
            {
                GenerateVoronoiAndMaybeSend();
            }

            if (GUILayout.Button(
                    new GUIContent(
                        "Generate Perlin Organic Stone",
                        "Creates a procedural colored stone albedo with Perlin/fBm detail."
                    ),
                    TextureMapGenGUIUtility.GetActionButtonStyle(),
                    GUILayout.Height(32)))
            {
                GeneratePerlinAndMaybeSend();
            }

            EditorGUILayout.EndHorizontal();

            GUI.backgroundColor = oldColor;

            GUILayout.Space(5);

            if (GUILayout.Button("Open Main Window", GUILayout.Height(26)))
            {
                TextureMapGenMainWindow.OpenWindow();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawGeneratedHistory()
        {
            if (_history == null)
            {
                _history = new TextureMapGenGenerationHistory();
            }

            if (!_history.HasHistory)
            {
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Last Demo Generation", EditorStyles.boldLabel);

            EditorGUILayout.LabelField(
                _history.GeneratedAssetPaths.Count + " generated demo asset(s).",
                EditorStyles.miniLabel
            );

            if (TextureMapGenGUIUtility.DrawDeleteLastGenerationButton(_history.GeneratedAssetPaths.Count))
            {
                _history.DeleteLastGeneration();
            }

            EditorGUILayout.EndVertical();
        }

        private void GenerateBothAndMaybeSend()
        {
            List<Texture2D> generated = GenerateBothDemoTextures();

            if (_sendToMainWindow)
            {
                SendTexturesToMainWindow(generated);
            }
        }

        private void GenerateVoronoiAndMaybeSend()
        {
            Texture2D generated = GenerateVoronoiDemoTexture();

            if (_sendToMainWindow)
            {
                SendTexturesToMainWindow(new[] { generated });
            }
        }

        private void GeneratePerlinAndMaybeSend()
        {
            Texture2D generated = GeneratePerlinDemoTexture();

            if (_sendToMainWindow)
            {
                SendTexturesToMainWindow(new[] { generated });
            }
        }

        private List<Texture2D> GenerateBothDemoTextures()
        {
            List<Texture2D> generatedTextures = new List<Texture2D>();

            Texture2D voronoi = GenerateVoronoiDemoTexture();

            if (voronoi != null)
            {
                generatedTextures.Add(voronoi);
            }

            Texture2D perlin = GeneratePerlinDemoTexture();

            if (perlin != null)
            {
                generatedTextures.Add(perlin);
            }

            return generatedTextures;
        }

        private Texture2D GenerateVoronoiDemoTexture()
        {
            return GenerateAndSaveDemoTexture(
                "TMG_Demo_VoronoiCobble_Albedo",
                CreateVoronoiCobblestoneAlbedo(_resolution, _seed, _metallicTargetColor)
            );
        }

        private Texture2D GeneratePerlinDemoTexture()
        {
            return GenerateAndSaveDemoTexture(
                "TMG_Demo_PerlinStone_Albedo",
                CreatePerlinOrganicStoneAlbedo(_resolution, _seed + 9173, _metallicTargetColor)
            );
        }

        private Texture2D GenerateAndSaveDemoTexture(string filename, Texture2D texture)
        {
            if (texture == null)
            {
                return null;
            }

            _outputPath = TextureMapGenGUIUtility.NormalizeProjectAssetFolderPath(
                _outputPath,
                DefaultOutputPath
            );

            if (_history == null)
            {
                _history = new TextureMapGenGenerationHistory();
            }

            string savedPath = null;

            try
            {
                savedPath = TextureMapGenAssetWriter.SaveTextureAsPng(
                    texture,
                    _outputPath,
                    filename,
                    false,
                    true,
                    _history,
                    false
                );
            }
            finally
            {
                DestroyImmediate(texture);
            }

            if (string.IsNullOrEmpty(savedPath))
            {
                EditorUtility.DisplayDialog(
                    "Demo Texture Save Failed",
                    "The procedural demo texture could not be saved. Check the Console for details.",
                    "OK"
                );

                return null;
            }

            AssetDatabase.Refresh();

            Texture2D savedTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(savedPath);

            if (savedTexture != null)
            {
                EditorGUIUtility.PingObject(savedTexture);
            }

            return savedTexture;
        }

        private void SendTexturesToMainWindow(IEnumerable<Texture2D> textures)
        {
            List<Texture2D> validTextures = textures
                .Where(t => t != null)
                .Distinct()
                .ToList();

            if (validTextures.Count == 0)
            {
                return;
            }

            TextureMapGenMainWindow mainWindow = TextureMapGenMainWindow.OpenWindow();

            mainWindow.InjectAlbedoTextures(validTextures, validTextures.Count > 1);
            mainWindow.ApplyDemoRecommendedSettings(
                _metallicTargetColor,
                _openPreviewAfterSending
            );

            Debug.Log("[Texture Map Gen Demo] Sent " + validTextures.Count + " procedural albedo texture(s) to Texture Map Gen. Preview generation remains manual.");
        }



        private static Texture2D CreateVoronoiCobblestoneAlbedo(
            int resolution,
            int seed,
            Color metallicColor)
        {
            resolution = Mathf.Clamp(resolution, 64, 4096);

            Texture2D texture = new Texture2D(
                resolution,
                resolution,
                TextureFormat.RGBA32,
                false,
                false
            );

            texture.name = "TMG_Demo_VoronoiCobble_Albedo";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[resolution * resolution];

            float cells = 9.0f;
            Color mortarColor = new Color(0.08f, 0.075f, 0.065f, 1.0f);
            Color coolStone = new Color(0.36f, 0.38f, 0.36f, 1.0f);
            Color warmStone = new Color(0.55f, 0.47f, 0.36f, 1.0f);
            Color mossColor = new Color(0.18f, 0.28f, 0.16f, 1.0f);

            for (int y = 0; y < resolution; y++)
            {
                float v = (y + 0.5f) / resolution;
                float gy = v * cells;
                int cellY = Mathf.FloorToInt(gy);

                for (int x = 0; x < resolution; x++)
                {
                    float u = (x + 0.5f) / resolution;
                    float gx = u * cells;
                    int cellX = Mathf.FloorToInt(gx);

                    float nearest = float.MaxValue;
                    float secondNearest = float.MaxValue;
                    int nearestCellX = cellX;
                    int nearestCellY = cellY;

                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int cx = cellX + ox;
                            int cy = cellY + oy;

                            Vector2 site = GetVoronoiSite(cx, cy, seed);

                            float dx = gx - site.x;
                            float dy = gy - site.y;
                            float distance = dx * dx + dy * dy;

                            if (distance < nearest)
                            {
                                secondNearest = nearest;
                                nearest = distance;
                                nearestCellX = cx;
                                nearestCellY = cy;
                            }
                            else if (distance < secondNearest)
                            {
                                secondNearest = distance;
                            }
                        }
                    }

                    float edgeDistance = Mathf.Sqrt(secondNearest) - Mathf.Sqrt(nearest);
                    float mortar = 1f - SmoothStep(0.04f, 0.16f, edgeDistance);

                    float cellVariation = Hash01(nearestCellX, nearestCellY, seed);
                    float stoneNoise = FBM(u * 24f + seed * 0.001f, v * 24f - seed * 0.001f, 4, 2.0f, 0.5f);
                    float mossNoise = FBM(u * 8f + 31.7f, v * 8f + 72.1f, 3, 2.1f, 0.55f);

                    Color stone = Color.Lerp(coolStone, warmStone, cellVariation);
                    stone *= Mathf.Lerp(0.75f, 1.25f, stoneNoise);

                    if (mossNoise > 0.62f)
                    {
                        stone = Color.Lerp(stone, mossColor, Mathf.InverseLerp(0.62f, 0.9f, mossNoise) * 0.45f);
                    }

                    float metallicVeinNoise = FBM(u * 34f + 12.5f, v * 34f + 91.3f, 2, 2.0f, 0.5f);
                    float metallicVein = metallicVeinNoise > 0.78f && mortar < 0.35f ? 1f : 0f;

                    Color color = Color.Lerp(stone, mortarColor, Mathf.Clamp01(mortar * 0.92f));

                    if (metallicVein > 0f)
                    {
                        color = Color.Lerp(color, metallicColor, 0.72f);
                    }

                    color.a = 1.0f;
                    pixels[y * resolution + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            return texture;
        }

        private static Texture2D CreatePerlinOrganicStoneAlbedo(
            int resolution,
            int seed,
            Color metallicColor)
        {
            resolution = Mathf.Clamp(resolution, 64, 4096);

            Texture2D texture = new Texture2D(
                resolution,
                resolution,
                TextureFormat.RGBA32,
                false,
                false
            );

            texture.name = "TMG_Demo_PerlinStone_Albedo";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[resolution * resolution];

            Color darkStone = new Color(0.18f, 0.17f, 0.16f, 1.0f);
            Color midStone = new Color(0.42f, 0.39f, 0.35f, 1.0f);
            Color sandStone = new Color(0.64f, 0.54f, 0.40f, 1.0f);
            Color blueStone = new Color(0.25f, 0.32f, 0.36f, 1.0f);

            for (int y = 0; y < resolution; y++)
            {
                float v = (y + 0.5f) / resolution;

                for (int x = 0; x < resolution; x++)
                {
                    float u = (x + 0.5f) / resolution;

                    float baseNoise = FBM(u * 6.5f + seed * 0.003f, v * 6.5f - seed * 0.002f, 5, 2.0f, 0.52f);
                    float detailNoise = FBM(u * 38f + 19.2f, v * 38f + 41.7f, 4, 2.2f, 0.45f);
                    float ridgeNoise = 1f - Mathf.Abs(FBM(u * 13f + 5.1f, v * 13f + 8.7f, 3, 2.0f, 0.5f) * 2f - 1f);

                    Color color = Color.Lerp(darkStone, midStone, baseNoise);
                    color = Color.Lerp(color, sandStone, Mathf.Clamp01((baseNoise - 0.52f) * 1.7f));
                    color = Color.Lerp(color, blueStone, Mathf.Clamp01((ridgeNoise - 0.45f) * 0.55f));
                    color *= Mathf.Lerp(0.75f, 1.2f, detailNoise);

                    float crack = ridgeNoise > 0.82f ? Mathf.InverseLerp(0.82f, 0.98f, ridgeNoise) : 0f;
                    color = Color.Lerp(color, new Color(0.06f, 0.055f, 0.05f, 1f), crack * 0.55f);

                    float metallicNoise = FBM(u * 45f + 81.3f, v * 45f + 17.8f, 2, 2.0f, 0.45f);
                    float metallicFleck = metallicNoise > 0.84f && detailNoise > 0.55f ? 1f : 0f;

                    if (metallicFleck > 0f)
                    {
                        color = Color.Lerp(color, metallicColor, 0.65f);
                    }

                    color.a = 1.0f;
                    pixels[y * resolution + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            return texture;
        }

        private static Vector2 GetVoronoiSite(int cellX, int cellY, int seed)
        {
            float ox = Hash01(cellX, cellY, seed + 11);
            float oy = Hash01(cellX, cellY, seed + 97);

            return new Vector2(
                cellX + Mathf.Lerp(0.18f, 0.82f, ox),
                cellY + Mathf.Lerp(0.18f, 0.82f, oy)
            );
        }

        private static float FBM(
            float x,
            float y,
            int octaves,
            float lacunarity,
            float persistence)
        {
            float amplitude = 0.5f;
            float frequency = 1f;
            float value = 0f;
            float totalAmplitude = 0f;

            for (int i = 0; i < octaves; i++)
            {
                value += Mathf.PerlinNoise(x * frequency, y * frequency) * amplitude;
                totalAmplitude += amplitude;

                frequency *= lacunarity;
                amplitude *= persistence;
            }

            if (totalAmplitude <= 0.0001f)
            {
                return 0f;
            }

            return Mathf.Clamp01(value / totalAmplitude);
        }

        private static float SmoothStep(float edge0, float edge1, float value)
        {
            if (edge1 <= edge0)
            {
                return value >= edge1 ? 1f : 0f;
            }

            float t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                int hash = seed;
                hash = hash * 73856093 ^ x * 19349663 ^ y * 83492791;
                hash ^= hash >> 13;
                hash *= 1274126177;
                hash ^= hash >> 16;

                uint unsignedHash = (uint)hash;
                return (unsignedHash & 0x00FFFFFF) / 16777215f;
            }
        }
    }
}