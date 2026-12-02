#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using CyberShooter.World;

namespace CyberShooter.Editor.World
{
    /// <summary>
    /// Crea y configura las definiciones de POI para R01 Applacian.
    /// Menu: CyberShooter/World/Setup R01 POIs
    /// </summary>
    public static class R01PoiSetup
    {
        private const string PoiDataRoot = "Assets/_Project/Data/World/Regions";

        [MenuItem("CyberShooter/World/Setup R01 POIs")]
        public static void SetupR01Pois()
        {
            if (!EditorUtility.DisplayDialog(
                "Setup R01 POIs",
                "Se crearan/actualizaran las definiciones de los 5 POIs de R01:\n" +
                "- P01 Gateway (1840, 1024)\n" +
                "- P02 Industrial (1315, 700)\n" +
                "- P03 Settlement (1010, 1225)\n" +
                "- P04 Mesa/Landmark (610, 585)\n" +
                "- P05 Canyon (455, 1515)\n\n" +
                "Tambien se crearan definiciones de encuentro basicas para cada uno.\n\nContinuar?",
                "Crear/Actualizar", "Cancelar"))
            {
                return;
            }

            EnsureFolders();

            // Crear POIs
            PoiDefinition p01 = CreatePoi("P01_Gateway", "Gateway", PoiType.Gateway,
                new Vector2(1840f, 1024f), 80f, 20f, 20f,
                "Punto de entrada principal a R01. Torres de control, arco de acceso y caseta de checkpoint.",
                new string[0], new string[0]);

            PoiDefinition p02 = CreatePoi("P02_Industrial", "Industrial", PoiType.Industrial,
                new Vector2(1315f, 700f), 120f, 30f, 25f,
                "Complejo industrial con nave de procesado, silos, chimenea y area de contenedores.",
                new string[] { "P01_Gateway" }, new string[0]);

            PoiDefinition p03 = CreatePoi("P03_Settlement", "Settlement", PoiType.Settlement,
                new Vector2(1010f, 1225f), 100f, 25f, 15f,
                "Asentamiento con plaza central, calles, zona residencial y area comunal.",
                new string[] { "P01_Gateway" }, new string[0]);

            PoiDefinition p04 = CreatePoi("P04_Mesa", "Mesa", PoiType.Landmark,
                new Vector2(610f, 585f), 80f, 20f, 50f,
                "Meseta elevada con ruinas, vistas panoramicas y zona de aterrizaje.",
                new string[] { "P02_Industrial" }, new string[0]);

            PoiDefinition p05 = CreatePoi("P05_Canyon", "Canyon", PoiType.Canyon,
                new Vector2(455f, 1515f), 150f, 30f, 40f,
                "Canyon serpenteante con via ferrea, areas de riesgo y zona de extraccion.",
                new string[] { "P03_Settlement" }, new string[0]);

            // Crear encuentros para cada POI y asignarlos a su POI
            p01.encounters = CreateEncountersForPoi(p01, PoiType.Gateway);
            p02.encounters = CreateEncountersForPoi(p02, PoiType.Industrial);
            p03.encounters = CreateEncountersForPoi(p03, PoiType.Settlement);
            p04.encounters = CreateEncountersForPoi(p04, PoiType.Landmark);
            p05.encounters = CreateEncountersForPoi(p05, PoiType.Canyon);

            EditorUtility.SetDirty(p01);
            EditorUtility.SetDirty(p02);
            EditorUtility.SetDirty(p03);
            EditorUtility.SetDirty(p04);
            EditorUtility.SetDirty(p05);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[R01PoiSetup] POIs de R01 creados/actualizados correctamente.");
            EditorUtility.DisplayDialog("Setup R01 POIs", "POIs y encuentros creados correctamente.\nRevisa la carpeta: " + PoiDataRoot + "/R01_Pois", "OK");
        }

        private static void EnsureFolders()
        {
            string poiFolder = Path.Combine(PoiDataRoot, "R01_Pois");
            string encFolder = Path.Combine(poiFolder, "Encounters");
            if (!AssetDatabase.IsValidFolder(poiFolder))
                AssetDatabase.CreateFolder(PoiDataRoot, "R01_Pois");
            if (!AssetDatabase.IsValidFolder(encFolder))
                AssetDatabase.CreateFolder(poiFolder, "Encounters");
        }

        private static PoiDefinition CreatePoi(string id, string name, PoiType type,
            Vector2 position, float activationRadius, float interactionRadius, float height,
            string description, string[] requiredPois, string[] requiredEncounters)
        {
            string path = Path.Combine(PoiDataRoot, "R01_Pois", id + ".asset");
            PoiDefinition poi = AssetDatabase.LoadAssetAtPath<PoiDefinition>(path);
            bool isNew = poi == null;

            if (isNew)
            {
                poi = ScriptableObject.CreateInstance<PoiDefinition>();
                AssetDatabase.CreateAsset(poi, path);
            }

            poi.poiId = id;
            poi.name = id;
            poi.displayName = name;
            poi.poiType = type;
            poi.worldPosition = position;
            poi.activationRadius = activationRadius;
            poi.interactionRadius = interactionRadius;
            poi.height = height;
            poi.description = description;
            poi.requiredCompletedPois = requiredPois;
            poi.requiredCompletedEncounters = requiredEncounters;
            poi.initialState = PoiState.Undiscovered;
            poi.autoDiscoverOnApproach = true;
            poi.sequentialEncounters = true;
            poi.canBeRepeated = true;
            poi.repeatCooldown = 300f;
            poi.showMarkerWhenUndiscovered = true;
            poi.discoverMessage = $"Descubierto: {name}";
            poi.markerColor = GetColorForType(type);
            poi.showDistanceOnHud = true;

            EditorUtility.SetDirty(poi);
            return poi;
        }

        private static Color GetColorForType(PoiType type)
        {
            switch (type)
            {
                case PoiType.Gateway: return new Color(0.2f, 0.8f, 1f);
                case PoiType.Industrial: return new Color(1f, 0.6f, 0.1f);
                case PoiType.Settlement: return new Color(0.3f, 1f, 0.4f);
                case PoiType.Landmark: return new Color(1f, 0.9f, 0.2f);
                case PoiType.Canyon: return new Color(0.8f, 0.3f, 1f);
                case PoiType.Military: return new Color(1f, 0.2f, 0.2f);
                case PoiType.Research: return new Color(0.5f, 0.5f, 1f);
                default: return Color.cyan;
            }
        }

        private static EncounterDefinition[] CreateEncountersForPoi(PoiDefinition poi, PoiType type)
        {
            string encFolder = Path.Combine(PoiDataRoot, "R01_Pois", "Encounters");

            EncounterDefinition[] encounters = GetEncountersForType(poi, type);
            List<EncounterDefinition> created = new List<EncounterDefinition>();

            for (int i = 0; i < encounters.Length; i++)
            {
                EncounterDefinition enc = encounters[i];
                string encId = $"{poi.poiId}_Encounter_{i + 1:D2}";
                enc.encounterId = encId;
                enc.name = encId;
                enc.displayName = $"{poi.displayName} - {enc.displayName}";

                enc.center = poi.worldPosition;
                enc.radius = Mathf.Min(poi.activationRadius * 0.8f, 80f);

                string encPath = Path.Combine(encFolder, $"{encId}.asset");
                EncounterDefinition existing = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(encPath);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(enc, encPath);
                    created.Add(enc);
                }
                else
                {
                    EditorUtility.CopySerialized(enc, existing);
                    EditorUtility.SetDirty(existing);
                    created.Add(existing);
                }
            }

            EditorUtility.SetDirty(poi);
            return created.ToArray();
        }

        private static EncounterDefinition[] GetEncountersForType(PoiDefinition poi, PoiType type)
        {
            switch (type)
            {
                case PoiType.Gateway:
                    return new EncounterDefinition[]
                    {
                        CreateEncounter(
                            "Control de Acceso", "Eliminar a los centinelas que custodian el arco de entrada",
                            EncounterType.Standard, 6, 25f, 3f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 3, 1f),
                                ("Centinela", 2, 1f),
                                ("Torretas", 1, 1.2f)
                            },
                            VictoryConditionType.EliminateAllEnemies,
                            DefeatConditionType.PlayerLeavesArea,
                            300f, 500, 200),

                        CreateEncounter(
                            "Puesto de Control", "Neutralizar la caseta de checkpoint y las torretas",
                            EncounterType.Defend, 5, 20f, 0f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 3, 1f),
                                ("Especialista", 1, 1.3f),
                                ("Dron", 1, 1f)
                            },
                            VictoryConditionType.DefendObjective,
                            DefeatConditionType.ObjectiveDestroyed,
                            240f, 400, 150)
                    };

                case PoiType.Industrial:
                    return new EncounterDefinition[]
                    {
                        CreateEncounter(
                            "Nave de Procesado", "Limpiar la nave principal de hostiles y asegurar los silos",
                            EncounterType.Standard, 8, 35f, 0f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 4, 1f),
                                ("Pesado", 2, 1.5f),
                                ("Especialista", 1, 1.3f),
                                ("Dron", 1, 1f)
                            },
                            VictoryConditionType.EliminateAllEnemies,
                            DefeatConditionType.PlayerLeavesArea,
                            400f, 800, 300),

                        CreateEncounter(
                            "Zona de Contenedores", "Eliminar emboscada en el patio de contenedores y recuperar suministros",
                            EncounterType.Standard, 6, 30f, 0f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 4, 1f),
                                ("Francotirador", 2, 1.2f)
                            },
                            VictoryConditionType.EliminateCount,
                            DefeatConditionType.PlayerLeavesArea,
                            300f, 600, 250)
                    };

                case PoiType.Settlement:
                    return new EncounterDefinition[]
                    {
                        CreateEncounter(
                            "Plaza Central", "Defender la plaza de oleadas de atacantes mientras los civiles evacuan",
                            EncounterType.Defend, 10, 40f, 120f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 5, 1f),
                                ("Pesado", 2, 1.5f),
                                ("Dron", 2, 1f),
                                ("Especialista", 1, 1.3f)
                            },
                            VictoryConditionType.SurviveTime,
                            DefeatConditionType.ObjectiveDestroyed,
                            300f, 700, 300),

                        CreateEncounter(
                            "Calle Principal", "Avanzar por la calle principal eliminando resistencia y asegurando edificios",
                            EncounterType.Standard, 7, 30f, 0f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 4, 1f),
                                ("Especialista", 2, 1.3f),
                                ("Dron", 1, 1f)
                            },
                            VictoryConditionType.EliminateAllEnemies,
                            DefeatConditionType.PlayerLeavesArea,
                            250f, 500, 200)
                    };

                case PoiType.Landmark:
                    return new EncounterDefinition[]
                    {
                        CreateEncounter(
                            "Ruinas de la Meseta", "Investigar las ruinas y eliminar la guarnicion de elite",
                            EncounterType.Standard, 5, 25f, 0f,
                            new (string, int, float)[]
                            {
                                ("Elite", 3, 1.8f),
                                ("Pesado", 1, 1.5f),
                                ("Francotirador", 1, 1.3f)
                            },
                            VictoryConditionType.EliminateAllEnemies,
                            DefeatConditionType.PlayerLeavesArea,
                            300f, 900, 400),

                        CreateEncounter(
                            "Zona de Aterrizaje", "Asegurar la zona de aterrizaje para extraccion",
                            EncounterType.Defend, 6, 20f, 90f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 3, 1f),
                                ("Elite", 2, 1.5f),
                                ("Dron", 1, 1.2f)
                            },
                            VictoryConditionType.DefendObjective,
                            DefeatConditionType.ObjectiveDestroyed,
                            200f, 800, 350)
                    };

                case PoiType.Canyon:
                    return new EncounterDefinition[]
                    {
                        CreateEncounter(
                            "Via Ferrea", "Seguir la via ferrea eliminando emboscadas en el canyon",
                            EncounterType.Standard, 8, 50f, 0f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 4, 1f),
                                ("Francotirador", 2, 1.3f),
                                ("Dron", 2, 1f)
                            },
                            VictoryConditionType.ReachPosition,
                            DefeatConditionType.PlayerLeavesArea,
                            500f, 1000, 500),

                        CreateEncounter(
                            "Zona de Extraccion", "Mantener la posicion en la zona de extraccion hasta la llegada del transporte",
                            EncounterType.Defend, 10, 35f, 180f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 5, 1f),
                                ("Pesado", 2, 1.5f),
                                ("Elite", 2, 1.8f),
                                ("Dron", 1, 1.2f)
                            },
                            VictoryConditionType.SurviveTime,
                            DefeatConditionType.ObjectiveDestroyed,
                            300f, 1200, 600)
                    };

                default:
                    return new EncounterDefinition[]
                    {
                        CreateEncounter(
                            "Encuentro Generico", "Encuentro estandar",
                            EncounterType.Standard, 4, 25f, 0f,
                            new (string, int, float)[]
                            {
                                ("Soldado", 4, 1f)
                            },
                            VictoryConditionType.EliminateAllEnemies,
                            DefeatConditionType.PlayerLeavesArea,
                            200f, 400, 150)
                    };
            }
        }

        // Helper para crear definiciones de encuentro
        private static EncounterDefinition CreateEncounter(
            string name, string description, EncounterType type,
            int enemyCount, float radius, float surviveTime,
            (string, int, float)[] groups,
            VictoryConditionType victoryType,
            DefeatConditionType defeatType,
            float maxDuration = 300f, int xpReward = 0, int currencyReward = 0)
        {
            EncounterDefinition enc = ScriptableObject.CreateInstance<EncounterDefinition>();
            enc.displayName = name;
            enc.description = description;
            enc.center = Vector2.zero;
            enc.radius = radius;
            enc.height = 30f;
            enc.triggerType = EncounterTriggerType.PlayerEntersRadius;
            enc.triggerRadius = radius * 0.9f;
            enc.maxDuration = maxDuration;
            enc.failOnPlayerLeave = true;
            enc.despawnEnemiesOnEnd = true;
            enc.canRetry = true;
            enc.retryCooldown = 60f;
            enc.xpReward = xpReward;
            enc.currencyReward = currencyReward;

            List<EncounterEnemyGroup> enemyGroups = new List<EncounterEnemyGroup>();
            foreach (var g in groups)
            {
                enemyGroups.Add(new EncounterEnemyGroup
                {
                    groupId = g.Item1,
                    enemyPrefab = null,
                    count = g.Item2,
                    spawnRadius = radius * 0.6f,
                    minDistanceFromPlayer = 20f,
                    requireLosToSpawn = true,
                    patrolRadius = radius * 0.3f,
                    isElite = g.Item3 > 1.2f,
                    healthMultiplier = g.Item3,
                    damageMultiplier = g.Item3,
                    speedMultiplier = g.Item3 > 1f ? 1.1f : 1f
                });
            }
            enc.enemyGroups = enemyGroups.ToArray();
            enc.maxEnemiesAlive = Mathf.Min(enemyCount + 2, 12);

            enc.victoryType = victoryType;
            enc.defeatType = defeatType;
            if (victoryType == VictoryConditionType.SurviveTime)
                enc.victoryTime = surviveTime;
            else if (victoryType == VictoryConditionType.EliminateCount)
                enc.victoryCount = Mathf.Max(1, enemyCount);
            enc.maxDuration = maxDuration;

            return enc;
        }

        // Tipo de encuentro interno para el setup
        private enum EncounterType
        {
            Standard,
            Defend,
            Assault,
            Stealth
        }
    }
}
#endif