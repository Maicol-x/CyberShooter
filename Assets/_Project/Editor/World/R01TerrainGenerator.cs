using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CyberShooter.World.EditorTools
{
    /// <summary>
    /// Genera la region R01 (Applacian Restes): heightmap, capas de terreno,
    /// carreteras, POIs y vegetacion. Todo el proceso es determinista y se puede
    /// repetir desde el menu CyberShooter/World/Generar R01.
    /// </summary>
    public static class R01TerrainGenerator
    {
        public const int WorldSize = 2048;
        public const int HeightmapRes = 2049;
        public const int AlphaRes = 1024;
        public const float TerrainHeight = 300f;

        public const string RegionRoot = "Assets/_Project/Scenes/World/R01_Applacian";
        public const string ScenePath = RegionRoot + "/R01_Terrain.unity";
        public const string TerrainDataPath = R01AssetFactory.ArtRoot + "/R01_TerrainData.asset";
        public const string TerrainMaterialPath = R01AssetFactory.MaterialRoot + "/M_R01_Terrain.mat";
        public const string RoadAssetPath = "Assets/_Project/Data/World/Roads/R01_Roads.asset";

        public static readonly Vector2 P01 = new Vector2(1840f, 1024f);
        public static readonly Vector2 P02 = new Vector2(1315f, 700f);
        public static readonly Vector2 P03 = new Vector2(1010f, 1225f);
        public static readonly Vector2 P04 = new Vector2(610f, 585f);
        public static readonly Vector2 P05 = new Vector2(455f, 1515f);

        public static readonly Vector2[] CanyonPath =
        {
            new Vector2(300f, 2080f),
            new Vector2(350f, 1860f),
            new Vector2(400f, 1700f),
            new Vector2(440f, 1580f),
            new Vector2(455f, 1515f),
            new Vector2(470f, 1400f),
            new Vector2(500f, 1300f),
            new Vector2(530f, 1200f),
            new Vector2(560f, 1100f),
            new Vector2(590f, 1000f)
        };

        private struct Pad
        {
            public Vector2 center;
            public float flatRadius;
            public float blendRadius;
            public float height;

            public Pad(Vector2 center, float flatRadius, float blendRadius, float height)
            {
                this.center = center;
                this.flatRadius = flatRadius;
                this.blendRadius = blendRadius;
                this.height = height;
            }
        }

        private static readonly Pad[] Pads =
        {
            new Pad(P01, 35f, 70f, -1f),
            new Pad(P02, 60f, 100f, -1f),
            new Pad(P03, 70f, 120f, -1f),
            new Pad(P04, 50f, 95f, 134f),
            new Pad(P05, 38f, 85f, 24f)
        };

        public class RoadSamples
        {
            public RoadDefinition definition;
            public List<Vector3> points = new List<Vector3>();
            public List<Vector2> tangents = new List<Vector2>();
            public List<float> distances = new List<float>();
            public float length;
        }

        [MenuItem("CyberShooter/World/Generar R01 (Applacian Restes)")]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog(
                "Generar R01",
                "Se regeneraran el terreno, las carreteras y los props de R01. No se toca SampleScene.\n\nContinuar?",
                "Generar", "Cancelar"))
            {
                return;
            }

            BuildAll();
        }

        public static void BuildAll()
        {
            try
            {
                EditorUtility.DisplayProgressBar("R01", "Generando recursos base...", 0.05f);

                R01AssetFactory.BuildAll();
                EnsureFolders();

                // Se parte siempre de la escena persistente: evita sobrescribir
                // una R01 que siga abierta de una generacion anterior.
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap.unity", OpenSceneMode.Single);

                UpdateRegionAssets();

                RoadNetworkDefinition roads = EnsureRoadNetwork();

                Scene previous = SceneManager.GetActiveScene();
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);

                try
                {
                    EditorUtility.DisplayProgressBar("R01", "Calculando relieve...", 0.2f);
                    float[,] heights = new float[HeightmapRes, HeightmapRes];
                    float[,] padMask = new float[HeightmapRes, HeightmapRes];
                    float[,] roadMask = new float[HeightmapRes, HeightmapRes];

                    BuildBaseHeights(heights);
                    ApplyPads(heights, padMask);

                    EditorUtility.DisplayProgressBar("R01", "Trazando carreteras...", 0.35f);
                    List<RoadSamples> roadSamples = BuildRoadSamples(heights, roads);
                    CarveRoads(heights, roadMask, roadSamples);

                    EditorUtility.DisplayProgressBar("R01", "Creando terreno...", 0.5f);
                    TerrainData data = CreateTerrainData(heights);
                    GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
                    terrainObject.name = "R01_Terrain";
                    terrainObject.transform.position = Vector3.zero;
                    Terrain terrain = terrainObject.GetComponent<Terrain>();
                    ConfigureTerrain(terrain);

                    EditorUtility.DisplayProgressBar("R01", "Construyendo telon de fondo...", 0.55f);
                    BuildBackdrop(scene, terrain, heights);
                    BuildBoundary(scene);

                    EditorUtility.DisplayProgressBar("R01", "Pintando capas...", 0.62f);
                    PaintTerrain(data, heights, padMask, roadMask);

                    EditorUtility.DisplayProgressBar("R01", "Construyendo carreteras...", 0.72f);
                    BuildRoadMeshes(roadSamples, scene);

                    EditorUtility.DisplayProgressBar("R01", "Colocando POIs y vegetacion...", 0.82f);
                    R01ContentBuilder.Build(terrain, roads, roadSamples, scene);

                    BuildLighting(scene);
                    ConfigureSceneSettings();

                    EditorUtility.DisplayProgressBar("R01", "Guardando escena...", 0.94f);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                    AssetDatabase.SaveAssets();
                }
                finally
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }

                ConfigureBootstrap();
                ConfigureBuildSettings();
                EditorUtility.ClearProgressBar();
                Debug.Log("[R01] Region generada: " + ScenePath);
            }
            catch (Exception ex)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(ex);
                throw;
            }
        }

        private static void EnsureFolders()
        {
            R01AssetFactory.EnsureFolder("Assets/_Project/Scenes");
            R01AssetFactory.EnsureFolder("Assets/_Project/Scenes/World");
            R01AssetFactory.EnsureFolder(RegionRoot);
            R01AssetFactory.EnsureFolder("Assets/_Project/Data");
            R01AssetFactory.EnsureFolder("Assets/_Project/Data/World");
            R01AssetFactory.EnsureFolder("Assets/_Project/Data/World/Roads");
        }

        // ---------------------------------------------------------------- relieve

        private static void BuildBaseHeights(float[,] h)
        {
            for (int z = 0; z < HeightmapRes; z++)
            {
                float wz = (float)z / (HeightmapRes - 1) * WorldSize;
                for (int x = 0; x < HeightmapRes; x++)
                {
                    float wx = (float)x / (HeightmapRes - 1) * WorldSize;
                    h[z, x] = HeightAt(wx, wz);
                }
            }
        }

        private static float HeightAt(float x, float z)
        {
            float broad = Fbm(x * 0.0016f, z * 0.0016f, 4);
            float detail = Fbm(x * 0.009f + 4.3f, z * 0.009f + 9.1f, 3);
            float value = 34f + broad * 22f + detail * 7f;

            // Meseta occidental de roca roja: el borde este forma el gran
            // acantilado que separa la meseta del valle central.
            float edgeOffset = (Fbm(z * 0.0032f + 7.1f, z * 0.0027f + 2.3f, 3) - 0.5f) * 130f
                             + (Fbm(z * 0.022f + 3.7f, z * 0.018f + 8.1f, 3) - 0.5f) * 34f;
            float plateau = 1f - SmoothStep(700f + edgeOffset, 790f + edgeOffset, x);
            float plateauTop = 104f
                             + Fbm(x * 0.0045f + 1.7f, z * 0.0045f + 6.2f, 4) * 14f
                             + Ridged(x * 0.006f + 3.3f, z * 0.006f + 8.8f, 3) * 10f
                             + (Fbm(x * 0.03f + 6.1f, z * 0.03f + 2.8f, 2) - 0.5f) * 5f;
            value = Mathf.Lerp(value, Mathf.Max(value, plateauTop), plateau);

            float plateauEdge = Mathf.Clamp01(1f - Mathf.Abs(plateau - 0.5f) * 2f);
            value += Mathf.Sin(value * 0.42f) * 4.5f * plateauEdge;
            value += (Fbm(x * 0.05f + 1.1f, z * 0.05f + 5.5f, 3) - 0.5f) * 8f * plateauEdge;

            // Mesa alta de P04, elevada sobre la meseta.
            float mdx = (x - 610f) / 190f;
            float mdz = (z - 585f) / 165f;
            float mesaD = Mathf.Sqrt(mdx * mdx + mdz * mdz);
            float mesa = 1f - SmoothStep(0.55f, 1.0f, mesaD);
            float mesaTop = 134f + Fbm(x * 0.007f + 3.1f, z * 0.007f + 7.7f, 3) * 6f;
            value = Mathf.Lerp(value, Mathf.Max(value, mesaTop), mesa);

            float mesaEdge = Mathf.Clamp01(1f - Mathf.Abs(mesa - 0.5f) * 2f);
            value += Mathf.Sin(value * 0.55f) * 3.5f * mesaEdge;
            value += (Fbm(x * 0.06f + 4.7f, z * 0.06f + 1.9f, 3) - 0.5f) * 6f * mesaEdge;

            // Cordillera norte: cierra la region y deja el paso del este.
            float north = SmoothStep(1400f, 1950f, z);
            float northRidge = Ridged(x * 0.0014f + 3.1f, z * 0.0012f + 8.7f, 4);
            value += north * (35f + northRidge * 155f) * (0.65f + 0.35f * SmoothStep(2000f, 800f, x));

            // Acantilados de la costa oeste.
            float west = 1f - SmoothStep(50f, 240f, x);
            value += west * (35f + Ridged(x * 0.0035f + 5.9f, z * 0.0028f + 7.3f, 3) * 70f);

            // Colinas suaves del este (transicion hacia Central Contingent).
            value += SmoothStep(1300f, 2000f, x) * (Fbm(x * 0.005f + 2.2f, z * 0.005f + 5.5f, 3) * 22f);

            // Paso del este: dos estribaciones enmarcan la puerta de entrada y
            // dejan un collado transitable por el que entra el jugador.
            float gateCorridor = SmoothStep(70f, 235f, Mathf.Abs(z - 1024f));
            float gateRidge = SmoothStep(1460f, 1960f, x) * gateCorridor;
            value += gateRidge * (34f + Ridged(x * 0.0042f + 1.3f, z * 0.0036f + 6.4f, 3) * 62f);

            // Dunas y badlands del sur.
            value += (1f - SmoothStep(60f, 260f, z)) * (Fbm(x * 0.004f + 8.1f, z * 0.004f + 1.7f, 3) * 14f);

            // Canon principal: corta la meseta de norte a sur.
            float canyonDistance = DistanceToPolyline(CanyonPath, x, z);
            float canyonNoise = (Fbm(x * 0.02f + 4.4f, z * 0.02f + 1.1f, 2) - 0.5f) * 34f;
            float canyon = 1f - SmoothStep(24f + canyonNoise, 92f + canyonNoise, canyonDistance);
            float floor = 17f + Fbm(x * 0.03f + 3.2f, z * 0.03f + 9.9f, 2) * 5f;
            value = Mathf.Lerp(value, Mathf.Min(value, floor), canyon);

            float canyonWall = Mathf.Clamp01(1f - Mathf.Abs(canyon - 0.5f) * 2f);
            value += Mathf.Sin(value * 0.5f) * 3f * canyonWall;
            value += (Fbm(x * 0.055f + 2.7f, z * 0.055f + 7.4f, 3) - 0.5f) * 11f * canyonWall;

            return Mathf.Clamp(value, 2f, TerrainHeight - 4f);
        }

        private static void ApplyPads(float[,] h, float[,] padMask)
        {
            for (int p = 0; p < Pads.Length; p++)
            {
                Pad pad = Pads[p];
                if (pad.height < 0f)
                {
                    // Altura natural del punto: la explanada se integra en el
                    // terreno en vez de quedar sobre un monticulo artificial.
                    pad.height = SampleHeight(h, pad.center.x, pad.center.y) - 0.6f;
                    Pads[p] = pad;
                }
                int minX = Mathf.Max(0, Mathf.FloorToInt((pad.center.x - pad.blendRadius) / WorldSize * (HeightmapRes - 1)));
                int maxX = Mathf.Min(HeightmapRes - 1, Mathf.CeilToInt((pad.center.x + pad.blendRadius) / WorldSize * (HeightmapRes - 1)));
                int minZ = Mathf.Max(0, Mathf.FloorToInt((pad.center.y - pad.blendRadius) / WorldSize * (HeightmapRes - 1)));
                int maxZ = Mathf.Min(HeightmapRes - 1, Mathf.CeilToInt((pad.center.y + pad.blendRadius) / WorldSize * (HeightmapRes - 1)));

                for (int z = minZ; z <= maxZ; z++)
                {
                    float wz = (float)z / (HeightmapRes - 1) * WorldSize;
                    for (int x = minX; x <= maxX; x++)
                    {
                        float wx = (float)x / (HeightmapRes - 1) * WorldSize;
                        float d = Vector2.Distance(new Vector2(wx, wz), pad.center);
                        float w = 1f - SmoothStep(pad.flatRadius, pad.blendRadius, d);
                        if (w <= 0f) continue;
                        h[z, x] = Mathf.Lerp(h[z, x], pad.height, w);
                        padMask[z, x] = Mathf.Max(padMask[z, x], w);
                    }
                }
            }
        }

        private static List<RoadSamples> BuildRoadSamples(float[,] h, RoadNetworkDefinition network)
        {
            List<RoadSamples> result = new List<RoadSamples>();
            for (int r = 0; r < network.Roads.Length; r++)
            {
                RoadDefinition def = network.Roads[r];
                if (def == null || def.points == null || def.points.Length < 2) continue;

                RoadSamples samples = new RoadSamples();
                samples.definition = def;

                List<Vector2> dense = Densify(def.points, 3.5f);
                float[] elevations = new float[dense.Count];

                for (int i = 0; i < dense.Count; i++)
                {
                    Vector2 p = dense[i];
                    elevations[i] = SampleHeight(h, p.x, p.y);
                    for (int pidx = 0; pidx < Pads.Length; pidx++)
                    {
                        float d = Vector2.Distance(p, Pads[pidx].center);
                        if (d < 120f)
                        {
                            float w = 1f - SmoothStep(55f, 120f, d);
                            elevations[i] = Mathf.Lerp(elevations[i], Pads[pidx].height, w);
                        }
                    }
                }

                SmoothElevations(elevations, 14, 3);
                LimitGrade(elevations, 0.13f);

                // Volver a fijar la altura de los POIs tras el suavizado.
                for (int i = 0; i < dense.Count; i++)
                {
                    Vector2 p = dense[i];
                    for (int pidx = 0; pidx < Pads.Length; pidx++)
                    {
                        float d = Vector2.Distance(p, Pads[pidx].center);
                        if (d < 45f)
                        {
                            float w = 1f - SmoothStep(18f, 45f, d);
                            elevations[i] = Mathf.Lerp(elevations[i], Pads[pidx].height, w);
                        }
                    }
                }

                float distance = 0f;
                for (int i = 0; i < dense.Count; i++)
                {
                    Vector2 tangent;
                    if (i < dense.Count - 1) tangent = (dense[i + 1] - dense[i]).normalized;
                    else tangent = (dense[i] - dense[i - 1]).normalized;

                    if (i > 0) distance += Vector2.Distance(dense[i - 1], dense[i]);
                    samples.points.Add(new Vector3(dense[i].x, elevations[i], dense[i].y));
                    samples.tangents.Add(tangent);
                    samples.distances.Add(distance);
                }
                samples.length = distance;
                result.Add(samples);
            }
            return result;
        }

        private static void CarveRoads(float[,] h, float[,] roadMask, List<RoadSamples> roads)
        {
            for (int r = 0; r < roads.Count; r++)
            {
                RoadSamples road = roads[r];
                float half = road.definition.width * 0.5f + 2.2f;
                float blend = half + 17f;

                for (int i = 0; i < road.points.Count - 1; i++)
                {
                    Vector3 a = road.points[i];
                    Vector3 b = road.points[i + 1];
                    float minX = Mathf.Min(a.x, b.x) - blend;
                    float maxX = Mathf.Max(a.x, b.x) + blend;
                    float minZ = Mathf.Min(a.z, b.z) - blend;
                    float maxZ = Mathf.Max(a.z, b.z) + blend;

                    int x0 = Mathf.Max(0, Mathf.FloorToInt(minX / WorldSize * (HeightmapRes - 1)));
                    int x1 = Mathf.Min(HeightmapRes - 1, Mathf.CeilToInt(maxX / WorldSize * (HeightmapRes - 1)));
                    int z0 = Mathf.Max(0, Mathf.FloorToInt(minZ / WorldSize * (HeightmapRes - 1)));
                    int z1 = Mathf.Min(HeightmapRes - 1, Mathf.CeilToInt(maxZ / WorldSize * (HeightmapRes - 1)));

                    Vector2 aa = new Vector2(a.x, a.z);
                    Vector2 bb = new Vector2(b.x, b.z);
                    Vector2 ab = bb - aa;
                    float len2 = Mathf.Max(0.0001f, ab.sqrMagnitude);

                    for (int z = z0; z <= z1; z++)
                    {
                        float wz = (float)z / (HeightmapRes - 1) * WorldSize;
                        for (int x = x0; x <= x1; x++)
                        {
                            float wx = (float)x / (HeightmapRes - 1) * WorldSize;
                            Vector2 p = new Vector2(wx, wz);
                            float t = Mathf.Clamp01(Vector2.Dot(p - aa, ab) / len2);
                            Vector2 closest = aa + ab * t;
                            float d = Vector2.Distance(p, closest);
                            float w = 1f - SmoothStep(half, blend, d);
                            if (w <= 0f) continue;

                            float target = Mathf.Lerp(a.y, b.y, t);
                            h[z, x] = Mathf.Lerp(h[z, x], target, w);
                            roadMask[z, x] = Mathf.Max(roadMask[z, x], w * (d <= half ? 1f : 0.6f));
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- terreno

        private static TerrainData CreateTerrainData(float[,] h)
        {
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath) != null)
                AssetDatabase.DeleteAsset(TerrainDataPath);

            TerrainData data = new TerrainData();
            data.name = "R01_TerrainData";
            AssetDatabase.CreateAsset(data, TerrainDataPath);

            data.heightmapResolution = HeightmapRes;
            data.alphamapResolution = AlphaRes;
            data.baseMapResolution = 1024;
            data.size = new Vector3(WorldSize, TerrainHeight, WorldSize);
            data.terrainLayers = new[] { R01AssetFactory.RedRock, R01AssetFactory.Dirt, R01AssetFactory.DryGrass, R01AssetFactory.Gravel };

            float[,] normalized = new float[HeightmapRes, HeightmapRes];
            for (int z = 0; z < HeightmapRes; z++)
                for (int x = 0; x < HeightmapRes; x++)
                    normalized[z, x] = h[z, x] / TerrainHeight;

            data.SetHeights(0, 0, normalized);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static void ConfigureTerrain(Terrain terrain)
        {
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 1400f;
            terrain.castShadows = true;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(TerrainMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
                mat.name = "M_R01_Terrain";
                AssetDatabase.CreateAsset(mat, TerrainMaterialPath);
            }
            // El material por defecto de URP deja las capas a 0.5 de brillo,
            // lo que produce un aspecto mojado/plastico. La roca y la tierra
            // de R01 son mate: se fuerzan las cuatro capas a cero.
            for (int i = 0; i < 4; i++)
            {
                mat.SetFloat("_Smoothness" + i, 0f);
                mat.SetFloat("_Metallic" + i, 0f);
            }
            mat.SetFloat("_EnableInstancedPerPixelNormal", 0f);
            EditorUtility.SetDirty(mat);
            terrain.materialTemplate = mat;
        }

        // --------------------------------------------------------------- telon
        // Evita que la region parezca una isla flotante: una falda de terreno
        // continua el relieve fuera del heightmap y una cordillera lejana cierra
        // el horizonte. No es jugable; sirve de lectura visual y de limite.

        private static void BuildBackdrop(Scene scene, Terrain terrain, float[,] heights)
        {
            GameObject root = new GameObject("R01_Backdrop");
            SceneManager.MoveGameObjectToScene(root, scene);

            float[] apronOffsets = { -4f, 0f, 60f, 180f, 400f, 780f };
            Mesh apron = BuildBackdropRing("SM_R01_Apron", apronOffsets, false, heights);
            AddBackdropMesh(root.transform, "R01_Apron", apron, CreateBackdropMaterial("M_R01_Apron", new Color(0.36f, 0.23f, 0.15f)));

            float[] mountainOffsets = { 280f, 700f, 1100f };
            Mesh mountains = BuildBackdropRing("SM_R01_MountainRing", mountainOffsets, true, heights);
            AddBackdropMesh(root.transform, "R01_MountainRing", mountains, CreateBackdropMaterial("M_R01_Mountain", new Color(0.30f, 0.16f, 0.11f)));
        }

        private static Mesh BuildBackdropRing(string name, float[] offsets, bool mountains, float[,] heights)
        {
            const int perSide = 128;
            int count = perSide * 4;
            int rings = offsets.Length;
            Vector3[] vertices = new Vector3[rings * count];

            for (int r = 0; r < rings; r++)
            {
                float offset = offsets[r];
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = PerimeterPoint(i, perSide, offset);
                    float clampedX = Mathf.Clamp(p.x, 0.5f, WorldSize - 0.5f);
                    float clampedZ = Mathf.Clamp(p.y, 0.5f, WorldSize - 0.5f);
                    float edge = SampleHeight(heights, clampedX, clampedZ);

                    float y;
                    if (mountains)
                    {
                        if (r == 0)
                        {
                            y = 18f + (Fbm(p.x * 0.006f + 7.1f, p.y * 0.006f + 2.4f, 3) - 0.5f) * 16f;
                        }
                        else if (r == 1)
                        {
                            y = 120f
                              + Ridged(p.x * 0.0034f + 2.1f, p.y * 0.0034f + 5.7f, 4) * 315f
                              + (Fbm(p.x * 0.012f + 4.9f, p.y * 0.012f + 8.3f, 3) - 0.5f) * 55f;
                        }
                        else
                        {
                            y = 4f + (Fbm(p.x * 0.004f + 1.3f, p.y * 0.004f + 9.1f, 2) - 0.5f) * 14f;
                        }
                    }
                    else if (r == 0)
                    {
                        y = edge - 0.45f;
                    }
                    else if (r == 1)
                    {
                        y = edge - 0.12f;
                    }
                    else if (r == 2)
                    {
                        y = Mathf.Lerp(edge, 15f, 0.15f) - 1.2f
                          + (Fbm(p.x * 0.010f + 3.1f, p.y * 0.010f + 6.2f, 3) - 0.5f) * 3f;
                    }
                    else if (r == 3)
                    {
                        y = Mathf.Lerp(edge, 15f, 0.58f)
                          + (Fbm(p.x * 0.007f + 8.4f, p.y * 0.007f + 1.9f, 3) - 0.5f) * 7f;
                    }
                    else if (r == 4)
                    {
                        y = 15f + (Fbm(p.x * 0.005f + 5.3f, p.y * 0.005f + 3.8f, 3) - 0.5f) * 9f;
                    }
                    else
                    {
                        y = 5f + (Fbm(p.x * 0.004f + 2.7f, p.y * 0.004f + 7.9f, 2) - 0.5f) * 5f;
                    }

                    vertices[r * count + i] = new Vector3(p.x, y, p.y);
                }
            }

            int[] triangles = new int[(rings - 1) * count * 6];
            int t = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < count; i++)
                {
                    int next = (i + 1) % count;
                    int a = r * count + i;
                    int b = r * count + next;
                    int c = (r + 1) * count + i;
                    int d = (r + 1) * count + next;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = c;
                    triangles[t++] = b;
                    triangles[t++] = d;
                    triangles[t++] = c;
                }
            }

            string path = R01AssetFactory.MeshRoot + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Vector2 PerimeterPoint(int index, int perSide, float offset)
        {
            int side = index / perSide;
            float t = (float)(index % perSide) / perSide;
            float min = -offset;
            float max = WorldSize + offset;

            if (side == 0) return new Vector2(Mathf.Lerp(min, max, t), min);
            if (side == 1) return new Vector2(max, Mathf.Lerp(min, max, t));
            if (side == 2) return new Vector2(Mathf.Lerp(max, min, t), max);
            return new Vector2(min, Mathf.Lerp(max, min, t));
        }

        private static Material CreateBackdropMaterial(string name, Color color)
        {
            string path = R01AssetFactory.MaterialRoot + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.03f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AddBackdropMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            go.isStatic = true;
        }

        // ------------------------------------------------------------- limite

        private static void BuildBoundary(Scene scene)
        {
            GameObject root = new GameObject("R01_Boundary");
            SceneManager.MoveGameObjectToScene(root, scene);

            AddBoundaryWall(root.transform, "BoundaryWest", new Vector3(-4f, 150f, WorldSize * 0.5f), new Vector3(8f, 300f, WorldSize + 16f));
            AddBoundaryWall(root.transform, "BoundaryEast", new Vector3(WorldSize + 4f, 150f, WorldSize * 0.5f), new Vector3(8f, 300f, WorldSize + 16f));
            AddBoundaryWall(root.transform, "BoundarySouth", new Vector3(WorldSize * 0.5f, 150f, -4f), new Vector3(WorldSize + 16f, 300f, 8f));
            AddBoundaryWall(root.transform, "BoundaryNorth", new Vector3(WorldSize * 0.5f, 150f, WorldSize + 4f), new Vector3(WorldSize + 16f, 300f, 8f));

            // Mojones visibles cada sector: marcan el borde sin cerrar el paisaje.
            for (int i = 0; i < 8; i++)
            {
                float t = (i + 0.5f) / 8f * WorldSize;
                AddBoundaryMarker(root.transform, new Vector3(8f, 0f, t));
                AddBoundaryMarker(root.transform, new Vector3(WorldSize - 8f, 0f, t));
                AddBoundaryMarker(root.transform, new Vector3(t, 0f, 8f));
                AddBoundaryMarker(root.transform, new Vector3(t, 0f, WorldSize - 8f));
            }
        }

        private static void AddBoundaryWall(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            BoxCollider collider = go.AddComponent<BoxCollider>();
            collider.size = size;
        }

        private static void AddBoundaryMarker(Transform parent, Vector3 position)
        {
            position.y = SampleTerrainY(position.x, position.z);
            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "BoundaryMarker";
            post.transform.SetParent(parent, false);
            post.transform.position = position + Vector3.up * 1.69f;
            post.transform.localScale = new Vector3(0.35f, 3.4f, 0.35f);
            post.GetComponent<Renderer>().sharedMaterial = R01AssetFactory.Yellow;
            UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
            post.isStatic = true;
        }

        private static float SampleTerrainY(float x, float z)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null) return terrain.SampleHeight(new Vector3(x, 0f, z));
            return 0f;
        }

        private static void PaintTerrain(TerrainData data, float[,] h, float[,] padMask, float[,] roadMask)
        {
            float[,,] map = new float[AlphaRes, AlphaRes, 4];

            for (int z = 0; z < AlphaRes; z++)
            {
                float wz = (float)z / (AlphaRes - 1) * WorldSize;
                for (int x = 0; x < AlphaRes; x++)
                {
                    float wx = (float)x / (AlphaRes - 1) * WorldSize;
                    float height = SampleHeight(h, wx, wz);

                    float hx = SampleHeight(h, Mathf.Min(WorldSize, wx + 2f), wz) - SampleHeight(h, Mathf.Max(0f, wx - 2f), wz);
                    float hz = SampleHeight(h, wx, Mathf.Min(WorldSize, wz + 2f)) - SampleHeight(h, wx, Mathf.Max(0f, wz - 2f));
                    float slope = 1f - 1f / Mathf.Sqrt(1f + hx * hx * 0.25f + hz * hz * 0.25f);

                    int hxIndex = Mathf.Clamp(Mathf.RoundToInt(wx / WorldSize * (HeightmapRes - 1)), 0, HeightmapRes - 1);
                    int hzIndex = Mathf.Clamp(Mathf.RoundToInt(wz / WorldSize * (HeightmapRes - 1)), 0, HeightmapRes - 1);
                    float pad = padMask[hzIndex, hxIndex];
                    float road = roadMask[hzIndex, hxIndex];

                    float rock = SmoothStep(0.18f, 0.48f, slope);
                    rock = Mathf.Max(rock, SmoothStep(150f, 240f, height) * 0.65f);

                    float westness = 1f - SmoothStep(620f, 980f, wx + (Fbm(wz * 0.004f + 2.2f, wz * 0.004f + 5.5f, 2) - 0.5f) * 100f);
                    rock = Mathf.Max(rock, westness * 0.55f);

                    float gravel = Mathf.Clamp01(Mathf.Max(road * 0.95f, pad * 0.32f));
                    float grass = (1f - rock) * (1f - gravel) * SmoothStep(1050f, 1450f, wx)
                                * (1f - SmoothStep(130f, 190f, height))
                                * (0.4f + 0.6f * Fbm(wx * 0.005f + 4.1f, wz * 0.005f + 7.3f, 3));

                    rock = Mathf.Clamp01(rock);
                    gravel = Mathf.Clamp01(gravel);
                    grass = Mathf.Clamp01(grass);
                    float dirt = Mathf.Clamp01(1f - rock - gravel - grass);

                    float total = rock + dirt + grass + gravel;
                    if (total < 0.0001f) { dirt = 1f; total = 1f; }

                    // Ruido fino para romper transiciones rectas.
                    float dither = (Fbm(wx * 0.08f + 2f, wz * 0.08f + 5f, 2) - 0.5f) * 0.06f;
                    map[z, x, 0] = Mathf.Clamp01(rock / total + dither);
                    map[z, x, 1] = Mathf.Clamp01(dirt / total - dither);
                    map[z, x, 2] = Mathf.Clamp01(grass / total);
                    map[z, x, 3] = Mathf.Clamp01(gravel / total);
                }
            }

            data.SetAlphamaps(0, 0, map);
            EditorUtility.SetDirty(data);
        }

        // -------------------------------------------------------------- carreteras

        private static void BuildRoadMeshes(List<RoadSamples> roads, Scene scene)
        {
            GameObject root = new GameObject("R01_Roads");
            SceneManager.MoveGameObjectToScene(root, scene);

            for (int r = 0; r < roads.Count; r++)
            {
                RoadSamples road = roads[r];
                Mesh mesh = BuildRoadStrip(road, 0.07f);
                string safe = string.IsNullOrEmpty(road.definition.roadId) ? ("road_" + r) : road.definition.roadId;
                GameObject go = new GameObject("Road_" + safe);
                go.transform.SetParent(root.transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = road.definition.dirt ? R01AssetFactory.DirtRoad : R01AssetFactory.Asphalt;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                go.isStatic = true;

                if (!road.definition.dirt)
                {
                    Mesh line = BuildCenterLine(road);
                    if (line != null)
                    {
                        GameObject lineGo = new GameObject("RoadLine_" + safe);
                        lineGo.transform.SetParent(root.transform, false);
                        lineGo.AddComponent<MeshFilter>().sharedMesh = line;
                        MeshRenderer lmr = lineGo.AddComponent<MeshRenderer>();
                        lmr.sharedMaterial = CreateRoadLineMaterial();
                        lmr.shadowCastingMode = ShadowCastingMode.Off;
                        lineGo.isStatic = true;
                    }
                }
            }

            SceneManager.MoveGameObjectToScene(root, scene);
        }

        private static Mesh BuildRoadStrip(RoadSamples road, float lift)
        {
            int count = road.points.Count;
            Vector3[] vertices = new Vector3[count * 2];
            Vector2[] uvs = new Vector2[count * 2];
            int[] triangles = new int[(count - 1) * 6];
            float half = road.definition.width * 0.5f;

            for (int i = 0; i < count; i++)
            {
                Vector2 t = road.tangents[i];
                Vector2 right = new Vector2(t.y, -t.x);
                Vector3 p = road.points[i];
                vertices[i * 2] = new Vector3(p.x - right.x * half, p.y + lift, p.z - right.y * half);
                vertices[i * 2 + 1] = new Vector3(p.x + right.x * half, p.y + lift, p.z + right.y * half);
                uvs[i * 2] = new Vector2(0f, road.distances[i] / 7f);
                uvs[i * 2 + 1] = new Vector2(1f, road.distances[i] / 7f);
            }

            for (int i = 0; i < count - 1; i++)
            {
                int b = i * 2;
                int t = (i + 1) * 2;
                int idx = i * 6;
                triangles[idx] = b; triangles[idx + 1] = t; triangles[idx + 2] = b + 1;
                triangles[idx + 3] = b + 1; triangles[idx + 4] = t; triangles[idx + 5] = t + 1;
            }

            Mesh mesh = new Mesh();
            mesh.name = "Road_" + road.definition.roadId;
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCenterLine(RoadSamples road)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            float half = 0.14f;

            for (int i = 0; i < road.points.Count - 1; i++)
            {
                float d = road.distances[i];
                if (d % 11f > 4.6f) continue;

                Vector3 a = road.points[i];
                Vector3 b = road.points[i + 1];
                Vector2 ta = road.tangents[i];
                Vector2 ra = new Vector2(ta.y, -ta.x);
                Vector2 tb = road.tangents[i + 1];
                Vector2 rb = new Vector2(tb.y, -tb.x);
                float lift = 0.085f;

                int start = verts.Count;
                verts.Add(new Vector3(a.x - ra.x * half, a.y + lift, a.z - ra.y * half));
                verts.Add(new Vector3(a.x + ra.x * half, a.y + lift, a.z + ra.y * half));
                verts.Add(new Vector3(b.x - rb.x * half, b.y + lift, b.z - rb.y * half));
                verts.Add(new Vector3(b.x + rb.x * half, b.y + lift, b.z + rb.y * half));
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start + 1); tris.Add(start + 2); tris.Add(start + 3);
            }

            if (verts.Count == 0) return null;
            Mesh mesh = new Mesh();
            mesh.name = "RoadLine_" + road.definition.roadId;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateRoadLineMaterial()
        {
            string path = R01AssetFactory.MaterialRoot + "/M_R01_RoadLine.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.name = "M_R01_RoadLine";
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.78f, 0.70f, 0.42f));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ datos

        private static RoadNetworkDefinition EnsureRoadNetwork()
        {
            RoadNetworkDefinition network = AssetDatabase.LoadAssetAtPath<RoadNetworkDefinition>(RoadAssetPath);
            if (network == null)
            {
                network = ScriptableObject.CreateInstance<RoadNetworkDefinition>();
                AssetDatabase.CreateAsset(network, RoadAssetPath);
            }

            SerializedObject so = new SerializedObject(network);
            SerializedProperty roads = so.FindProperty("roads");
            roads.arraySize = 2;

            SerializedProperty main = roads.GetArrayElementAtIndex(0);
            main.FindPropertyRelative("roadId").stringValue = "R01_Main";
            main.FindPropertyRelative("width").floatValue = 7.5f;
            main.FindPropertyRelative("dirt").boolValue = false;
            Vector2[] mainPoints =
            {
                new Vector2(2048f, 1024f),
                new Vector2(1960f, 1032f),
                P01,
                new Vector2(1700f, 1040f),
                new Vector2(1560f, 1085f),
                new Vector2(1440f, 1135f),
                new Vector2(1290f, 1185f),
                new Vector2(1150f, 1225f),
                P03,
                new Vector2(1000f, 1120f),
                new Vector2(1040f, 1000f),
                new Vector2(1110f, 880f),
                new Vector2(1190f, 780f),
                P02,
                new Vector2(1230f, 780f),
                new Vector2(1140f, 850f),
                new Vector2(1040f, 910f),
                new Vector2(940f, 950f),
                new Vector2(860f, 930f),
                new Vector2(800f, 880f),
                new Vector2(760f, 810f),
                new Vector2(735f, 735f),
                new Vector2(700f, 680f),
                new Vector2(660f, 630f),
                P04
            };
            SetPoints(main.FindPropertyRelative("points"), mainPoints);

            SerializedProperty dirt = roads.GetArrayElementAtIndex(1);
            dirt.FindPropertyRelative("roadId").stringValue = "R01_Canyon";
            dirt.FindPropertyRelative("width").floatValue = 5.2f;
            dirt.FindPropertyRelative("dirt").boolValue = true;
            Vector2[] dirtPoints =
            {
                new Vector2(980f, 1235f),
                new Vector2(890f, 1265f),
                new Vector2(790f, 1310f),
                new Vector2(700f, 1360f),
                new Vector2(620f, 1415f),
                new Vector2(545f, 1470f),
                new Vector2(485f, 1510f),
                P05
            };
            SetPoints(dirt.FindPropertyRelative("points"), dirtPoints);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(network);
            AssetDatabase.SaveAssets();
            return network;
        }

        private static void SetPoints(SerializedProperty property, Vector2[] points)
        {
            property.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++)
                property.GetArrayElementAtIndex(i).vector2Value = points[i];
        }

        private static void UpdateRegionAssets()
        {
            string oldRegion = "Assets/_Project/Data/World/Regions/R_TEST_01.asset";
            string newRegion = "Assets/_Project/Data/World/Regions/R01_Applacian.asset";
            if (AssetDatabase.LoadAssetAtPath<RegionDefinition>(newRegion) == null && AssetDatabase.LoadAssetAtPath<RegionDefinition>(oldRegion) != null)
                AssetDatabase.MoveAsset(oldRegion, newRegion);

            RegionDefinition region = AssetDatabase.LoadAssetAtPath<RegionDefinition>(newRegion);
            if (region == null)
            {
                region = ScriptableObject.CreateInstance<RegionDefinition>();
                AssetDatabase.CreateAsset(region, newRegion);
            }

            SerializedObject rso = new SerializedObject(region);
            rso.FindProperty("regionId").stringValue = "R01";
            rso.FindProperty("displayName").stringValue = "Applacian Restes";
            rso.FindProperty("provisional").boolValue = false;
            rso.FindProperty("worldOrigin").vector2Value = Vector2.zero;
            rso.FindProperty("sizeMeters").vector2Value = new Vector2(WorldSize, WorldSize);
            rso.FindProperty("sectorSize").floatValue = 256f;
            rso.FindProperty("mapAnchorX").floatValue = 0.215f;
            rso.FindProperty("mapAnchorY").floatValue = 0.435f;
            rso.FindProperty("initialState").enumValueIndex = 1;
            rso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(region);

            string oldWorld = "Assets/_Project/Data/World/World_Provisional.asset";
            string newWorld = "Assets/_Project/Data/World/World_NorthHemisphere.asset";
            if (AssetDatabase.LoadAssetAtPath<WorldDefinition>(newWorld) == null && AssetDatabase.LoadAssetAtPath<WorldDefinition>(oldWorld) != null)
                AssetDatabase.MoveAsset(oldWorld, newWorld);

            WorldDefinition world = AssetDatabase.LoadAssetAtPath<WorldDefinition>(newWorld);
            if (world != null)
            {
                SerializedObject wso = new SerializedObject(world);
                wso.FindProperty("worldId").stringValue = "World_NorthHemisphere";
                wso.FindProperty("region").stringValue = "North Hemisphere";
                SerializedProperty regions = wso.FindProperty("regions");
                regions.arraySize = 1;
                regions.GetArrayElementAtIndex(0).objectReferenceValue = region;
                wso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(world);
            }

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureBootstrap()
        {
            Scene evidence = EditorSceneManager.GetActiveScene();
            Scene bootstrap = SceneManager.GetSceneByPath("Assets/_Project/Scenes/00_Bootstrap.unity");
            bool opened = false;
            if (!bootstrap.IsValid() || !bootstrap.isLoaded)
            {
                bootstrap = EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Bootstrap.unity", OpenSceneMode.Additive);
                opened = true;
            }
            try
            {
                GameObject services = GameObject.Find("WorldServices");
                if (services == null)
                {
                    services = new GameObject("WorldServices");
                    SceneManager.MoveGameObjectToScene(services, bootstrap);
                }

                WorldEntryPoint entry = services.GetComponent<WorldEntryPoint>();
                if (entry == null) entry = services.AddComponent<WorldEntryPoint>();

                SerializedObject so = new SerializedObject(entry);
                so.FindProperty("initialRegionScene").stringValue = "R01_Terrain";
                so.FindProperty("loadOnStart").boolValue = true;
                so.FindProperty("spawnXZ").vector2Value = new Vector2(1905f, 1024f);
                so.FindProperty("spawnYaw").floatValue = 270f;
                so.FindProperty("spawnHeightOffset").floatValue = 1.2f;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject cam = GameObject.Find("Main Camera");
                if (cam != null)
                {
                    Camera camera = cam.GetComponent<Camera>();
                    if (camera != null) camera.farClipPlane = 2800f;
                }

                WorldDefinition world = AssetDatabase.LoadAssetAtPath<WorldDefinition>("Assets/_Project/Data/World/World_NorthHemisphere.asset");
                WorldService service = services.GetComponent<WorldService>();
                if (service != null && world != null)
                {
                    SerializedObject wso = new SerializedObject(service);
                    wso.FindProperty("world").objectReferenceValue = world;
                    wso.ApplyModifiedPropertiesWithoutUndo();
                }

                EditorSceneManager.MarkSceneDirty(bootstrap);
                EditorSceneManager.SaveScene(bootstrap);
            }
            finally
            {
                SceneManager.SetActiveScene(evidence);
                if (opened) EditorSceneManager.CloseScene(bootstrap, true);
            }
        }

        private static void ConfigureBuildSettings()
        {
            string bootstrap = "Assets/_Project/Scenes/00_Bootstrap.unity";
            string sandbox = "Assets/_Project/Scenes/SampleScene.unity";
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(bootstrap, true),
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(sandbox, true)
            };
        }

        private static void BuildLighting(Scene scene)
        {
            GameObject sun = new GameObject("Sun");
            SceneManager.MoveGameObjectToScene(sun, scene);
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.91f, 0.78f);
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.9f;

            string profilePath = R01AssetFactory.ArtRoot + "/R01_PostProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) == null)
                AssetDatabase.CopyAsset("Assets/_Project/Settings/SampleSceneProfile.asset", profilePath);
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);

            GameObject volumeObject = new GameObject("Global Volume");
            SceneManager.MoveGameObjectToScene(volumeObject, scene);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;
        }

        private static void ConfigureSceneSettings()
        {
            RenderSettings.sun = GameObject.Find("Sun") != null ? GameObject.Find("Sun").GetComponent<Light>() : null;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.72f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.70f, 0.61f, 0.49f);
            RenderSettings.fogStartDistance = 900f;
            RenderSettings.fogEndDistance = 4200f;

            string skyPath = R01AssetFactory.ArtRoot + "/M_R01_Skybox.mat";
            Shader skyShader = Shader.Find("CyberShooter/SkyGradient");
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(skyShader != null ? skyShader : Shader.Find("Skybox/Procedural"));
                sky.name = "M_R01_Skybox";
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            else if (skyShader != null && sky.shader != skyShader)
            {
                sky.shader = skyShader;
            }

            if (skyShader != null)
            {
                sky.SetColor("_TopColor", new Color(0.16f, 0.31f, 0.58f));
                sky.SetColor("_HorizonColor", new Color(0.74f, 0.63f, 0.50f));
                sky.SetColor("_GroundColor", new Color(0.31f, 0.22f, 0.16f));
                sky.SetColor("_SunColor", new Color(1f, 0.90f, 0.72f));
                sky.SetFloat("_SunSize", 0.022f);
                Light sunLight = RenderSettings.sun;
                if (sunLight != null)
                    sky.SetVector("_SunDirection", -sunLight.transform.forward);
            }
            else
            {
                sky.SetFloat("_AtmosphereThickness", 1.1f);
                sky.SetColor("_SkyTint", new Color(0.46f, 0.58f, 0.78f));
                sky.SetColor("_GroundColor", new Color(0.38f, 0.29f, 0.20f));
                sky.SetFloat("_Exposure", 1.1f);
                sky.SetFloat("_SunSize", 0.045f);
                sky.SetFloat("_SunSizeConvergence", 4f);
            }
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }

        // ------------------------------------------------------------------ utils

        private static float SampleHeight(float[,] h, float worldX, float worldZ)
        {
            float fx = Mathf.Clamp(worldX / WorldSize * (HeightmapRes - 1), 0f, HeightmapRes - 1.001f);
            float fz = Mathf.Clamp(worldZ / WorldSize * (HeightmapRes - 1), 0f, HeightmapRes - 1.001f);
            int x0 = Mathf.FloorToInt(fx);
            int z0 = Mathf.FloorToInt(fz);
            int x1 = Mathf.Min(HeightmapRes - 1, x0 + 1);
            int z1 = Mathf.Min(HeightmapRes - 1, z0 + 1);
            float tx = fx - x0;
            float tz = fz - z0;
            float a = Mathf.Lerp(h[z0, x0], h[z0, x1], tx);
            float b = Mathf.Lerp(h[z1, x0], h[z1, x1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        private static List<Vector2> Densify(Vector2[] points, float step)
        {
            List<Vector2> result = new List<Vector2>();
            if (points.Length < 2) return result;

            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 p0 = points[Mathf.Max(0, i - 1)];
                Vector2 p1 = points[i];
                Vector2 p2 = points[i + 1];
                Vector2 p3 = points[Mathf.Min(points.Length - 1, i + 2)];
                float distance = Vector2.Distance(p1, p2);
                int steps = Mathf.Max(2, Mathf.CeilToInt(distance / step));

                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps;
                    result.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            result.Add(points[points.Length - 1]);
            return result;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static void SmoothElevations(float[] values, int radius, int passes)
        {
            float[] temp = new float[values.Length];
            for (int p = 0; p < passes; p++)
            {
                for (int i = 0; i < values.Length; i++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int j = -radius; j <= radius; j++)
                    {
                        int index = Mathf.Clamp(i + j, 0, values.Length - 1);
                        sum += values[index];
                        count++;
                    }
                    temp[i] = sum / count;
                }
                Array.Copy(temp, values, values.Length);
            }
        }

        private static void LimitGrade(float[] values, float maxGrade)
        {
            for (int i = 1; i < values.Length; i++)
                values[i] = Mathf.Clamp(values[i], values[i - 1] - maxGrade * 4f, values[i - 1] + maxGrade * 4f);
            for (int i = values.Length - 2; i >= 0; i--)
                values[i] = Mathf.Clamp(values[i], values[i + 1] - maxGrade * 4f, values[i + 1] + maxGrade * 4f);
        }

        private static float DistanceToPolyline(Vector2[] points, float x, float z)
        {
            float best = float.MaxValue;
            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[i + 1];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) best = d;
            }
            return best;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float frequency = 1f;
            float normalizer = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * frequency + 31.7f, z * frequency + 17.3f) * amplitude;
                normalizer += amplitude;
                frequency *= 2.03f;
                amplitude *= 0.5f;
            }
            return sum / normalizer;
        }

        private static float Ridged(float x, float z, int octaves)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float frequency = 1f;
            float normalizer = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = Mathf.PerlinNoise(x * frequency + 11.1f, z * frequency + 5.7f);
                sum += (1f - Mathf.Abs(n * 2f - 1f)) * amplitude;
                normalizer += amplitude;
                frequency *= 2.05f;
                amplitude *= 0.5f;
            }
            return sum / normalizer;
        }
    }
}
