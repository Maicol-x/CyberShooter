using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CyberShooter.World.EditorTools
{
    /// <summary>
    /// Genera los recursos visuales base de R01: texturas de terreno, capas,
    /// materiales, mallas de rocas/arboles y materiales de estructuras.
    /// Todo es determinista y se puede regenerar desde el menu.
    /// </summary>
    public static class R01AssetFactory
    {
        public const string ArtRoot = "Assets/_Project/Art/World/R01";
        public const string TextureRoot = ArtRoot + "/Textures";
        public const string TerrainLayerRoot = ArtRoot + "/TerrainLayers";
        public const string MaterialRoot = ArtRoot + "/Materials";
        public const string MeshRoot = ArtRoot + "/Meshes";

        public static TerrainLayer RedRock;
        public static TerrainLayer Dirt;
        public static TerrainLayer DryGrass;
        public static TerrainLayer Gravel;

        public static Material Rock;
        public static Material Asphalt;
        public static Material DirtRoad;
        public static Material Concrete;
        public static Material ConcreteDark;
        public static Material Metal;
        public static Material MetalDark;
        public static Material Rust;
        public static Material Yellow;
        public static Material Red;
        public static Material EmissiveCyan;
        public static Material EmissiveWarm;
        public static Material Wood;
        public static Material Foliage;
        public static Material Bark;

        public static Mesh[] Rocks;
        public static Mesh Conifer;
        public static Mesh DeadTree;
        public static Mesh Shrub;

        public static void BuildAll()
        {
            EnsureFolder("Assets/_Project/Art");
            EnsureFolder("Assets/_Project/Art/World");
            EnsureFolder(ArtRoot);
            EnsureFolder(TextureRoot);
            EnsureFolder(TerrainLayerRoot);
            EnsureFolder(MaterialRoot);
            EnsureFolder(MeshRoot);

            Texture2D rockAlbedo = CreateAlbedo("T_R01_RedRock", 512, new Color(0.30f, 0.12f, 0.07f), new Color(0.56f, 0.27f, 0.15f), 0.018f, 7, true);
            Texture2D rockNormal = CreateNormal("T_R01_RedRock_N", 512, 0.045f, 11, 1.5f);
            Texture2D dirtAlbedo = CreateAlbedo("T_R01_Dirt", 512, new Color(0.34f, 0.24f, 0.15f), new Color(0.53f, 0.38f, 0.24f), 0.028f, 17, false);
            Texture2D dirtNormal = CreateNormal("T_R01_Dirt_N", 512, 0.06f, 19, 0.9f);
            Texture2D grassAlbedo = CreateAlbedo("T_R01_DryGrass", 512, new Color(0.16f, 0.20f, 0.09f), new Color(0.34f, 0.35f, 0.16f), 0.05f, 27, false);
            Texture2D grassNormal = CreateNormal("T_R01_DryGrass_N", 512, 0.08f, 29, 0.6f);
            Texture2D gravelAlbedo = CreateAlbedo("T_R01_Gravel", 512, new Color(0.24f, 0.23f, 0.21f), new Color(0.38f, 0.36f, 0.32f), 0.10f, 37, false);
            Texture2D gravelNormal = CreateNormal("T_R01_Gravel_N", 512, 0.09f, 41, 1.0f);
            Texture2D concreteAlbedo = CreateAlbedo("T_R01_Concrete", 512, new Color(0.28f, 0.27f, 0.25f), new Color(0.50f, 0.48f, 0.44f), 0.013f, 51, false);
            Texture2D asphaltAlbedo = CreateAsphalt("T_R01_Asphalt", 512);
            Texture2D asphaltNormal = CreateNormal("T_R01_Asphalt_N", 512, 0.10f, 43, 0.4f);

            RedRock = CreateTerrainLayer("TL_R01_RedRock", rockAlbedo, rockNormal, 14f, 0f);
            Dirt = CreateTerrainLayer("TL_R01_Dirt", dirtAlbedo, dirtNormal, 10f, 0f);
            DryGrass = CreateTerrainLayer("TL_R01_DryGrass", grassAlbedo, grassNormal, 9f, 0f);
            Gravel = CreateTerrainLayer("TL_R01_Gravel", gravelAlbedo, gravelNormal, 7f, 0f);

            Rock = CreateMaterial("M_R01_Rock", new Color(0.52f, 0.30f, 0.20f), 0f, 0.02f, rockAlbedo, new Vector2(2f, 2f));
            Asphalt = CreateMaterial("M_R01_Asphalt", new Color(0.16f, 0.16f, 0.17f), 0f, 0.08f, asphaltAlbedo, new Vector2(1f, 1f));
            Asphalt.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            DirtRoad = CreateMaterial("M_R01_DirtRoad", new Color(0.46f, 0.35f, 0.24f), 0f, 0.02f, dirtAlbedo, new Vector2(1f, 1f));
            Concrete = CreateMaterial("M_R01_Concrete", new Color(0.72f, 0.70f, 0.66f), 0f, 0.05f, concreteAlbedo, new Vector2(2f, 2f));
            ConcreteDark = CreateMaterial("M_R01_ConcreteDark", new Color(0.42f, 0.41f, 0.39f), 0f, 0.04f, concreteAlbedo, new Vector2(2f, 2f));
            Metal = CreateMaterial("M_R01_Metal", new Color(0.47f, 0.49f, 0.51f), 0.65f, 0.35f, null, Vector2.one);
            MetalDark = CreateMaterial("M_R01_MetalDark", new Color(0.22f, 0.23f, 0.25f), 0.55f, 0.30f, null, Vector2.one);
            Rust = CreateMaterial("M_R01_Rust", new Color(0.34f, 0.17f, 0.09f), 0.15f, 0.10f, null, Vector2.one);
            Yellow = CreateMaterial("M_R01_SafetyYellow", new Color(0.78f, 0.58f, 0.08f), 0.10f, 0.30f, null, Vector2.one);
            Red = CreateMaterial("M_R01_SafetyRed", new Color(0.55f, 0.13f, 0.10f), 0.10f, 0.25f, null, Vector2.one);
            EmissiveCyan = CreateEmissive("M_R01_EmissiveCyan", new Color(0.20f, 0.85f, 1f), 4.5f);
            EmissiveWarm = CreateEmissive("M_R01_EmissiveWarm", new Color(1f, 0.62f, 0.25f), 5f);
            Wood = CreateMaterial("M_R01_Wood", new Color(0.34f, 0.24f, 0.16f), 0f, 0.10f, null, Vector2.one);
            Foliage = CreateMaterial("M_R01_Foliage", new Color(0.19f, 0.26f, 0.14f), 0f, 0.12f, null, Vector2.one);
            Bark = CreateMaterial("M_R01_Bark", new Color(0.22f, 0.16f, 0.11f), 0f, 0.08f, null, Vector2.one);

            Rocks = new Mesh[3];
            Rocks[0] = BuildRockMesh("SM_R01_Rock_A", 101, 1.0f, 14, 10);
            Rocks[1] = BuildRockMesh("SM_R01_Rock_B", 211, 1.0f, 12, 9);
            Rocks[2] = BuildRockMesh("SM_R01_Rock_C", 307, 1.0f, 16, 11);
            Conifer = BuildConiferMesh("SM_R01_Conifer");
            DeadTree = BuildDeadTreeMesh("SM_R01_DeadTree");
            Shrub = BuildShrubMesh("SM_R01_Shrub");

            AssetDatabase.SaveAssets();
            Debug.Log("[R01AssetFactory] Recursos base generados en " + ArtRoot);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Texture2D CreateAlbedo(string name, int size, Color a, Color b, float frequency, int seed, bool strata)
        {
            string path = TextureRoot + "/" + name + ".png";
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];
            float ox = seed * 13.17f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / size;
                    float ny = (float)y / size;
                    float n = Mathf.PerlinNoise(ox + nx * 7f, ox + ny * 7f) * 0.55f
                            + Mathf.PerlinNoise(ox + 4f + nx * 19f, ox + 4f + ny * 19f) * 0.30f
                            + Mathf.PerlinNoise(ox + 9f + nx * 53f, ox + 9f + ny * 53f) * 0.15f;
                    if (strata)
                    {
                        float band = Mathf.Sin((ny * 8f + n * 1.8f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        n = Mathf.Lerp(n, band, 0.35f);
                    }
                    Color c = Color.Lerp(a, b, Mathf.Clamp01(n * 1.15f));
                    float grain = (Mathf.PerlinNoise(ox + nx * 120f, ox + ny * 120f) - 0.5f) * 0.10f;
                    // El canal alpha de la textura actua como mascara de brillo
                    // en los shaders de terreno de Unity. Debe ir a 0 o el
                    // terreno se ve plastico/mojado.
                    c.a = 0f;
                    c.r = Mathf.Clamp01(c.r + grain);
                    c.g = Mathf.Clamp01(c.g + grain);
                    c.b = Mathf.Clamp01(c.b + grain);
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            SaveTexture(tex, path, false);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D CreateAsphalt(string name, int size)
        {
            string path = TextureRoot + "/" + name + ".png";
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / size;
                    float ny = (float)y / size;
                    float fine = Mathf.PerlinNoise(nx * 180f, ny * 180f);
                    float coarse = Mathf.PerlinNoise(nx * 9f, ny * 9f);
                    float v = 0.10f + fine * 0.06f + coarse * 0.04f;
                    if (fine > 0.78f) v += 0.04f;
                    pixels[y * size + x] = new Color(v, v, v * 1.02f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            SaveTexture(tex, path, false);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D CreateNormal(string name, int size, float frequency, int seed, float strength)
        {
            string path = TextureRoot + "/" + name + ".png";
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            float[,] h = new float[size, size];
            float ox = seed * 7.31f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (float)x / size;
                    float ny = (float)y / size;
                    h[y, x] = Mathf.PerlinNoise(ox + nx * 18f, ox + ny * 18f) * 0.55f
                            + Mathf.PerlinNoise(ox + 3f + nx * 47f, ox + 3f + ny * 47f) * 0.30f
                            + Mathf.PerlinNoise(ox + 8f + nx * 110f, ox + 8f + ny * 110f) * 0.15f;
                }
            }
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int xl = (x - 1 + size) % size;
                    int xr = (x + 1) % size;
                    int yd = (y - 1 + size) % size;
                    int yu = (y + 1) % size;
                    float dx = (h[y, xr] - h[y, xl]) * strength;
                    float dy = (h[yu, x] - h[yd, x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            SaveTexture(tex, path, true);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void SaveTexture(Texture2D tex, string assetPath, bool normalMap)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private static TerrainLayer CreateTerrainLayer(string name, Texture2D albedo, Texture2D normal, float tile, float smoothness)
        {
            string path = TerrainLayerRoot + "/" + name + ".terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = albedo;
            layer.normalMapTexture = normal;
            layer.tileSize = new Vector2(tile, tile);
            layer.metallic = 0f;
            layer.smoothness = smoothness;
            layer.normalScale = 0.45f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness, Texture2D texture, Vector2 tiling)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (texture != null)
            {
                mat.SetTexture("_BaseMap", texture);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissive(string name, Color color, float intensity)
        {
            Material mat = CreateMaterial(name, color * 0.5f, 0f, 0.5f, null, Vector2.one);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * intensity);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh BuildRockMesh(string name, int seed, float size, int segments, int rings)
        {
            string path = MeshRoot + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = name;
                AssetDatabase.CreateAsset(mesh, path);
            }

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            float ox = seed * 0.13f;

            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float phi = v * Mathf.PI;
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    float n = Mathf.PerlinNoise(ox + dir.x * 2.1f + 5f, ox + dir.z * 2.1f + 5f) * 0.55f
                            + Mathf.PerlinNoise(ox + dir.x * 5.3f, ox + dir.z * 5.3f) * 0.30f
                            + Mathf.PerlinNoise(ox + dir.x * 11f, ox + dir.y * 11f) * 0.15f;
                    float radius = size * (0.72f + n * 0.55f);
                    Vector3 p = dir * radius;
                    // Base plana: la roca se apoya en el terreno sin flotar.
                    if (p.y < -size * 0.25f) p.y = -size * 0.25f + (p.y + size * 0.25f) * 0.15f;
                    verts.Add(p);
                    uvs.Add(new Vector2(u * 2f, v * 2f));

                    if (r < rings && s < segments)
                    {
                        int i0 = r * (segments + 1) + s;
                        int i1 = i0 + 1;
                        int i2 = i0 + segments + 1;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i1); tris.Add(i2);
                        tris.Add(i1); tris.Add(i3); tris.Add(i2);
                    }
                }
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh BuildConiferMesh(string name)
        {
            string path = MeshRoot + "/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            MeshBuilder mb = new MeshBuilder();
            mb.AddCylinder(Vector3.zero, 0.16f, 2.2f, 7, 0, false);
            mb.AddCone(new Vector3(0f, 1.4f, 0f), 1.45f, 3.2f, 9, 1);
            mb.AddCone(new Vector3(0f, 2.9f, 0f), 1.15f, 2.9f, 9, 1);
            mb.AddCone(new Vector3(0f, 4.3f, 0f), 0.82f, 2.5f, 9, 1);
            Mesh mesh = mb.Build(name, 2);
            if (existing != null)
            {
                existing.Clear();
                existing.SetVertices(new List<Vector3>(mesh.vertices));
                existing.SetNormals(new List<Vector3>(mesh.normals));
                existing.SetUVs(0, new List<Vector2>(mesh.uv));
                existing.subMeshCount = 2;
                existing.SetTriangles(mesh.GetTriangles(0), 0);
                existing.SetTriangles(mesh.GetTriangles(1), 1);
                existing.RecalculateBounds();
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh BuildDeadTreeMesh(string name)
        {
            string path = MeshRoot + "/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            MeshBuilder mb = new MeshBuilder();
            mb.AddCylinder(Vector3.zero, 0.20f, 3.4f, 6, 0, false);
            mb.AddCylinder(new Vector3(0.1f, 2.4f, 0f), 0.10f, 1.8f, 5, 0, false, Quaternion.Euler(0f, 0f, 38f));
            mb.AddCylinder(new Vector3(-0.05f, 2.7f, 0.1f), 0.09f, 1.5f, 5, 0, false, Quaternion.Euler(-28f, 0f, -42f));
            mb.AddCylinder(new Vector3(0f, 3.1f, -0.05f), 0.07f, 1.1f, 5, 0, false, Quaternion.Euler(24f, 0f, 8f));
            Mesh mesh = mb.Build(name, 1);
            if (existing != null)
            {
                existing.Clear();
                existing.SetVertices(new List<Vector3>(mesh.vertices));
                existing.SetNormals(new List<Vector3>(mesh.normals));
                existing.SetUVs(0, new List<Vector2>(mesh.uv));
                existing.SetTriangles(mesh.GetTriangles(0), 0);
                existing.RecalculateBounds();
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh BuildShrubMesh(string name)
        {
            string path = MeshRoot + "/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            MeshBuilder mb = new MeshBuilder();
            mb.AddSphere(new Vector3(0f, 0.35f, 0f), new Vector3(0.55f, 0.45f, 0.55f), 8, 6, 0, 0.55f, 3);
            mb.AddSphere(new Vector3(0.28f, 0.30f, 0.12f), new Vector3(0.38f, 0.32f, 0.38f), 7, 5, 0, 0.6f, 8);
            mb.AddSphere(new Vector3(-0.18f, 0.26f, -0.18f), new Vector3(0.34f, 0.28f, 0.34f), 7, 5, 0, 0.6f, 13);
            Mesh mesh = mb.Build(name, 1);
            if (existing != null)
            {
                existing.Clear();
                existing.SetVertices(new List<Vector3>(mesh.vertices));
                existing.SetNormals(new List<Vector3>(mesh.normals));
                existing.SetUVs(0, new List<Vector2>(mesh.uv));
                existing.SetTriangles(mesh.GetTriangles(0), 0);
                existing.RecalculateBounds();
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }

    /// <summary>Constructor de mallas simple para props y vegetacion.</summary>
    public class MeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int>[] _tris = { new List<int>(), new List<int>() };

        public void AddCylinder(Vector3 baseCenter, float radius, float height, int sides, int submesh, bool cap, Quaternion? rotation = null)
        {
            Quaternion rot = rotation ?? Quaternion.identity;
            int start = _v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Add(baseCenter + rot * (dir * radius), rot * Vector3.up, new Vector2((float)i / sides, 0f));
                Add(baseCenter + rot * (dir * radius + Vector3.up * height), rot * Vector3.up, new Vector2((float)i / sides, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int b = start + i * 2;
                _tris[submesh].Add(b); _tris[submesh].Add(b + 2); _tris[submesh].Add(b + 1);
                _tris[submesh].Add(b + 1); _tris[submesh].Add(b + 2); _tris[submesh].Add(b + 3);
            }
            if (cap)
            {
                int c = _v.Count;
                Add(baseCenter + rot * (Vector3.up * height), rot * Vector3.up, new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= sides; i++)
                {
                    float a = (float)i / sides * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Add(baseCenter + rot * (dir * radius + Vector3.up * height), rot * Vector3.up, new Vector2(dir.x * 0.5f + 0.5f, dir.z * 0.5f + 0.5f));
                }
                for (int i = 0; i < sides; i++)
                {
                    _tris[submesh].Add(c); _tris[submesh].Add(c + 1 + i); _tris[submesh].Add(c + 2 + i);
                }
            }
        }

        public void AddCone(Vector3 baseCenter, float radius, float height, int sides, int submesh)
        {
            int start = _v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Add(baseCenter + dir * radius, Vector3.up, new Vector2((float)i / sides, 0f));
            }
            int tip = _v.Count;
            Add(baseCenter + Vector3.up * height, Vector3.up, new Vector2(0.5f, 1f));
            for (int i = 0; i < sides; i++)
            {
                _tris[submesh].Add(start + i); _tris[submesh].Add(tip); _tris[submesh].Add(start + i + 1);
            }
        }

        public void AddSphere(Vector3 center, Vector3 radii, int segments, int rings, int submesh, float noise, int seed)
        {
            int start = _v.Count;
            float ox = seed * 0.37f;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float phi = v * Mathf.PI;
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    float n = 1f + (Mathf.PerlinNoise(ox + dir.x * 3f, ox + dir.z * 3f) - 0.5f) * noise;
                    Vector3 p = center + Vector3.Scale(dir, radii) * n;
                    Add(p, dir, new Vector2(u, v));
                    if (r < rings && s < segments)
                    {
                        int i0 = start + r * (segments + 1) + s;
                        int i1 = i0 + 1;
                        int i2 = i0 + segments + 1;
                        int i3 = i2 + 1;
                        _tris[submesh].Add(i0); _tris[submesh].Add(i1); _tris[submesh].Add(i2);
                        _tris[submesh].Add(i1); _tris[submesh].Add(i3); _tris[submesh].Add(i2);
                    }
                }
            }
        }

        public Mesh Build(string name, int submeshCount)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n.Count == _v.Count ? _n : null);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = submeshCount;
            for (int i = 0; i < submeshCount; i++) mesh.SetTriangles(_tris[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(p);
            _n.Add(n);
            _uv.Add(uv);
        }
    }
}
