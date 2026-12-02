#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CyberShooter.World;

namespace CyberShooter.Editor.World
{
    /// <summary>
    /// Herramienta de Editor para configurar el sistema de streaming E3 en la escena
    /// de arranque 00_Bootstrap y validar que las referencias estén correctas.
    ///
    /// Menu: CyberShooter/World/Setup Streaming Manager
    /// Menu: CyberShooter/World/Validate E3 Streaming
    /// </summary>
    public static class WorldStreamingSetup
    {
        private const string BootstrapPath = "Assets/_Project/Scenes/00_Bootstrap.unity";
        private const string WorldDefPath = "Assets/_Project/Data/World/World_NorthHemisphere.asset";

        [MenuItem("CyberShooter/World/Setup Streaming Manager")]
        public static void SetupStreamingManager()
        {
            // Abrir Bootstrap si no está activa
            Scene bootstrap = SceneManager.GetSceneByPath(BootstrapPath);
            if (!bootstrap.IsValid() || !bootstrap.isLoaded)
            {
                EditorSceneManager.OpenScene(BootstrapPath, OpenSceneMode.Additive);
            }

            // Buscar o crear el GameObject WorldStreamingManager
            GameObject go = GameObject.Find("WorldStreamingManager");
            WorldStreamingManager manager;
            if (go == null)
            {
                go = new GameObject("WorldStreamingManager");
                manager = go.AddComponent<WorldStreamingManager>();
                Debug.Log("[WorldStreamingSetup] GameObject WorldStreamingManager creado.");
            }
            else
            {
                manager = go.GetComponent<WorldStreamingManager>();
                if (manager == null)
                {
                    manager = go.AddComponent<WorldStreamingManager>();
                    Debug.Log("[WorldStreamingSetup] Componente WorldStreamingManager añadido.");
                }
            }

            // Asignar WorldDefinition si no está asignada
            SerializedObject serialized = new SerializedObject(manager);
            SerializedProperty worldProp = serialized.FindProperty("worldDefinition");
            if (worldProp != null && worldProp.objectReferenceValue == null)
            {
                WorldDefinition worldDef = AssetDatabase.LoadAssetAtPath<WorldDefinition>(WorldDefPath);
                if (worldDef != null)
                {
                    worldProp.objectReferenceValue = worldDef;
                    serialized.ApplyModifiedProperties();
                    Debug.Log("[WorldStreamingSetup] WorldDefinition asignado: " + worldDef.name);
                }
                else
                {
                    Debug.LogWarning("[WorldStreamingSetup] No se encontró World_NorthHemisphere.asset en " + WorldDefPath);
                }
            }

            // Marcar la escena como modificada
            if (bootstrap.IsValid())
                EditorSceneManager.MarkSceneDirty(bootstrap);

            Debug.Log("[WorldStreamingSetup] Configuración completada.");
        }

        [MenuItem("CyberShooter/World/Validate E3 Streaming")]
        public static void ValidateE3Streaming()
        {
            var errors = new System.Text.StringBuilder();

            // 1. WorldDefinition existe
            WorldDefinition worldDef = AssetDatabase.LoadAssetAtPath<WorldDefinition>(WorldDefPath);
            if (worldDef == null)
            {
                errors.AppendLine("ERROR: World_NorthHemisphere.asset no encontrado en " + WorldDefPath);
            }
            else
            {
                Debug.Log("[ValidateE3] WorldDefinition: " + worldDef.WorldId + " con " + worldDef.Regions.Count + " region(es).");
                foreach (RegionDefinition r in worldDef.Regions)
                {
                    if (r == null) continue;
                    Debug.Log($"[ValidateE3] Region: {r.RegionId} ({r.DisplayName}) | {r.SizeMeters.x}x{r.SizeMeters.y} m | sector {r.SectorSize} m");
                }
            }

            // 2. RegionDefinition R01 existe
            RegionDefinition r01 = AssetDatabase.LoadAssetAtPath<RegionDefinition>("Assets/_Project/Data/World/Regions/R01_Applacian.asset");
            if (r01 == null)
            {
                errors.AppendLine("ERROR: R01_Applacian.asset no encontrado.");
            }
            else
            {
                Debug.Log($"[ValidateE3] R01 origin=({r01.WorldOrigin.x},{r01.WorldOrigin.y}) size=({r01.SizeMeters.x},{r01.SizeMeters.y}) sector={r01.SectorSize} m");
                Vector2Int sectors = r01.SectorCount;
                Debug.Log($"[ValidateE3] R01 sectores: {sectors.x} x {sectors.y} = {sectors.x * sectors.y} sectores");
            }

            // 3. WorldService existe en Bootstrap (cargar escena si hace falta)
            Scene bootstrap = SceneManager.GetSceneByPath(BootstrapPath);
            if (!bootstrap.IsValid() || !bootstrap.isLoaded)
            {
                EditorSceneManager.OpenScene(BootstrapPath, OpenSceneMode.Additive);
                bootstrap = SceneManager.GetSceneByPath(BootstrapPath);
            }

            if (bootstrap.IsValid() && bootstrap.isLoaded)
            {
                WorldService ws = Object.FindAnyObjectByType<WorldService>();
                if (ws == null)
                    errors.AppendLine("ERROR: WorldService no encontrado en 00_Bootstrap.");
                else
                    Debug.Log("[ValidateE3] WorldService encontrado en Bootstrap.");

                WorldStreamingManager sm = Object.FindAnyObjectByType<WorldStreamingManager>();
                if (sm == null)
                    Debug.Log("[ValidateE3] WorldStreamingManager no encontrado (se auto-creará al iniciar).");
                else
                    Debug.Log("[ValidateE3] WorldStreamingManager encontrado en Bootstrap.");

                RegionTracker rt = Object.FindAnyObjectByType<RegionTracker>();
                if (rt == null)
                    errors.AppendLine("ERROR: RegionTracker no encontrado en 00_Bootstrap.");
                else
                    Debug.Log("[ValidateE3] RegionTracker encontrado en Bootstrap.");
            }
            else
            {
                errors.AppendLine("ERROR: 00_Bootstrap.unity no se pudo cargar.");
            }

            // 4. Escena de región R01_Terrain existe
            string regionScenePath = "Assets/_Project/Scenes/World/R01_Applacian/R01_Terrain.unity";
            if (!File.Exists(regionScenePath))
                errors.AppendLine("ERROR: Escena R01_Terrain.unity no encontrada en " + regionScenePath);
            else
                Debug.Log("[ValidateE3] Escena R01_Terrain.unity encontrada.");

            if (errors.Length > 0)
            {
                Debug.LogWarning("[ValidateE3] Errores encontrados:\n" + errors);
                EditorUtility.DisplayDialog("Validación E3", errors.ToString(), "OK");
            }
            else
            {
                Debug.Log("[ValidateE3] Validación superada: E3 está listo para usar.");
                EditorUtility.DisplayDialog("Validación E3", "Todos los componentes de E3 están correctamente configurados.", "OK");
            }
        }
    }
}
#endif
