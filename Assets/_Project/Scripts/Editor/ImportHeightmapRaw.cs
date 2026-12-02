using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CyberShooter.World.EditorTools
{
    /// <summary>
    /// Importa un heightmap .raw (2049x2049, 16-bit little endian, como el de
    /// Downloads/CyberShooter_Heightmap_From_Reference_2049.raw) y lo pinta
    /// sobre el Terrain activo o crea uno nuevo.
    ///
    /// Menu: CyberShooter/Terrain/Import Heightmap from RAW
    /// </summary>
    public static class ImportHeightmapRaw
    {
        private const string RawPath = @"C:\Users\maico\Downloads\CyberShooter_Heightmap_From_Reference_2049.raw";
        private const int Size = 2049;

        // Tamaño del mundo en metros (coherente con R01 actual).
        private const float WorldSize = 2048f;
        private const float TerrainHeight = 300f;

        [MenuItem("CyberShooter/Terrain/Import Heightmap from RAW")]
        public static void Import()
        {
            if (!File.Exists(RawPath))
            {
                EditorUtility.DisplayDialog("Import Heightmap", "No se encontró el archivo:\n" + RawPath, "OK");
                return;
            }

            byte[] bytes = File.ReadAllBytes(RawPath);
            if (bytes.Length != Size * Size * 2)
            {
                EditorUtility.DisplayDialog("Import Heightmap",
                    "Tamaño inesperado: " + bytes.Length + " bytes. Esperado: " + (Size * Size * 2), "OK");
                return;
            }

            // Leer 16-bit little endian -> normalizar 0..1
            float[,] heights = new float[Size, Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int i = (y * Size + x) * 2;
                    ushort raw = (ushort)(bytes[i] | (bytes[i + 1] << 8));
                    heights[y, x] = raw / 65535f;
                }
            }

            // Buscar o crear TerrainData
            Terrain terrain = Terrain.activeTerrain;
            TerrainData td;
            if (terrain != null && terrain.terrainData != null)
            {
                td = terrain.terrainData;
                Debug.Log("[ImportHeightmap] Usando Terrain existente: " + terrain.name);
            }
            else
            {
                td = new TerrainData();
                GameObject go = Terrain.CreateTerrainGameObject(td);
                go.name = "Imported_Heightmap_Terrain";
                terrain = go.GetComponent<Terrain>();
                Debug.Log("[ImportHeightmap] Terrain nuevo creado: " + go.name);
            }

            // Aplicar tamaño y resolución
            td.size = new Vector3(WorldSize, TerrainHeight, WorldSize);
            td.heightmapResolution = Size;

            // Escribir heightmap (Unity usa [y, x] y origen abajo-izquierda;
            // el .raw viene con origen arriba-izquierda, por lo que se invierte Y).
            float[,] flipped = new float[Size, Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    flipped[Size - 1 - y, x] = heights[y, x];
                }
            }

            td.SetHeights(0, 0, flipped);

            // Generar splatmap por altura (biomas automáticos)
            ApplySplatmapByHeight(td);

            EditorUtility.SetDirty(td);
            AssetDatabase.SaveAssets();
            Debug.Log("[ImportHeightmap] Heightmap importado y biomas asignados.");
            EditorUtility.DisplayDialog("Import Heightmap", "Importación completada.\nAltura máxima: " + TerrainHeight + " m", "OK");
        }

        private static void ApplySplatmapByHeight(TerrainData td)
        {
            TerrainLayer[] layers = td.terrainLayers;
            if (layers == null || layers.Length == 0)
            {
                // Fallback: usar la capa por defecto si no hay terrainLayers asignadas.
                Debug.LogWarning("[ImportHeightmap] No hay TerrainLayers asignadas. Splatmap omitido.");
                return;
            }

            int alphaRes = td.alphamapResolution;
            float[,,] splat = new float[alphaRes, alphaRes, layers.Length];

            for (int y = 0; y < alphaRes; y++)
            {
                for (int x = 0; x < alphaRes; x++)
                {
                    // Muestrear altura normalizada (0..1) en esa posición.
                    float hx = x / (float)(alphaRes - 1);
                    float hy = y / (float)(alphaRes - 1);
                    float height = td.GetInterpolatedHeight(hx, hy) / TerrainHeight;

                    // Biomas por altura:
                    // 0.00-0.25: Dirt (llanuras/bajas)
                    // 0.25-0.50: DryGrass (sabana)
                    // 0.50-0.75: Gravel (colinas/pedregal)
                    // 0.75-1.00: RedRock (montaña/cima)
                    float t0 = Mathf.Clamp01((height - 0.00f) / 0.25f);
                    float t1 = Mathf.Clamp01((height - 0.25f) / 0.25f);
                    float t2 = Mathf.Clamp01((height - 0.50f) / 0.25f);
                    float t3 = Mathf.Clamp01((height - 0.75f) / 0.25f);

                    float[] w = new float[] { 1f - t0, t0 * (1f - t1), t1 * (1f - t2), t2 * (1f - t3) };
                    if (layers.Length > 3) w[3] = t3;

                    float sum = 0f;
                    for (int i = 0; i < layers.Length && i < w.Length; i++) sum += w[i];
                    if (sum > 0f)
                    {
                        for (int i = 0; i < layers.Length && i < w.Length; i++)
                            splat[y, x, i] = w[i] / sum;
                    }
                    else
                    {
                        splat[y, x, 0] = 1f;
                    }
                }
            }

            td.SetAlphamaps(0, 0, splat);
        }
    }
}
