using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CyberShooter.World
{
    /// <summary>
    /// Informacion runtime de un encuentro activo.
    /// </summary>
    [Serializable]
    public class EncounterRuntimeState
    {
        public string encounterId;
        public string poiId;
        public EncounterState state = EncounterState.Dormant;
        public List<GameObject> spawnedEnemies = new List<GameObject>();
        public int enemiesEliminated = 0;
        public int enemiesTotal = 0;
        public float startTime = 0f;
        public float elapsedTime = 0f;
        public int currentWave = 0;
        public Dictionary<string, int> objectiveProgress = new Dictionary<string, int>();

        public EncounterRuntimeState(string id, string poi)
        {
            encounterId = id;
            poiId = poi;
        }
    }

    /// <summary>
    /// Manager de encuentros de combate.
    /// Maneja ciclo de vida: spawn, combate, resolucion, limpieza.
    /// Se integra con PoiManager y WorldStreamingManager.
    /// </summary>
    [DefaultExecutionOrder(-85)]
    public class EncounterManager : MonoBehaviour
    {
        public static EncounterManager Instance { get; private set; }

        [Header("Configuracion")]
        [SerializeField, Min(0.1f)] private float _updateInterval = 0.25f;
        [SerializeField] private bool _logTransitions = true;
        [SerializeField] private bool _debugGizmos = true;
        [SerializeField] private LayerMask _spawnBlockLayers = -1;
        [SerializeField, Min(0.5f)] private float _spawnValidationRadius = 1.5f;
        [SerializeField, Min(1)] private int _maxSpawnAttempts = 8;

        // Estado runtime
        private readonly Dictionary<string, EncounterRuntimeState> _encounterStates = new Dictionary<string, EncounterRuntimeState>();
        private EncounterDefinition _currentEncounter = null;
        private float _nextUpdateTime;
        private bool _initialized;

        public EncounterDefinition CurrentEncounter => _currentEncounter;
        public int ActiveEncounterCount
        {
            get
            {
                int count = 0;
                foreach (var s in _encounterStates.Values)
                    if (s.state == EncounterState.Active) count++;
                return count;
            }
        }
        public event Action<EncounterDefinition, EncounterState, EncounterState> OnEncounterStateChanged;
        public event Action<EncounterDefinition> OnEncounterVictory;
        public event Action<EncounterDefinition> OnEncounterDefeat;

        // Aliases obsoletos - removidos para evitar CS0079
        // Usar OnEncounterVictory y OnEncounterDefeat directamente

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[EncounterManager] Ya existe una instancia. Se destruye esta.", this);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Suscribir a eventos de PoiManager
            PoiManager poiManager = PoiManager.Instance;
            if (poiManager != null)
            {
                poiManager.OnPoiStateChanged += OnPoiStateChanged;
            }

            _initialized = true;
            Debug.Log("[EncounterManager] Inicializado.", this);
        }

        private void OnDestroy()
        {
            PoiManager poiManager = PoiManager.Instance;
            if (poiManager != null)
            {
                poiManager.OnPoiStateChanged -= OnPoiStateChanged;
            }
        }

        private void Start()
        {
            _nextUpdateTime = 0f;
        }

        private void Update()
        {
            if (!_initialized || Time.time < _nextUpdateTime) return;
            _nextUpdateTime = Time.time + _updateInterval;

            UpdateActiveEncounters();
            CleanupNullEnemies();
        }

        // ---------- Ciclo de vida del encuentro ----------

        /// <summary>
        /// Inicia un encuentro por definicion y POI padre.
        /// </summary>
        public bool StartEncounter(EncounterDefinition definition, PoiDefinition poi)
        {
            if (definition == null || poi == null) return false;

            string key = GetEncounterKey(poi.poiId, definition.encounterId);

            if (_encounterStates.TryGetValue(key, out EncounterRuntimeState existing))
            {
                if (existing.state == EncounterState.Active || existing.state == EncounterState.Preparing)
                {
                    if (_logTransitions)
                        Debug.Log($"[EncounterManager] Encuentro ya activo: {key}", this);
                    return false;
                }

                // Reiniciar estado existente
                existing.state = EncounterState.Preparing;
                existing.spawnedEnemies.Clear();
                existing.enemiesEliminated = 0;
                existing.startTime = Time.time;
                existing.currentWave = 0;
            }
            else
            {
                _encounterStates[key] = new EncounterRuntimeState(key, poi.poiId)
                {
                    state = EncounterState.Preparing,
                    startTime = Time.time
                };
            }

            EncounterRuntimeState runtime = _encounterStates[key];
            _currentEncounter = definition;

            // Spawn primera oleada
            bool spawned = SpawnWave(definition, runtime, 0);
            if (!spawned)
            {
                SetEncounterState(definition, EncounterState.Error);
                return false;
            }

            runtime.state = EncounterState.Active;
            SetEncounterState(definition, EncounterState.Active);

            if (_logTransitions)
                Debug.Log($"[EncounterManager] Encuentro iniciado: {definition.displayName} ({key}) - {runtime.spawnedEnemies.Count} enemigos", this);

            // Musica de combate
            if (definition.ambientMusic != null)
            {
                // AudioManager.PlayMusic(definition.ambientMusic); // Integracion futura
            }

            return true;
        }

        /// <summary>
        /// Finaliza un encuentro (victoria/derrota).
        /// </summary>
        public void EndEncounter(string poiId, string encounterId, bool victory)
        {
            string key = GetEncounterKey(poiId, encounterId);
            if (!_encounterStates.TryGetValue(key, out EncounterRuntimeState runtime)) return;

            EncounterState newState = victory ? EncounterState.Victory : EncounterState.Defeat;
            runtime.state = newState;

            EncounterDefinition definition = FindEncounterById(encounterId);
            if (definition != null)
            {
                SetEncounterState(definition, newState);

                if (victory)
                {
                    OnEncounterVictory?.Invoke(definition);
                    if (definition.victoryStinger != null)
                    {
                        // AudioManager.PlayStinger(definition.victoryStinger);
                    }
                }
                else
                {
                    OnEncounterDefeat?.Invoke(definition);
                    if (definition.defeatStinger != null)
                    {
                        // AudioManager.PlayStinger(definition.defeatStinger);
                    }
                }

                // Limpiar enemigos si configurado
                if (definition.despawnEnemiesOnEnd)
                {
                    DespawnAllEnemies(runtime);
                }

                // Notificar a PoiManager
                PoiManager poiManager = PoiManager.Instance;
                if (poiManager != null)
                {
                    poiManager.CompleteActiveEncounter(poiId, victory);
                }

                if (_currentEncounter == definition)
                    _currentEncounter = null;
            }

            if (_logTransitions)
                Debug.Log($"[EncounterManager] Encuentro finalizado: {encounterId} - {(victory ? "VICTORIA" : "DERROTA")}", this);
        }

        /// <summary>
        /// Fuerza fin de encuentro por abandono (jugador sale del area).
        /// </summary>
        public void AbandonEncounter(string poiId, string encounterId)
        {
            string key = GetEncounterKey(poiId, encounterId);
            if (!_encounterStates.TryGetValue(key, out EncounterRuntimeState runtime)) return;

            runtime.state = EncounterState.Abandoned;
            EncounterDefinition definition = FindEncounterById(encounterId);
            if (definition != null)
            {
                SetEncounterState(definition, EncounterState.Abandoned);
                if (definition.despawnEnemiesOnEnd)
                    DespawnAllEnemies(runtime);
                if (_currentEncounter == definition)
                    _currentEncounter = null;
            }
        }

        // ---------- Spawn y oleadas ----------

        private bool SpawnWave(EncounterDefinition definition, EncounterRuntimeState runtime, int waveIndex)
        {
            if (definition.enemyGroups == null || definition.enemyGroups.Length == 0)
            {
                Debug.LogWarning($"[EncounterManager] Encuentro {definition.encounterId} sin grupos de enemigos", this);
                return false;
            }

            int spawnedThisWave = 0;
            foreach (EncounterEnemyGroup group in definition.enemyGroups)
            {
                if (group.enemyPrefab == null)
                {
                    Debug.LogWarning($"[EncounterManager] Grupo {group.groupId} sin prefab", this);
                    continue;
                }

                int toSpawn = Mathf.Min(group.count, definition.maxEnemiesAlive - runtime.spawnedEnemies.Count);
                if (toSpawn <= 0) break;

                for (int i = 0; i < toSpawn; i++)
                {
                    GameObject enemy = SpawnEnemyAtValidPosition(definition, group, runtime);
                    if (enemy != null)
                    {
                        // Configurar stats si es elite
                        if (group.isElite)
                        {
                            ApplyEliteModifiers(enemy, group);
                        }

                        // Configurar patrulla
                        if (group.patrolRadius > 0f)
                        {
                            EnemyAI ai = enemy.GetComponent<EnemyAI>();
                            if (ai != null)
                            {
                                // El EnemyAI ya tiene separation y persecucion
                                // La patrulla se puede implementar con puntos de ruta
                            }
                        }

                        runtime.spawnedEnemies.Add(enemy);
                        runtime.enemiesTotal++;
                        spawnedThisWave++;
                    }
                }

                if (runtime.spawnedEnemies.Count >= definition.maxEnemiesAlive)
                    break;
            }

            runtime.currentWave = waveIndex;
            return spawnedThisWave > 0;
        }

        private GameObject SpawnEnemyAtValidPosition(EncounterDefinition definition, EncounterEnemyGroup group, EncounterRuntimeState runtime)
        {
            Vector3 center3D = new Vector3(definition.center.x, 0f, definition.center.y);
            Vector3 basePos = center3D + group.spawnOffset;

            for (int attempt = 0; attempt < _maxSpawnAttempts; attempt++)
            {
                Vector3 candidate = basePos;
                if (group.spawnRadius > 0.1f)
                {
                    Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * group.spawnRadius;
                    candidate.x += randomOffset.x;
                    candidate.z += randomOffset.y;
                }

                // Validar altura sobre terreno
                RaycastHit groundHit;
                if (Physics.Raycast(candidate + Vector3.up * 10f, Vector3.down, out groundHit, 20f, _spawnBlockLayers, QueryTriggerInteraction.Ignore))
                {
                    candidate.y = groundHit.point.y;
                }
                else
                {
                    candidate.y = 0f;
                }

                // Validar distancia minima al jugador
                Vector3 playerPos = GetPlayerPosition();
                if (group.minDistanceFromPlayer > 0f && Vector3.Distance(candidate, playerPos) < group.minDistanceFromPlayer)
                    continue;

                // Validar LoS si requerido
                if (group.requireLosToSpawn)
                {
                    Vector3 eyePos = playerPos + Vector3.up * 1.5f;
                    Vector3 toCandidate = candidate - eyePos;
                    if (Physics.Raycast(eyePos, toCandidate.normalized, toCandidate.magnitude, _spawnBlockLayers, QueryTriggerInteraction.Ignore))
                        continue;
                }

                // Validar espacio (capsula)
                if (!IsPositionClear(candidate, _spawnValidationRadius))
                    continue;

                // Spawn
                Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                GameObject enemy = Instantiate(group.enemyPrefab, candidate, rotation);
                enemy.name = $"{group.enemyPrefab.name}_{runtime.currentWave}_{runtime.spawnedEnemies.Count}";

                // Asegurar tag y capa
                enemy.tag = "Enemy";
                int enemyLayer = LayerMask.NameToLayer("Enemy");
                if (enemyLayer >= 0) SetLayerRecursive(enemy, enemyLayer);

                return enemy;
            }

            return null;
        }

        private void ApplyEliteModifiers(GameObject enemy, EncounterEnemyGroup group)
        {
            EnemyHealth health = enemy.GetComponent<EnemyHealth>();
            if (health != null && group.healthMultiplier != 1f)
            {
                int newMax = Mathf.RoundToInt(health.MaxHealth * group.healthMultiplier);
                health.SetMaxHealth(newMax);
            }

            EnemyAI ai = enemy.GetComponent<EnemyAI>();
            if (ai != null)
            {
                if (group.damageMultiplier != 1f) ai.damagePerShot = Mathf.RoundToInt(ai.damagePerShot * group.damageMultiplier);
                if (group.speedMultiplier != 1f) ai.moveSpeed *= group.speedMultiplier;
            }

            // Visual: color/tamaño para indicar elite
            Renderer[] renderers = enemy.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in renderers)
            {
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(1f, 0.3f, 0.3f, 1f)); // Rojo elite
                r.SetPropertyBlock(mpb);
            }
        }

        private void DespawnAllEnemies(EncounterRuntimeState runtime)
        {
            foreach (GameObject enemy in runtime.spawnedEnemies)
            {
                if (enemy != null)
                    Destroy(enemy);
            }
            runtime.spawnedEnemies.Clear();
        }

        private void CleanupNullEnemies()
        {
            foreach (var kvp in _encounterStates)
            {
                EncounterRuntimeState runtime = kvp.Value;
                runtime.spawnedEnemies.RemoveAll(e => e == null);
            }
        }

        // ---------- Evaluacion de condiciones ----------

        private void UpdateActiveEncounters()
        {
            foreach (var kvp in _encounterStates)
            {
                EncounterRuntimeState runtime = kvp.Value;
                if (runtime.state != EncounterState.Active) continue;

                EncounterDefinition definition = FindEncounterById(runtime.encounterId);
                if (definition == null) continue;

                runtime.elapsedTime = Time.time - runtime.startTime;

                // Comprobar condiciones de victoria
                if (CheckVictoryConditions(definition, runtime))
                {
                    EndEncounter(runtime.poiId, runtime.encounterId, true);
                    continue;
                }

                // Comprobar condiciones de derrota
                if (CheckDefeatConditions(definition, runtime))
                {
                    EndEncounter(runtime.poiId, runtime.encounterId, false);
                    continue;
                }

                // Respawn por oleadas
                if (definition.respawnInterval > 0f && runtime.spawnedEnemies.Count < definition.maxEnemiesAlive)
                {
                    // Logica simple: si hay pocos enemigos, spawnear siguiente oleada
                    float timeSinceStart = Time.time - runtime.startTime;
                    int expectedWave = Mathf.FloorToInt(timeSinceStart / definition.respawnInterval);
                    if (expectedWave > runtime.currentWave)
                    {
                        SpawnWave(definition, runtime, expectedWave);
                    }
                }
            }
        }

        private bool CheckVictoryConditions(EncounterDefinition definition, EncounterRuntimeState runtime)
        {
            switch (definition.victoryType)
            {
                case VictoryConditionType.EliminateAllEnemies:
                    return runtime.enemiesEliminated >= runtime.enemiesTotal && runtime.spawnedEnemies.Count == 0;

                case VictoryConditionType.EliminateCount:
                    return runtime.enemiesEliminated >= definition.victoryCount;

                case VictoryConditionType.SurviveTime:
                    return runtime.elapsedTime >= definition.victoryTime;

                case VictoryConditionType.ReachPosition:
                    Vector3 playerPos = GetPlayerPosition();
                    float dist = Vector3.Distance(new Vector3(definition.victoryPosition.x, playerPos.y, definition.victoryPosition.y), playerPos);
                    return dist <= definition.victoryRadius;

                case VictoryConditionType.DestroyTarget:
                    if (definition.victoryTargetObject != null)
                        return definition.victoryTargetObject == null || !definition.victoryTargetObject.activeInHierarchy;
                    break;

                case VictoryConditionType.DefendObjective:
                    if (definition.victoryTargetObject != null)
                        return definition.victoryTargetObject.activeInHierarchy;
                    break;

                case VictoryConditionType.ActivateAllDevices:
                    // Requeriria sistema de dispositivos
                    break;
            }
            return false;
        }

        private bool CheckDefeatConditions(EncounterDefinition definition, EncounterRuntimeState runtime)
        {
            switch (definition.defeatType)
            {
                case DefeatConditionType.PlayerDeath:
                    PlayerHealth ph = GetPlayerHealth();
                    return ph != null && ph.IsDead;

                case DefeatConditionType.PlayerLeavesArea:
                    if (!definition.failOnPlayerLeave) return false;
                    Vector3 playerPos = GetPlayerPosition();
                    return !definition.Contains(new Vector2(playerPos.x, playerPos.z));

                case DefeatConditionType.ObjectiveDestroyed:
                    if (definition.victoryTargetObject != null)
                        return definition.victoryTargetObject == null || !definition.victoryTargetObject.activeInHierarchy;
                    break;

                case DefeatConditionType.TimeExpired:
                    if (definition.maxDuration > 0f)
                        return runtime.elapsedTime >= definition.maxDuration;
                    break;

                case DefeatConditionType.AllAlliesDead:
                    // Requeriria sistema de aliados
                    break;
            }
            return false;
        }

        // ---------- Integracion con POI ----------

        private void OnPoiStateChanged(PoiDefinition poi, PoiState oldState, PoiState newState)
        {
            if (newState == PoiState.Active)
            {
                // Iniciar primer encuentro si hay encuentros secuenciales
                if (poi.encounters != null && poi.encounters.Length > 0 && poi.sequentialEncounters)
                {
                    StartEncounter(poi.encounters[0], poi);
                }
            }
            else if (oldState == PoiState.Active && (newState == PoiState.Completed || newState == PoiState.Failed))
            {
                // El encuentro activo ya deberia haber terminado via CompleteActiveEncounter
            }
        }

        // ---------- Helpers ----------

        private string GetEncounterKey(string poiId, string encounterId)
            => $"{poiId}.{encounterId}";

        private EncounterDefinition FindEncounterById(string encounterId)
        {
            // Buscar en todos los POIs registrados en PoiManager
            PoiManager poiManager = PoiManager.Instance;
            if (poiManager != null)
            {
                foreach (PoiDefinition poi in poiManager.PoiDefinitions)
                {
                    if (poi == null || poi.encounters == null) continue;
                    foreach (EncounterDefinition enc in poi.encounters)
                    {
                        if (enc != null && enc.encounterId == encounterId)
                            return enc;
                    }
                }
            }
            return null;
        }

        private Vector3 GetPlayerPosition()
        {
            RegionTracker tracker = FindFirstObjectByType<RegionTracker>();
            if (tracker != null && tracker.Target != null)
                return tracker.Target.position;

            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.transform.position : Vector3.zero;
        }

        private PlayerHealth GetPlayerHealth()
        {
            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.GetComponent<PlayerHealth>() : null;
        }

        private bool IsPositionClear(Vector3 position, float radius)
        {
            Vector3 bottom = position + Vector3.up * 0.5f;
            Vector3 top = position + Vector3.up * 2f;
            return !Physics.CheckCapsule(bottom, top, radius, _spawnBlockLayers, QueryTriggerInteraction.Ignore);
        }

        private void SetLayerRecursive(GameObject go, int layer)
        {
            Transform[] all = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) all[i].gameObject.layer = layer;
        }

        private void SetEncounterState(EncounterDefinition definition, EncounterState newState)
        {
            string key = GetEncounterKey("", definition.encounterId); // Buscar por encounterId en states
            // En implementacion real, buscar por encounterId
            if (_logTransitions && definition != null)
                Debug.Log($"[EncounterManager] {definition.displayName}: {newState}", this);

            OnEncounterStateChanged?.Invoke(definition, definition != null ? EncounterState.Dormant : EncounterState.Dormant, newState);
        }

        // ---------- API publica ----------

        public bool IsEncounterActive(string poiId, string encounterId)
        {
            string key = GetEncounterKey(poiId, encounterId);
            return _encounterStates.TryGetValue(key, out EncounterRuntimeState s) && s.state == EncounterState.Active;
        }

        public EncounterState GetEncounterState(string poiId, string encounterId)
        {
            string key = GetEncounterKey(poiId, encounterId);
            return _encounterStates.TryGetValue(key, out EncounterRuntimeState s) ? s.state : EncounterState.Dormant;
        }

        public int GetEnemiesAlive(string poiId, string encounterId)
        {
            string key = GetEncounterKey(poiId, encounterId);
            return _encounterStates.TryGetValue(key, out EncounterRuntimeState s) ? s.spawnedEnemies.Count : 0;
        }

        public int GetEnemiesEliminated(string poiId, string encounterId)
        {
            string key = GetEncounterKey(poiId, encounterId);
            return _encounterStates.TryGetValue(key, out EncounterRuntimeState s) ? s.enemiesEliminated : 0;
        }

        public void RegisterEnemyDeath(string poiId, string encounterId)
        {
            string key = GetEncounterKey(poiId, encounterId);
            if (_encounterStates.TryGetValue(key, out EncounterRuntimeState runtime))
            {
                runtime.enemiesEliminated++;
            }
        }

        // ---------- Diagnostico ----------

        public string GetDebugSummary()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== EncounterManager ===");
            sb.AppendLine($"Encuentros activos: {ActiveEncounterCount}");
            sb.AppendLine();
            foreach (var kvp in _encounterStates)
            {
                EncounterRuntimeState s = kvp.Value;
                sb.AppendLine($"{kvp.Key}: {s.state} | Vivos: {s.spawnedEnemies.Count} | Eliminados: {s.enemiesEliminated}/{s.enemiesTotal} | Tiempo: {s.elapsedTime:F1}s | Oleada: {s.currentWave}");
            }
            return sb.ToString();
        }

        private void OnGUI()
        {
            if (!_debugGizmos) return;
            GUILayout.BeginArea(new Rect(10, 600, 450, 300));
            GUILayout.Label(GetDebugSummary());
            GUILayout.EndArea();
        }

        private void OnDrawGizmosSelected()
        {
            if (!_debugGizmos) return;

            foreach (var kvp in _encounterStates)
            {
                EncounterRuntimeState runtime = kvp.Value;
                EncounterDefinition def = FindEncounterById(runtime.encounterId);
                if (def == null || !def.showGizmos) continue;

                Color c = runtime.state switch
                {
                    EncounterState.Dormant => Color.gray,
                    EncounterState.Preparing => Color.yellow,
                    EncounterState.Active => Color.red,
                    EncounterState.Resolving => Color.magenta,
                    EncounterState.Victory => Color.green,
                    EncounterState.Defeat => Color.red,
                    EncounterState.Abandoned => Color.gray,
                    EncounterState.Error => Color.magenta,
                    _ => Color.white
                };

                Gizmos.color = c;
                Vector3 center = new Vector3(def.center.x, 0f, def.center.y);
                Gizmos.DrawWireSphere(center, def.radius);
                Gizmos.color = new Color(c.r, c.g, c.b, 0.1f);
                Gizmos.DrawSphere(center, def.radius);
            }
        }
    }
}