#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.EditorTools
{
    /// <summary>
    /// Anade un piso basico gris DENTRO de R01_Terrain,
    /// Por defecto NO borra nada del mapa; si quieres reemplazar el terreno entero
    /// activa 'quitarTerreno' en el Inspector del menu ( parametros en codigo).
    /// Menu: CyberShooter/Test/Piso Gris en R01
    /// </summary>
    public static class R01BasicFloorFix
    {
        private const string R01ScenePath = "Assets/_Project/Scenes/World/R01_Applacian/R01_Terrain.unity";
        private const string FloorName = "PisoBasico";

        // Area de los POIs de R01: x 455..1840, z 585..1515 -> centro y tamano con margen.
        private static readonly Vector3 FloorCenter = new Vector3(1024f, 0f, 1024f);
        private static readonly Vector3 FloorSize = new Vector3(2048f, 2f, 2048f);

        [MenuItem("CyberShooter/Test/Piso Gris en R01")]
        public static void AddFloorToR01()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[R01BasicFloorFix] No se puede editar en Play Mode.");
                return;
            }

            if (!File.Exists(R01ScenePath))
            {
                Debug.LogError("[R01BasicFloorFix] No existe la escena: " + R01ScenePath);
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);

            // Idempotencia: borrar piso anterior con el mismo nombre.
            GameObject previous = GameObject.Find(FloorName);
            if (previous != null)
            {
                Undo.DestroyObjectImmediate(previous);
            }

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = FloorName;

            // Detecta la altura minima del terreno para apoyar el piso en el punto mas bajo.
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            float topY = 0f;
            if (terrain != null)
            {
                Vector3 tPos = terrain.transform.position;
                TerrainData data = terrain.terrainData;
                float min = float.MaxValue;
                for (int ix = 0; ix <= 4; ix++)
                {
                    for (int iz = 0; iz <= 4; iz++)
                    {
                        float x = tPos.x + Mathf.Lerp(0f, data.size.x, ix / 4f);
                        float z = tPos.z + Mathf.Lerp(0f, data.size.z, iz / 4f);
                        float h = terrain.SampleHeight(new Vector3(x, 0f, z));
                        if (h < min) min = h;
                    }
                }
                topY = min;
                Debug.Log($"[R01BasicFloorFix] Terreno detectado; altura minima = {min:F2}");
            }
            else
            {
                Debug.Log("[R01BasicFloorFix] Sin Terreno en la escena; piso en y=0.");
            }

            // La cara superior del cubo queda en topY + 0.05 (scale.y = 2 -> mitad = 1).
            floor.transform.localScale = FloorSize;
            floor.transform.position = new Vector3(
                FloorCenter.x,
                topY + 0.05f - 1f,
                FloorCenter.z);
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[R01BasicFloorFix] Piso gris anadido a R01_Terrain: {FloorSize.x}x{FloorSize.z} m centrado en ({FloorCenter.x}, {FloorCenter.z}), cara superior en y={topY + 0.05f:F2}.");
        }

        [MenuItem("CyberShooter/Test/Quitar Piso de R01")]
        public static void RemoveFloorFromR01()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(R01ScenePath)) return;

            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);
            GameObject floor = GameObject.Find(FloorName);
            if (floor == null)
            {
                Debug.Log("[R01BasicFloorFix] No hay piso que quitar.");
                return;
            }

            Undo.DestroyObjectImmediate(floor);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[R01BasicFloorFix] Piso eliminado de R01_Terrain.");
        }
    }
}
#endif