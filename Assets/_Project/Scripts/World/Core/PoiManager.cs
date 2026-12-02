using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.World
{
    /// <summary>
    /// Estado persistente de un POI para guardar/cargar y sincronizar con streaming.
    /// </summary>
    [Serializable]
    public class PoiRuntimeState
    {
        public string poiId;
        public PoiState state = PoiState.Undiscovered;
        public int activeEncounterIndex = -1;
        public EncounterState activeEncounterState = EncounterState.Dormant;
        public float encounterStartTime = 0f;
        public Dictionary<string, int> objectiveProgress = new Dictionary<string, int>();
        public Dictionary<string, ObjectiveState> objectiveStates = new Dictionary<string, ObjectiveState>();
        public float lastCompletedTime = 0f;
        public int completionCount = 0;

        public PoiRuntimeState(string id)
        {
            poiId = id;
        }
    }

    /// <summary>
    /// Manager de Puntos de Interes (POI).
    /// Maneja descubrimiento, activacion, estado y ciclo de vida de POIs.
    /// Se integra con WorldStreamingManager (E3) para carga/descarga de contenido.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class PoiManager : MonoBehaviour
    {
        public static PoiManager Instance { get; private set; }

        [Header("Registro")]
        [SerializeField] private PoiDefinition[] _poiDefinitions = new PoiDefinition[0];

        [Header("Configuracion")]
        [SerializeField, Min(0.1f)] private float _updateInterval = 0.5f;
        [SerializeField] private bool _logTransitions = true;
        [SerializeField] private bool _debugGizmos = true;

        // Estado runtime
        private readonly Dictionary<string, PoiRuntimeState> _poiStates = new Dictionary<string, PoiRuntimeState>();
        private readonly Dictionary<string, PoiDefinition> _poiLookup = new Dictionary<string, PoiDefinition>();
        private readonly Dictionary<string, GameObject> _poiContentRoots = new Dictionary<string, GameObject>(); // Contenido cargado por POI

        public IReadOnlyList<PoiDefinition> PoiDefinitions => _poiDefinitions;
        private PoiDefinition _currentPoi = null;
        private float _nextUpdateTime;
        private bool _initialized;

        public IReadOnlyDictionary<string, PoiRuntimeState> PoiStates => _poiStates;
        public PoiDefinition CurrentPoi => _currentPoi;
        public int ActivePoiCount => _poiStates.Values.Count;
        public int CompletedPoiCount => _poiStates.Values.Count;

        public event Action<PoiDefinition, PoiState, PoiState> OnPoiStateChanged;
        public event Action<PoiDefinition> OnPoiDiscovered;
        public event Action<PoiDefinition> OnPoiCompleted;
        public event Action<PoiDefinition> OnPoiFailed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[PoiManager] Ya existe una instancia. Se destruye esta.", this);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            BuildLookup();
            InitializeStates();

            // Suscribir a eventos de streaming (si WorldStreamingManager los expone)
            // WorldStreamingManager streaming = WorldStreamingManager.Instance;
            // if (streaming != null) { ... }

            _initialized = true;
            Debug.Log($"[PoiManager] Inicializado con {_poiDefinitions.Length} POIs.", this);
        }

        private void OnDestroy()
        {
            // Desuscribir eventos de streaming si existen
        }

        private void BuildLookup()
        {
            _poiLookup.Clear();
            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null || string.IsNullOrEmpty(def.poiId)) continue;
                if (_poiLookup.ContainsKey(def.poiId))
                    Debug.LogWarning($"[PoiManager] POI ID duplicado: {def.poiId}", this);
                else
                    _poiLookup[def.poiId] = def;
            }
        }

        private void InitializeStates()
        {
            _poiStates.Clear();
            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null) continue;
                _poiStates[def.poiId] = new PoiRuntimeState(def.poiId)
                {
                    state = def.initialState
                };
            }
        }

        private void Start()
        {
            _nextUpdateTime = 0f;
            // Evaluacion inicial para descubrir POIs cercanos al spawn
            ForceEvaluate();
        }

        private void Update()
        {
            if (!_initialized || Time.time < _nextUpdateTime) return;
            _nextUpdateTime = Time.time + _updateInterval;

            EvaluatePoiDiscovery();
            EvaluatePoiTransitions();
            UpdateActiveEncounters();
        }

        /// <summary>Fuerza reevaluacion inmediata (teletransporte, carga region, etc.).</summary>
        public void ForceEvaluate()
        {
            _nextUpdateTime = 0f;
            if (_initialized)
            {
                EvaluatePoiDiscovery();
                EvaluatePoiTransitions();
            }
        }

        // ---------- Evaluacion de descubrimiento y transiciones ----------

        private void EvaluatePoiDiscovery()
        {
            Vector3 playerPos = GetPlayerPosition();
            if (playerPos == Vector3.zero) return;
            Vector2 playerXZ = new Vector2(playerPos.x, playerPos.z);

            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null) continue;
                PoiRuntimeState state = _poiStates[def.poiId];

                if (state.state == PoiState.Undiscovered && def.autoDiscoverOnApproach)
                {
                    if (def.IsInActivationRange(playerXZ))
                    {
                        SetPoiState(def, PoiState.Discovered);
                        if (_logTransitions)
                            Debug.Log($"[PoiManager] POI descubierto: {def.displayName} ({def.poiId})", this);
                        OnPoiDiscovered?.Invoke(def);
                    }
                }
            }
        }

        private void EvaluatePoiTransitions()
        {
            Vector3 playerPos = GetPlayerPosition();
            if (playerPos == Vector3.zero) return;
            Vector2 playerXZ = new Vector2(playerPos.x, playerPos.z);

            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null) continue;
                PoiRuntimeState state = _poiStates[def.poiId];

                // Discovered -> Available (jugador en rango de interaccion y requisitos cumplidos)
                if (state.state == PoiState.Discovered)
                {
                    if (def.IsInInteractionRange(playerXZ) && AreRequirementsMet(def))
                    {
                        SetPoiState(def, PoiState.Available);
                    }
                }
                // Available -> Discovered (jugador se aleja)
                else if (state.state == PoiState.Available)
                {
                    if (!def.IsInActivationRange(playerXZ))
                    {
                        SetPoiState(def, PoiState.Discovered);
                    }
                }
                // Completed/Failed -> Discovered/Available (si es repetible y paso cooldown)
                else if ((state.state == PoiState.Completed || state.state == PoiState.Failed) && def.canBeRepeated)
                {
                    if (Time.time - state.lastCompletedTime >= def.repeatCooldown)
                    {
                        SetPoiState(def, PoiState.Discovered);
                        state.completionCount++;
                    }
                }
            }
        }

        private bool AreRequirementsMet(PoiDefinition def)
        {
            if (def.requiredCompletedPois != null)
            {
                foreach (string reqId in def.requiredCompletedPois)
                {
                    if (!_poiStates.TryGetValue(reqId, out PoiRuntimeState reqState) ||
                        reqState.state != PoiState.Completed)
                        return false;
                }
            }
            if (def.requiredCompletedEncounters != null)
            {
                // Se comprobaria contra EncounterManager si existe
            }
            return true;
        }

        private void UpdateActiveEncounters()
        {
            // Los encuentros activos se gestionan desde EncounterManager
            // Aqui solo sincronizamos estado del POI si el encuentro cambia
        }

        // ---------- API publica ----------

        public bool TryGetPoi(string poiId, out PoiDefinition def)
            => _poiLookup.TryGetValue(poiId, out def);

        public bool TryGetState(string poiId, out PoiRuntimeState state)
            => _poiStates.TryGetValue(poiId, out state);

        public PoiState GetState(string poiId)
            => _poiStates.TryGetValue(poiId, out PoiRuntimeState s) ? s.state : PoiState.Undiscovered;

        public void SetPoiState(PoiDefinition def, PoiState newState)
        {
            if (def == null || !_poiStates.TryGetValue(def.poiId, out PoiRuntimeState state)) return;
            if (state.state == newState) return;

            PoiState oldState = state.state;
            state.state = newState;

            if (newState == PoiState.Completed)
            {
                state.lastCompletedTime = Time.time;
                state.completionCount++;
                OnPoiCompleted?.Invoke(def);
            }
            else if (newState == PoiState.Failed)
            {
                OnPoiFailed?.Invoke(def);
            }

            if (_logTransitions)
                Debug.Log($"[PoiManager] {def.displayName}: {oldState} -> {newState}", this);

            OnPoiStateChanged?.Invoke(def, oldState, newState);

            // Actualizar POI actual (el mas cercano en estado Active/Available)
            UpdateCurrentPoi();
        }

        public void SetPoiState(string poiId, PoiState newState)
        {
            if (TryGetPoi(poiId, out PoiDefinition def))
                SetPoiState(def, newState);
        }

        /// <summary>Inicia un encuentro en este POI (delegado a EncounterManager).</summary>
        public bool StartEncounter(string poiId, int encounterIndex)
        {
            if (!TryGetPoi(poiId, out PoiDefinition def)) return false;
            if (def.encounters == null || encounterIndex < 0 || encounterIndex >= def.encounters.Length) return false;

            PoiRuntimeState state = _poiStates[def.poiId];
            state.activeEncounterIndex = encounterIndex;
            state.activeEncounterState = EncounterState.Preparing;
            state.encounterStartTime = Time.time;

            SetPoiState(def, PoiState.Active);

            EncounterManager em = EncounterManager.Instance;
            if (em != null)
                return em.StartEncounter(def.encounters[encounterIndex], def);

            return false;
        }

        /// <summary>Completa el encuentro activo del POI.</summary>
        public void CompleteActiveEncounter(string poiId, bool victory)
        {
            if (!TryGetState(poiId, out PoiRuntimeState state)) return;

            state.activeEncounterState = victory ? EncounterState.Victory : EncounterState.Defeat;
            state.activeEncounterIndex = -1;

            // Si todos los encuentros del POI estan completados -> POI completado
            PoiDefinition def = _poiLookup[poiId];
            bool allDone = true;
            if (def.encounters != null)
            {
                foreach (EncounterDefinition enc in def.encounters)
                {
                    // En implementacion real, consultariamos EncounterManager
                }
            }

            if (allDone || def.encounters == null || def.encounters.Length == 0)
                SetPoiState(def, PoiState.Completed);
            else if (!def.sequentialEncounters)
                SetPoiState(def, PoiState.Available); // Volver a disponible para siguiente
        }

        public void UpdateObjectiveProgress(string poiId, string objectiveId, int progress)
        {
            if (!TryGetState(poiId, out PoiRuntimeState state)) return;
            state.objectiveProgress[objectiveId] = progress;
        }

        public int GetObjectiveProgress(string poiId, string objectiveId)
        {
            if (TryGetState(poiId, out PoiRuntimeState state) &&
                state.objectiveProgress.TryGetValue(objectiveId, out int p))
                return p;
            return 0;
        }

        // ---------- Integracion con Streaming ----------

        private void OnRegionActivated(string regionId)
        {
            // Cargar contenido de POIs de esta region
            foreach (PoiDefinition def in _poiDefinitions)
            {
                // En implementacion completa, cada POI tendria regionId
                // Por ahora, si la region coincide, cargamos contenido
            }
            ForceEvaluate();
        }

        private void OnRegionDeactivated(string regionId)
        {
            // Descargar contenido de POIs de esta region
            foreach (var kvp in _poiContentRoots)
            {
                // En implementacion completa, descargar si corresponde a region
            }
        }

        // ---------- Helpers ----------

        private Vector3 GetPlayerPosition()
        {
            RegionTracker tracker = RegionTracker.Instance;
            if (tracker == null) tracker = FindFirstObjectByType<RegionTracker>();
            if (tracker != null && tracker.Target != null)
                return tracker.Target.position;

            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.transform.position : Vector3.zero;
        }

        private void UpdateCurrentPoi()
        {
            RegionTracker tracker = RegionTracker.Instance;
            if (tracker == null) tracker = FindFirstObjectByType<RegionTracker>();
            if (tracker == null || tracker.Target == null) return;

            Vector2 playerXZ = new Vector2(tracker.Target.position.x, tracker.Target.position.z);
            PoiDefinition closest = null;
            float closestDist = float.MaxValue;

            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null) continue;
                PoiState state = GetState(def.poiId);
                if (state != PoiState.Active && state != PoiState.Available) continue;

                float dist = Vector2.Distance(playerXZ, def.worldPosition);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = def;
                }
            }

            _currentPoi = closest;
        }

        // ---------- Diagnostico ----------

        public string GetDebugSummary()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== PoiManager ===");
            sb.AppendLine($"POIs registrados: {_poiDefinitions.Length}");
            sb.AppendLine($"POI actual: {(_currentPoi != null ? _currentPoi.displayName : "ninguno")}");
            sb.AppendLine();
            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null) continue;
                PoiState s = GetState(def.poiId);
                sb.AppendLine($"{def.poiId} ({def.displayName}): {s}");
            }
            return sb.ToString();
        }

        private void OnGUI()
        {
            if (!_debugGizmos) return;
            GUILayout.BeginArea(new Rect(10, 300, 350, 400));
            GUILayout.Label(GetDebugSummary());
            GUILayout.EndArea();
        }

        private void OnDrawGizmosSelected()
        {
            if (!_debugGizmos) return;

            foreach (PoiDefinition def in _poiDefinitions)
            {
                if (def == null || !def.showGizmos) continue;

                PoiState state = GetState(def.poiId);
                Color c = state switch
                {
                    PoiState.Undiscovered => Color.gray,
                    PoiState.Discovered => Color.yellow,
                    PoiState.Available => Color.cyan,
                    PoiState.Active => Color.green,
                    PoiState.Completed => new Color(0.5f, 1f, 0.5f),
                    PoiState.Failed => Color.red,
                    PoiState.Disabled => Color.magenta,
                    _ => Color.white
                };

                Gizmos.color = c;
                Vector3 center = new Vector3(def.worldPosition.x, 0f, def.worldPosition.y);
                Gizmos.DrawWireSphere(center, def.activationRadius);
                Gizmos.color = new Color(c.r, c.g, c.b, 0.1f);
                Gizmos.DrawSphere(center, def.activationRadius);

                Gizmos.color = new Color(c.r, c.g, c.b, 0.3f);
                Gizmos.DrawWireSphere(center, def.interactionRadius);
            }
        }
    }
}