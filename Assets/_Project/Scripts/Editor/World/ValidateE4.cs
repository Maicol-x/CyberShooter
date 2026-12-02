#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using CyberShooter.World;

namespace CyberShooter.Editor.World
{
    /// <summary>
    /// Valida la implementacion completa de E4: POIs, encuentros, integracion con E3.
    /// Menu: CyberShooter/World/Validate E4
    /// </summary>
    public static class ValidateE4
    {
        private const string PoiDataRoot = "Assets/_Project/Data/World/Regions";

        [MenuItem("CyberShooter/World/Validate E4")]
        public static void ValidateE4System()
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            Debug.Log("=== Validacion E4 ===");

            // 1. Verificar scripts core E4
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/PoiDefinition.cs", "PoiDefinition", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/PoiState.cs", "PoiState", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/PoiManager.cs", "PoiManager", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/EncounterDefinition.cs", "EncounterDefinition", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/EncounterState.cs", "EncounterState", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/EncounterManager.cs", "EncounterManager", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/Objective.cs", "Objective", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/SectorDefinition.cs", "SectorDefinition", errors);
            ValidateScriptExists("Assets/_Project/Scripts/World/Core/SectorState.cs", "SectorState", errors);

            // 2. Verificar POIs de R01
            string poiFolder = Path.Combine(PoiDataRoot, "R01_Pois");
            if (!AssetDatabase.IsValidFolder(poiFolder))
            {
                errors.Add($"Carpeta de POIs no existe: {poiFolder}. Ejecuta 'Setup R01 POIs'.");
            }
            else
            {
                string[] poiAssets = AssetDatabase.FindAssets("t:PoiDefinition", new[] { poiFolder });
                Debug.Log($"[ValidateE4] POIs encontrados: {poiAssets.Length}");

                string[] expectedPois = { "P01_Gateway", "P02_Industrial", "P03_Settlement", "P04_Mesa", "P05_Canyon" };
                foreach (string expected in expectedPois)
                {
                    string path = Path.Combine(poiFolder, expected + ".asset");
                    PoiDefinition poi = AssetDatabase.LoadAssetAtPath<PoiDefinition>(path);
                    if (poi == null)
                    {
                        errors.Add($"POI faltante: {expected} en {path}");
                    }
                    else
                    {
                        ValidatePoiDefinition(poi, warnings);
                    }
                }
            }

            // 3. Verificar encuentros
            string encFolder = Path.Combine(PoiDataRoot, "R01_Pois", "Encounters");
            if (AssetDatabase.IsValidFolder(encFolder))
            {
                string[] encAssets = AssetDatabase.FindAssets("t:EncounterDefinition", new[] { encFolder });
                Debug.Log($"[ValidateE4] Encuentros encontrados: {encAssets.Length}");
                if (encAssets.Length == 0)
                    warnings.Add("No hay definiciones de encuentro en la carpeta Encounters.");
            }
            else
            {
                warnings.Add("Carpeta Encounters no existe.");
            }

            // 4. Verificar sistemas base (E0-E3)
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/World/Core/WorldStreamingManager.cs" }, "WorldStreamingManager", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/World/Core/RegionTracker.cs" }, "RegionTracker", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/World/Core/WorldService.cs" }, "WorldService", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/World/Core/RegionDefinition.cs" }, "RegionDefinition", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/World/Core/WorldDefinition.cs" }, "WorldDefinition", errors);

            // 5. Verificar sistemas de combate
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/Enemy/EnemyAI.cs" }, "EnemyAI", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/Enemy/EnemyHealth.cs" }, "EnemyHealth", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/Enemy/EnemySpawner.cs" }, "EnemySpawner", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/Combat/WeaponManager.cs" }, "WeaponManager", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/Player/PlayerHealth.cs" }, "PlayerHealth", errors);
            ValidateScriptExists(new[] { "Assets/_Project/Scripts/Player/PlayerMotor.cs" }, "PlayerMotor", errors);

            // 6. Verificar scene Bootstrap
            string bootstrapPath = "Assets/_Project/Scenes/00_Bootstrap.unity";
            if (!File.Exists(bootstrapPath))
            {
                errors.Add("00_Bootstrap.unity no encontrado.");
            }

            // 7. Verificar scene R01
            string r01ScenePath = "Assets/_Project/Scenes/World/R01_Applacian/R01_Terrain.unity";
            if (!File.Exists(r01ScenePath))
            {
                errors.Add("R01_Terrain.unity no encontrado.");
            }

            // Resultados
            if (errors.Count > 0)
            {
                Debug.LogWarning($"[ValidateE4] ERRORES ({errors.Count}):");
                foreach (string e in errors) Debug.LogWarning($"  - {e}");
            }
            if (warnings.Count > 0)
            {
                Debug.LogWarning($"[ValidateE4] ADVERTENCIAS ({warnings.Count}):");
                foreach (string w in warnings) Debug.LogWarning($"  - {w}");
            }

            if (errors.Count == 0 && warnings.Count == 0)
            {
                Debug.Log("[ValidateE4] VALIDACION EXITOSA: Todos los componentes de E4 estan en su sitio.");
                EditorUtility.DisplayDialog("Validacion E4", "Validacion completada exitosamente.\nTodos los componentes estan en su sitio.", "OK");
            }
            else
            {
                string msg = $"Validacion E4 completada con problemas:\n\nErrores: {errors.Count}\nAdvertencias: {warnings.Count}\n\nRevisa la consola para detalles.";
                EditorUtility.DisplayDialog("Validacion E4", msg, "OK");
            }
        }

        private static void ValidateScriptExists(string path, string name, List<string> errors)
        {
            if (!File.Exists(path))
                errors.Add($"Script faltante: {name} en {path}");
        }

        private static void ValidateScriptExists(string[] paths, string name, List<string> errors)
        {
            foreach (string path in paths)
            {
                if (!File.Exists(path))
                    errors.Add($"Script faltante: {name} en {path}");
            }
        }

        private static void ValidatePoiDefinition(PoiDefinition poi, List<string> warnings)
        {
            if (string.IsNullOrEmpty(poi.poiId))
                warnings.Add($"POI {poi.name}: poiId vacio");
            if (poi.activationRadius <= 0f)
                warnings.Add($"POI {poi.poiId}: activationRadius <= 0");
            if (poi.encounters == null || poi.encounters.Length == 0)
                warnings.Add($"POI {poi.poiId}: sin encuentros definidos");
            if (poi.requiredCompletedPois != null && poi.requiredCompletedPois.Length > 0)
            {
                foreach (string req in poi.requiredCompletedPois)
                {
                    if (string.IsNullOrEmpty(req))
                        warnings.Add($"POI {poi.poiId}: requiredCompletedPois contiene entrada vacia");
                }
            }
        }
    }
}
#endif