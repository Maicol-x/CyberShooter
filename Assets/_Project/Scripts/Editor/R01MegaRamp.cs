#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.EditorTools
{
    /// <summary>
    /// Construye una MEGA RAMPA en R01_Terrain para probar la fisica de la moto:
    /// caidas, suspension, caballito en el aire, choques y aterrizajes.
    /// Layout local (la moto aparece mirando a -X, la rampa sube hacia -X):
    ///
    ///   [Aproximacion 24m] -> [Inclinado 46m a 32 grados] -> [Plataforma 18m, ~24m de altura]
    ///   -> [Salto] -> [Aterrizaje 120m] -> [Piramide de cajas crash-test]
    ///
    /// Menu: CyberShooter/Test/Construir Mega Rampa
    /// </summary>
    public static class R01MegaRamp
    {
        private const string R01ScenePath = "Assets/_Project/Scenes/World/R01_Applacian/R01_Terrain.unity";
        private const string FloorName = "PisoBasico";
        private const string RampRootName = "MegaRampa";
        private const float FloorTopFallback = 11.94f;

        private const float SlopeAngle = 32f;
        private const float SlopeLength = 46f;
        private const float TrackWidth = 16f;
        private const float ApproachLength = 24f;
        private const float TopPlatformLength = 18f;
        private const float LandingGap = 18f;
        private const float LandingLength = 120f;
        private const float PlateThickness = 1f;

        [MenuItem("CyberShooter/Test/Quitar Mega Rampa")]
        public static void Remove()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);
            GameObject root = GameObject.Find(RampRootName);
            if (root == null)
            {
                Debug.Log("[R01MegaRamp] No hay rampa que quitar.");
                return;
            }
            Undo.DestroyObjectImmediate(root);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[R01MegaRamp] Mega rampa eliminada de R01_Terrain.");
        }

        [MenuItem("CyberShooter/Test/Construir Mega Rampa")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[R01MegaRamp] No se puede construir en Play Mode.");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(R01ScenePath, OpenSceneMode.Single);

            // Altura real del piso.
            float floorTop = FloorTopFallback;
            GameObject floor = GameObject.Find(FloorName);
            if (floor != null && floor.TryGetComponent(out Collider floorCol)) floorTop = floorCol.bounds.max.y;

            // Idempotencia.
            GameObject previous = GameObject.Find(RampRootName);
            if (previous != null) Undo.DestroyObjectImmediate(previous);

            Material rampMat = CreateMaterialAsset("Assets/_Project/Materials/Test/Mat_RampaRoja.mat", new Color(0.85f, 0.18f, 0.15f));
            Material stripMat = CreateMaterialAsset("Assets/_Project/Materials/Test/Mat_Aterrizaje.mat", new Color(0.55f, 0.62f, 0.70f));
            Material crateMat = CreateMaterialAsset("Assets/_Project/Materials/Test/Mat_Cajas.mat", new Color(0.55f, 0.38f, 0.20f));

            GameObject root = new GameObject(RampRootName);
            // La moto hace spawn en (1905, 1024) mirando a -X: el arranque de la
            // rampa esta justo en el punto de spawn.
            root.transform.position = new Vector3(1895f, floorTop, 1024f);

            topRampHeight = Mathf.Sin(SlopeAngle * Mathf.Deg2Rad) * SlopeLength;
            topRampEndX = 20f - Mathf.Cos(SlopeAngle * Mathf.Deg2Rad) * SlopeLength;

            // 1) Aproximacion plana bajo el spawn (top a +0).
            GameObject approach = AddBox(root, "Aproximacion", new Vector3(ApproachLength, PlateThickness, TrackWidth),
                new Vector3(10f, -0.5f, 0f), 0f, rampMat);

            // 2) Rampa inclinada (sube hacia -X; rot z negativo = borde -X arriba).
            Vector3 slopeCenter = new Vector3(
                20f - Mathf.Cos(SlopeAngle * Mathf.Deg2Rad) * (SlopeLength * 0.5f),
                topRampHeight * 0.5f - Mathf.Cos(SlopeAngle * Mathf.Deg2Rad) * 0.5f,
                0f);
            GameObject slope = AddBox(root, "Plano_Inclinado", new Vector3(SlopeLength, PlateThickness, TrackWidth),
                slopeCenter, -SlopeAngle, rampMat);

            // 3) Plataforma superior (punto de salto a ~24 m de altura).
            GameObject top = AddBox(root, "Plataforma_Superior", new Vector3(TopPlatformLength, PlateThickness, TrackWidth),
                new Vector3(topRampEndX - TopPlatformLength * 0.5f + 0.8f, topRampHeight - PlateThickness * 0.5f, 0f), 0f, rampMat);
            // pequena pared al final de la plataforma para asegurar el despegue limpio:
            GameObject lip = AddBox(root, "Borde_Despegue", new Vector3(0.6f, 1.2f, TrackWidth),
                new Vector3(topRampEndX - TopPlatformLength - 0.3f, topRampHeight + 0.6f, 0f), 0f, rampMat);

            // 4) Zona de aterrizaje (120 m, top al nivel del piso).
            float landingStartX = topRampEndX - TopPlatformLength - LandingGap;
            GameObject landing = AddBox(root, "Zona_Aterrizaje", new Vector3(LandingLength, PlateThickness, TrackWidth + 4f),
                new Vector3(landingStartX - LandingLength * 0.5f, -0.5f, 0f), 0f, stripMat);

            // 5) Piramide de cajas al final de la aterrizaje (crash test de frenada).
            float crateCenterX = landingStartX - LandingLength + 6f;
            for (int i = 0; i < 3; i++)
            {
                float rowY = 1.5f + i * 3f;
                int count = 3 - i;
                for (int j = 0; j < count; j++)
                {
                    float x = crateCenterX - (count - 1) * 1.75f + j * 3.5f;
                    GameObject crate = AddBox(root, $"Caja_{i}_{j}", new Vector3(3f, 3f, 3f),
                        new Vector3(x, rowY, (j % 2 == 0 ? 1f : -1f) * 1.2f), 0f, crateMat);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[R01MegaRamp] Mega rampa construida en R01_Terrain. Despegue a {topRampHeight:F1} m sobre el piso " +
                      $"(y absoluto {floorTop + topRampHeight:F1}); aterrizaje de {LandingLength} m con piramide de cajas.");
        }

        private static float topRampHeight;
        private static float topRampEndX;

        private static GameObject AddBox(GameObject parent, string name, Vector3 size, Vector3 position, float rotZ, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent.transform, false);
            box.transform.localScale = size;
            box.transform.localPosition = position;
            box.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            Renderer renderer = box.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(box, StaticEditorFlags.BatchingStatic);
            return box;
        }

        private static Material CreateMaterialAsset(string path, Color color)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
                EnsureFolders(folder);
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            material.color = color;
            return material;
        }

        private static void EnsureFolders(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            int slash = folder.LastIndexOf('/');
            string parent = slash > 0 ? folder.Substring(0, slash) : "";
            EnsureFolders(parent);
            string leaf = slash > 0 ? folder.Substring(slash + 1) : folder;
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
