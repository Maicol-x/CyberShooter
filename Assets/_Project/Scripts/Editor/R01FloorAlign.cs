#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CyberShooter.World;

namespace CyberShooter.EditorTools
{
    /// <summary>
    /// Alinea el PisoBasico de R01_Terrain con el nivel de las bases de los edificios,
    /// y ajusta el spawn del jugador en 00_Bootstrap para que caiga SOBRE el piso.
    /// Menu: CyberShooter/Test/Alinear Piso con Edificios
    /// </summary>
    public static class R01FloorAlign
    {
        private const string R01ScenePath = "Assets/_Project/Scenes/World/R01_Applacian/R01_Terrain.unity";
        private const string BootstrapScenePath = "Assets/_Project/Scenes/00_Bootstrap.unity";
        private const string FloorName = "PisoBasico";

        // Grupos de escenografia que NO definen el nivel de piso de los edificios.
        private static readonly string[] ExcludedRoots =
        {
            "PisoBasico", "R01_Backdrop", "R01_MountainRing", "R01_Boundary", "Main Camera", "Sun",
        };

        [MenuItem("CyberShooter/Test/Completar R01 para Play (Camara + Jugador)")]
        public static void CompleteR01ForPlay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[R01FloorAlign] No se puede editar en Play Mode.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);

            // Altura actual del piso.
            GameObject floor = GameObject.Find(FloorName);
            float floorTop = 0f;
            if (floor != null && floor.TryGetComponent(out Collider floorCol)) floorTop = floorCol.bounds.max.y;

            Vector3 spawnPos = new Vector3(1905f, floorTop + 1.2f, 1024f);
            Quaternion spawnRot = Quaternion.Euler(0f, 270f, 0f);

            // --- Jugador ---
            Transform existingPlayer = null;
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (go.CompareTag("Player")) { existingPlayer = go.transform; break; }
            }

            if (existingPlayer == null)
            {
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Prefabs/Player/PF_Player.prefab");
                if (playerPrefab == null)
                {
                    Debug.LogError("[R01FloorAlign] No se encontro el prefab PF_Player.prefab");
                }
                else
                {
                    GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
                    player.transform.SetPositionAndRotation(spawnPos, spawnRot);
                    Undo.RegisterCreatedObjectUndo(player, "Spawn Player R01");
                    Debug.Log("[R01FloorAlign] Jugador instanciado en " + player.transform.position.ToString("F2"));
                }
            }
            else
            {
                RepositionPlayer(existingPlayer, spawnPos, spawnRot);
            }

            // --- Camara ---
            Camera existingCamera = Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
            if (existingCamera == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                camObj.transform.SetPositionAndRotation(
                    spawnPos + new Vector3(0f, 1.6f, -3.2f), spawnRot);

                Camera cam = camObj.AddComponent<Camera>();
                cam.farClipPlane = 2800f;
                cam.fieldOfView = 60f;
                camObj.AddComponent<AudioListener>();
                camObj.AddComponent<CameraShake>();
                camObj.AddComponent<ThirdPersonCameraController>();
                camObj.AddComponent<CyberShooter.World.StandaloneSceneCamera>();
                Undo.RegisterCreatedObjectUndo(camObj, "Camera R01");
                Debug.Log("[R01FloorAlign] Main Camera creada siguiendo al jugador.");
            }
            else
            {
                Debug.Log("[R01FloorAlign] Ya existia una camara: " + existingCamera.gameObject.name);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[R01FloorAlign] R01 listo para jugar directo (camara + jugador).");
        }

        private static void RepositionPlayer(Transform player, Vector3 pos, Quaternion rot)
        {
            player.SetPositionAndRotation(pos, rot);
            Debug.Log("[R01FloorAlign] Jugador existente reubicado en el spawn.");
        }

        [MenuItem("CyberShooter/Test/Abrir R01_Terrain")]
        public static void OpenR01Scene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);
            SceneView.lastActiveSceneView?.Frame(new Bounds(new Vector3(1024f, 12f, 1024f), Vector3.one * 120f), false);
        }

        [MenuItem("CyberShooter/Test/Bajar Moto al Piso")]
        public static void DropMotorcycle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);
            GameObject floor = GameObject.Find(FloorName);
            float top = 0f;
            if (floor != null && floor.TryGetComponent(out Collider col)) top = col.bounds.max.y;

            int moved = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.name.Contains("Motorcycle")) continue;
                if (root.TryGetComponent(out Collider bikeCol))
                {
                    Vector3 pos = root.transform.position;
                    root.transform.position = new Vector3(pos.x, pos.y - (bikeCol.bounds.min.y - top), pos.z);
                    moved++;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[R01FloorAlign] {moved} moto(s) apoyadas sobre el piso (y={top:F3}).");
        }

        [MenuItem("CyberShooter/Test/Salir de Play Mode")]
        public static void ExitPlayMode()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[R01FloorAlign] Saliendo de Play Mode (sin camara renderizando era inutil quedarse ahi).");
            }
        }

        [MenuItem("CyberShooter/Test/Alinear Piso con Edificios")]
        public static void AlignFloor()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[R01FloorAlign] No se puede editar en Play Mode.");
                return;
            }

            if (!File.Exists(R01ScenePath))
            {
                Debug.LogError("[R01FloorAlign] No existe la escena: " + R01ScenePath);
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);
            GameObject floor = GameObject.Find(FloorName);
            if (floor == null)
            {
                Debug.LogError("[R01FloorAlign] No se encontro el objeto " + FloorName + " en la escena.");
                return;
            }

            // Nivel inferior real de cada grupo (min del bounds de sus renderers).
            Dictionary<string, float> rootMins = new Dictionary<string, float>();
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>())
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;

                GameObject root = FindRoot(renderer.gameObject);
                if (root == null || root.name == FloorName || IsExcluded(root.name)) continue;

                float bottom = renderer.bounds.min.y;
                if (!rootMins.TryGetValue(root.name, out float current) || bottom < current)
                {
                    rootMins[root.name] = bottom;
                }
            }

            // Solo cuentan grupos de contenido/POIs/rutas: nivel base = el MINIMO de esos grupos.
            float chosenTop = 0f;
            bool found = false;
            foreach (KeyValuePair<string, float> entry in rootMins)
            {
                float top = entry.Value;
                if (!found || top < chosenTop)
                {
                    chosenTop = top;
                    found = true;
                }
                Debug.Log($"[R01FloorAlign] {entry.Key}: base inferior en y={entry.Value:F3}");
            }

            if (!found)
            {
                Debug.LogWarning("[R01FloorAlign] No se detectaron edificios; piso se mantiene en y=0.05.");
                chosenTop = 0f;
            }

            // Cubo scale.y = 2 -> mitad = 1; la cara superior debe quedar en chosenTop.
            Vector3 position = floor.transform.position;
            floor.transform.position = new Vector3(position.x, chosenTop - 0.01f - 1f, position.z);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[R01FloorAlign] Piso alineado: cara superior en y={chosenTop - 0.01f:F3} " +
                      $"(nivel del edificio mas bajo de {rootMins.Count} grupos).");

            if (found)
            {
                AdjustBootstrapSpawn(chosenTop);
            }
        }

        private static void AdjustBootstrapSpawn(float floorTop)
        {
            if (!File.Exists(BootstrapScenePath)) return;

            Scene bootstrap = EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
            WorldEntryPoint entry = Object.FindAnyObjectByType<WorldEntryPoint>();
            if (entry == null)
            {
                Debug.LogWarning("[R01FloorAlign] No hay WorldEntryPoint en el Bootstrap.");
                return;
            }

            // Sin Terrain, WorldEntryPoint usa y=0 + offset -> offset = altura del piso + margen.
            SerializedObject so = new SerializedObject(entry);
            so.FindProperty("spawnHeightOffset").floatValue = floorTop + 1.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(bootstrap);
            EditorSceneManager.SaveScene(bootstrap);
            Debug.Log($"[R01FloorAlign] spawnHeightOffset del Bootstrap ajustado a {floorTop + 1.5f:F3}.");
        }

        private static GameObject FindRoot(GameObject obj)
        {
            Transform current = obj.transform;
            while (current.parent != null) current = current.parent;
            return current.gameObject;
        }

        private static bool IsExcluded(string rootName)
        {
            foreach (string excluded in ExcludedRoots)
            {
                if (rootName.Contains(excluded)) return true;
            }
            return false;
        }
    }
}
#endif
