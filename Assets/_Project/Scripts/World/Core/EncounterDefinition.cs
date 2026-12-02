using System;
using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Condicion de activacion de un encuentro.
    /// </summary>
    public enum EncounterTriggerType
    {
        None = 0,
        PlayerEntersRadius = 1,      // Jugador entra en radio
        PlayerEntersSector = 2,      // Jugador entra en sector especifico
        ObjectiveCompleted = 3,      // Objetivo completado
        AllEnemiesCleared = 4,       // Todos los enemigos de area eliminados
        TimerElapsed = 5,            // Tiempo transcurrido
        Interaction = 6,             // Jugador interactua con objeto
        Manual = 7                   // Activacion manual (codigo)
    }

    /// <summary>
    /// Condicion de victoria de un encuentro.
    /// </summary>
    public enum VictoryConditionType
    {
        None = 0,
        EliminateAllEnemies = 1,     // Eliminar todos los enemigos spawneados
        EliminateCount = 2,          // Eliminar X enemigos
        SurviveTime = 3,             // Sobrevivir X segundos
        ReachPosition = 4,           // Llegar a posicion
        DefendObjective = 5,         // Mantener objetivo con vida
        DestroyTarget = 6,           // Destruir objetivo especifico
        ActivateAllDevices = 7,      // Activar todos los dispositivos
        Custom = 8                   // Evaluado por codigo/delegado
    }

    /// <summary>
    /// Condicion de fracaso de un encuentro.
    /// </summary>
    public enum DefeatConditionType
    {
        None = 0,
        PlayerDeath = 1,             // Jugador muere
        PlayerLeavesArea = 2,        // Jugador sale del area de encuentro
        ObjectiveDestroyed = 3,      // Objetivo a defender destruido
        TimeExpired = 4,             // Tiempo maximo agotado
        AllAlliesDead = 5,           // Todos los aliados mueren
        Custom = 6                   // Evaluado por codigo/delegado
    }

    /// <summary>
    /// Definicion de un grupo de enemigos para un encuentro.
    /// </summary>
    [Serializable]
    public class EncounterEnemyGroup
    {
        public string groupId = "";
        public GameObject enemyPrefab;           // Prefab del enemigo (humanoide, drone, etc.)
        public int count = 3;                    // Cuantos spawnear
        public Vector3 spawnOffset = Vector3.zero; // Offset relativo al centro del encuentro
        public float spawnRadius = 5f;           // Radio aleatorio alrededor del offset
        public float minDistanceFromPlayer = 15f; // Distancia minima al jugador al spawnear
        public bool requireLosToSpawn = true;    // Solo spawnear si no hay LoS directo del jugador
        public float patrolRadius = 0f;          // Radio de patrulla (0 = quedarse en spawn)
        public bool isElite = false;             // Multiplicadores de stats
        public float healthMultiplier = 1f;
        public float damageMultiplier = 1f;
        public float speedMultiplier = 1f;
    }

    /// <summary>
    /// Punto de spawn especifico para un encuentro (alternativa a grupos aleatorios).
    /// </summary>
    [Serializable]
    public class EncounterSpawnPoint
    {
        public string spawnId = "";
        public Vector3 position;              // Posicion mundial
        public Quaternion rotation;           // Rotacion
        public GameObject enemyPrefab;        // Prefab especifico para este punto
        public bool spawnOnStart = true;      // Spawnear al iniciar encuentro
        public float delay = 0f;              // Retraso en segundos
        public string waveId = "";            // ID de oleada (para spawns escalonados)
    }

    /// <summary>
    /// Definicion completa de un encuentro de combate.
    /// Se crea como ScriptableObject o se serializa en un POI.
    /// </summary>
    [CreateAssetMenu(menuName = "CyberShooter/World/Encounter Definition", fileName = "Encounter_New")]
    public class EncounterDefinition : ScriptableObject
    {
        [Header("Identidad")]
        public string encounterId = "";
        public string displayName = "";
        [TextArea] public string description = "";

        [Header("Area de encuentro (XZ, metros)")]
        public Vector2 center = Vector2.zero;
        public float radius = 30f;
        public float height = 20f;             // Altura vertical del area (para multi-nivel)

        [Header("Activacion")]
        public EncounterTriggerType triggerType = EncounterTriggerType.PlayerEntersRadius;
        public float triggerRadius = 25f;      // Para PlayerEntersRadius
        public string[] triggerObjectiveIds = new string[0]; // Para ObjectiveCompleted
        public float triggerDelay = 0f;        // Retraso tras cumplirse condicion

        [Header("Enemigos")]
        public EncounterEnemyGroup[] enemyGroups = new EncounterEnemyGroup[0];
        public EncounterSpawnPoint[] spawnPoints = new EncounterSpawnPoint[0];
        public int maxEnemiesAlive = 10;       // Cap simultaneo
        public float respawnInterval = 0f;     // 0 = sin respawn; >0 = oleadas

        [Header("Condiciones de victoria")]
        public VictoryConditionType victoryType = VictoryConditionType.EliminateAllEnemies;
        public int victoryCount = 0;           // Para EliminateCount
        public float victoryTime = 0f;         // Para SurviveTime
        public Vector3 victoryPosition;        // Para ReachPosition
        public float victoryRadius = 3f;
        public GameObject victoryTargetObject; // Para DestroyTarget, DefendObjective

        [Header("Condiciones de derrota")]
        public DefeatConditionType defeatType = DefeatConditionType.PlayerDeath;
        public float maxDuration = 0f;         // 0 = sin limite; para TimeExpired
        public bool failOnPlayerLeave = true;  // Para PlayerLeavesArea

        [Header("Area y navegacion")]
        public bool useNavMeshBounds = true;   // Validar spawns contra NavMesh
        public LayerMask spawnBlockLayers = -1; // Capas que bloquean spawn
        public float spawnValidationRadius = 1.5f;

        [Header("Comportamiento")]
        public bool lockPlayerInArea = false;  // Barrera invisible (soft)
        public float softBoundaryRadius = 0f;  // Radio barrera suave (0 = radio del encuentro)
        public bool despawnEnemiesOnEnd = true; // Limpiar enemigos al terminar
        public bool canRetry = true;           // Permitir reintentar tras fracaso
        public float retryCooldown = 30f;      // Tiempo antes de poder reintentar

        [Header("Recompensas (integracion futura)")]
        public int xpReward = 0;
        public int currencyReward = 0;
        public string[] unlocks = new string[0];
        public GameObject[] rewardPrefabs = new GameObject[0]; // Items a dropear

        [Header("Audio/VFX")]
        public AudioClip ambientMusic;         // Musica durante encuentro
        public AudioClip victoryStinger;
        public AudioClip defeatStinger;

        [Header("Debug")]
        public bool showGizmos = true;

        private void OnValidate()
        {
            radius = Mathf.Max(1f, radius);
            height = Mathf.Max(1f, height);
            triggerRadius = Mathf.Max(1f, triggerRadius);
            maxEnemiesAlive = Mathf.Max(1, maxEnemiesAlive);
            if (softBoundaryRadius <= 0f) softBoundaryRadius = radius * 1.2f;
        }

        /// <summary>Rectangulo XZ del area de encuentro.</summary>
        public Rect Bounds2D => new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);

        /// <summary>True si una posicion XZ esta dentro del area.</summary>
        public bool Contains(Vector2 worldXZ) => Bounds2D.Contains(worldXZ);

        /// <summary>True si una posicion 3D esta dentro del volumen.</summary>
        public bool Contains(Vector3 worldPos) => Contains(new Vector2(worldPos.x, worldPos.z)) &&
            worldPos.y >= center.y - height * 0.5f && worldPos.y <= center.y + height * 0.5f;
    }
}