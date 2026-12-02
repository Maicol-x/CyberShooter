using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberShooter.World
{
    /// <summary>
    /// Gestor de streaming del mundo (E3).
    ///
    /// Coordina la carga y descarga asincronica de regiones segun la
    /// proximidad del jugador. Cada region es una escena aditiva que se
    /// carga completa y se descarga cuando ya no es necesaria.
    ///
    /// Ciclo de vida por region:
    ///   Unloaded -> Loading -> Loaded -> Activating -> Active ->
    ///   Unloading -> Unloaded (o Failed en caso de error).
    ///
    /// Responsabilidades separadas:
    ///   - WorldService: registro geografico (donde esta cada region).
    ///   - RegionTracker: posicion del jugador y region/sector actual.
    ///   - WorldStreamingManager: decide que cargar/descargar y lo ejecuta.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public class WorldStreamingManager : MonoBehaviour
    {
        public static WorldStreamingManager Instance { get; private set; }

        /// <summary>Garantiza que exista una instancia en la escena (crea el GameObject si hace falta).</summary>
        public static WorldStreamingManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("WorldStreamingManager");
            Instance = go.AddComponent<WorldStreamingManager>();
            // No destruir al cambiar de escena: vive en la escena persistente.
            DontDestroyOnLoad(go);
            return Instance;
        }

        [Header("Registro de mundo")]
        [SerializeField] private WorldDefinition worldDefinition;

        [Header("Radio de streaming (metros)")]
        [Tooltip("Distancia desde el jugador a la que se solicita carga de una region.")]
        [SerializeField, Min(0f)] private float loadRadius = 1500f;
        [Tooltip("Distancia a la que se descarga una region. Debe ser mayor que loadRadius para evitar ping-pong.")]
        [SerializeField, Min(0f)] private float unloadRadius = 2200f;

        [Header("Frecuencia y limites")]
        [Tooltip("Cada cuántos segundos se reevaluan las necesidades de carga.")]
        [SerializeField, Min(0.05f)] private float updateInterval = 0.5f;
        [SerializeField, Min(1)] private int maxConcurrentLoads = 2;
        [SerializeField, Min(0)] private int maxRetries = 2;
        [SerializeField, Min(0f)] private float retryDelay = 2f;

        [Header("Diagnostico")]
        [SerializeField] private bool logTransitions = true;
        [SerializeField] private bool drawGizmos = true;

        // Estado de cada region registrada
        private readonly Dictionary<string, RegionInfo> _regionInfos = new Dictionary<string, RegionInfo>();
        // Operaciones async en curso (sceneName -> AsyncOperation)
        private readonly Dictionary<string, AsyncOperation> _pendingLoads = new Dictionary<string, AsyncOperation>();
        private readonly Dictionary<string, AsyncOperation> _pendingUnloads = new Dictionary<string, AsyncOperation>();

        private RegionTracker _regionTracker;
        private float _nextEvaluateTime;
        private bool _initialized;

        public bool IsInitialized => _initialized;
        public IReadOnlyDictionary<string, RegionInfo> RegionInfos => _regionInfos;
        public int PendingLoadCount => _pendingLoads.Count;
        public int PendingUnloadCount => _pendingUnloads.Count;

        /// <summary>Fuerza una reevaluacion inmediata (teletransporte, respawn, etc.).</summary>
        public void ForceReevaluate()
        {
            _nextEvaluateTime = 0f;
            if (_initialized) EvaluateStreamingNeeds();
        }

        /// <summary>Solicita la carga de una region por su ID. Si la escena no esta cargada, la inicia.</summary>
        public void RequestLoadRegion(string regionId, string sceneName)
        {
            if (!_initialized || string.IsNullOrEmpty(regionId)) return;

            RegionDefinition region = worldDefinition.FindRegion(regionId);
            if (region == null)
            {
                Debug.LogWarning($"[WorldStreamingManager] Region no registrada: {regionId}", this);
                return;
            }

            // Si ya esta cargada o en progreso, no hacer nada.
            if (_regionInfos.TryGetValue(regionId, out RegionInfo info))
            {
                if (info.State == SectorState.Active || info.State == SectorState.Loaded ||
                    info.State == SectorState.Activating)
                    return;
                if (info.LoadOperation != null || _pendingLoads.ContainsKey(sceneName))
                    return;
            }

            StartLoadRegion(region, sceneName);
        }

        /// <summary>True si la region esta cargada y activa (o en proceso de activacion).</summary>
        public bool IsRegionLoaded(string regionId)
        {
            if (!_initialized || string.IsNullOrEmpty(regionId)) return false;
            if (!_regionInfos.TryGetValue(regionId, out RegionInfo info)) return false;
            return info.State == SectorState.Active || info.State == SectorState.Loaded ||
                   info.State == SectorState.Activating;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[WorldStreamingManager] Ya existe una instancia. Se destruye esta.", this);
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (worldDefinition == null)
            {
                WorldService ws = WorldService.Instance;
                if (ws != null && ws.World != null)
                    worldDefinition = ws.World;
            }

            if (worldDefinition == null)
            {
                Debug.LogError("[WorldStreamingManager] Falta asignar el WorldDefinition y no se encontro en WorldService.", this);
                return;
            }

            // Registrar todas las regiones del mundo en estado Unloaded
            foreach (RegionDefinition region in worldDefinition.Regions)
            {
                if (region == null) continue;
                if (!_regionInfos.ContainsKey(region.RegionId))
                    _regionInfos[region.RegionId] = new RegionInfo(region);
            }

            _regionTracker = FindAnyObjectByType<RegionTracker>();
            if (_regionTracker == null)
                Debug.LogWarning("[WorldStreamingManager] No se encontro RegionTracker en la escena.", this);

            _initialized = true;
            Debug.Log($"[WorldStreamingManager] Inicializado con {_regionInfos.Count} region(es).", this);
        }

        private void Start()
        {
            // Primera evaluacion inmediata para cargar la region de inicio
            if (_initialized)
            {
                _nextEvaluateTime = 0f;
                EvaluateStreamingNeeds();
            }
        }

        private void Update()
        {
            if (!_initialized || Time.time < _nextEvaluateTime) return;
            _nextEvaluateTime = Time.time + updateInterval;

            // Completar operaciones async pendientes
            ProcessPendingOperations();

            // Reevaluar necesidades de carga/descarga
            EvaluateStreamingNeeds();
        }

        /// <summary>Completa operaciones asincronicas terminadas y gestiona fallos.</summary>
        private void ProcessPendingOperations()
        {
            // Cargas terminadas
            var finishedLoads = new List<string>();
            foreach (var kvp in _pendingLoads)
            {
                AsyncOperation op = kvp.Value;
                if (op == null) continue;

                if (op.isDone)
                {
                    finishedLoads.Add(kvp.Key);
                    string sceneName = kvp.Key;
                    RegionInfo info = GetRegionInfoByScene(sceneName);
                    if (info == null) continue;

                    Scene loadedScene = SceneManager.GetSceneByName(sceneName);
                    if (loadedScene.IsValid())
                    {
                        info.LoadedScene = loadedScene;
                        info.State = SectorState.Loaded; // SectorState se reusa para regiones
                        ActivateRegion(info);
                    }
                    else
                    {
                        SetRegionFailed(info, "La escena cargo pero no es valida.");
                    }
                }
                else if (op.progress >= 0.9f && !op.allowSceneActivation)
                {
                    // Permitir activacion automaticamente al llegar al 90%
                    op.allowSceneActivation = true;
                }
            }

            foreach (string sceneName in finishedLoads)
                _pendingLoads.Remove(sceneName);

            // Descargas terminadas
            var finishedUnloads = new List<string>();
            foreach (var kvp in _pendingUnloads)
            {
                AsyncOperation op = kvp.Value;
                if (op == null || !op.isDone) continue;

                finishedUnloads.Add(kvp.Key);
                string sceneName = kvp.Key;
                RegionInfo info = GetRegionInfoByScene(sceneName);
                if (info != null)
                {
                    info.State = SectorState.Unloaded;
                    info.LoadedScene = default;
                    info.LoadOperation = null;
                    info.UnloadOperation = null;
                    info.Retries = 0;
                    if (logTransitions)
                        Debug.Log($"[WorldStreamingManager] Region descargada: {info.Region.RegionId}", this);
                }
            }

            foreach (string sceneName in finishedUnloads)
                _pendingUnloads.Remove(sceneName);
        }

        /// <summary>Decide que regiones cargar y cuales descargar segun la posicion del jugador.</summary>
        private void EvaluateStreamingNeeds()
        {
            if (!_initialized || worldDefinition == null || _regionTracker == null)
                return;

            // Obtener posicion del jugador (usar RegionTracker o fallback)
            Vector3 playerPos;
            if (_regionTracker != null && _regionTracker.Target != null)
                playerPos = _regionTracker.Target.position;
            else
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player == null) return;
                playerPos = player.transform.position;
            }

            Vector2 playerXZ = new Vector2(playerPos.x, playerPos.z);

            // Determinar regiones candidatas a cargar (dentro de loadRadius)
            var candidatesToLoad = new List<RegionDefinition>();
            var regionsToKeep = new HashSet<string>();

            foreach (RegionDefinition region in worldDefinition.Regions)
            {
                if (region == null) continue;

                float dist = DistanceToRegion(playerXZ, region);
                if (dist <= loadRadius)
                {
                    candidatesToLoad.Add(region);
                    regionsToKeep.Add(region.RegionId);
                }
            }

            // Cargar regiones candidatas que no esten cargadas ni en progreso
            int loadsStarted = 0;
            foreach (RegionDefinition region in candidatesToLoad)
            {
                if (loadsStarted >= maxConcurrentLoads) break;

                RegionInfo info = GetOrCreateRegionInfo(region);
                if (info.State == SectorState.Active || info.State == SectorState.Loaded ||
                    info.State == SectorState.Activating || _pendingLoads.ContainsKey(region.RegionId + "_scene") ||
                    _pendingUnloads.ContainsKey(region.RegionId + "_scene"))
                {
                    regionsToKeep.Add(region.RegionId);
                    continue;
                }

                if (info.State == SectorState.Failed)
                {
                    if (info.Retries >= maxRetries) continue;
                    if (Time.time < info.NextRetryTime) continue;
                }

                string sceneName = GetRegionSceneName(region);
                if (string.IsNullOrEmpty(sceneName)) continue;

                StartLoadRegion(region, sceneName);
                loadsStarted++;
                regionsToKeep.Add(region.RegionId);
            }

            // Descargar regiones que ya no son necesarias
            foreach (var kvp in _regionInfos)
            {
                string regionId = kvp.Key;
                RegionInfo info = kvp.Value;

                if (regionsToKeep.Contains(regionId)) continue;
                if (info.State == SectorState.Unloaded || info.State == SectorState.Failed) continue;
                if (_pendingUnloads.ContainsKey(regionId + "_scene")) continue;

                // Solo descargar si esta fuera de unloadRadius
                RegionDefinition region = info.Region;
                float dist = DistanceToRegion(playerXZ, region);
                if (dist > unloadRadius)
                {
                    StartUnloadRegion(region);
                }
            }
        }

        private void StartLoadRegion(RegionDefinition region, string sceneName)
        {
            RegionInfo info = GetOrCreateRegionInfo(region);
            if (info.State != SectorState.Unloaded && info.State != SectorState.Failed) return;

            // Verificar que no este ya cargada
            if (SceneManager.GetSceneByName(sceneName).IsValid())
            {
                info.LoadedScene = SceneManager.GetSceneByName(sceneName);
                info.State = SectorState.Loaded;
                ActivateRegion(info);
                return;
            }

            info.State = SectorState.Loading;
            info.Retries++;
            info.LastAttemptTime = Time.time;
            info.NextRetryTime = Time.time + retryDelay;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (op == null)
            {
                SetRegionFailed(info, "LoadSceneAsync retorno null.");
                return;
            }

            op.allowSceneActivation = false; // Activamos manualmente despues de Loaded
            _pendingLoads[sceneName] = info.LoadOperation = op;

            if (logTransitions)
                Debug.Log($"[WorldStreamingManager] Cargando region: {region.RegionId} ({sceneName})", this);
        }

        private void ActivateRegion(RegionInfo info)
        {
            if (info.State != SectorState.Loaded) return;

            info.State = SectorState.Activating;

            Scene scene = info.LoadedScene;
            if (!scene.IsValid())
            {
                SetRegionFailed(info, "La escena no es valida para activar.");
                return;
            }

            // Activar objetos raiz de la escena
            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject root in roots)
                root.SetActive(true);

            info.State = SectorState.Active;
            info.LastActivateTime = Time.time;

            if (logTransitions)
                Debug.Log($"[WorldStreamingManager] Region activa: {info.Region.RegionId}", this);
        }

        private void StartUnloadRegion(RegionDefinition region)
        {
            RegionInfo info = GetOrCreateRegionInfo(region);
            if (info.State == SectorState.Unloading || info.State == SectorState.Unloaded) return;

            // No descargar si hay operaciones pendientes
            string sceneName = GetRegionSceneName(region);
            if (!string.IsNullOrEmpty(sceneName) && _pendingLoads.ContainsKey(sceneName)) return;

            Scene scene = info.LoadedScene;
            if (!scene.IsValid())
            {
                info.State = SectorState.Unloaded;
                return;
            }

            // Desactivar objetos raiz antes de descargar
            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject root in roots)
                root.SetActive(false);

            info.State = SectorState.Unloading;

            AsyncOperation op = SceneManager.UnloadSceneAsync(sceneName);
            if (op == null)
            {
                info.State = SectorState.Unloaded;
                return;
            }

            _pendingUnloads[sceneName] = info.UnloadOperation = op;

            if (logTransitions)
                Debug.Log($"[WorldStreamingManager] Descargando region: {region.RegionId} ({sceneName})", this);
        }

        private void SetRegionFailed(RegionInfo info, string reason)
        {
            info.State = SectorState.Failed;
            info.LastError = reason;
            info.NextRetryTime = Time.time + retryDelay;
            Debug.LogWarning($"[WorldStreamingManager] Region fallida: {info.Region.RegionId} - {reason}", this);
        }

        // ---------- Helpers ----------

        private RegionInfo GetOrCreateRegionInfo(RegionDefinition region)
        {
            if (!_regionInfos.TryGetValue(region.RegionId, out RegionInfo info))
            {
                info = new RegionInfo(region);
                _regionInfos[region.RegionId] = info;
            }
            return info;
        }

        private RegionInfo GetRegionInfoByScene(string sceneName)
        {
            foreach (var kvp in _regionInfos)
            {
                if (GetRegionSceneName(kvp.Value.Region) == sceneName)
                    return kvp.Value;
            }
            return null;
        }

        private string GetRegionSceneName(RegionDefinition region)
        {
            // La escena de una region se espera como "{regionId}_Terrain" en
            // Assets/_Project/Scenes/World/{regionId}/ o el nombre configurado en WorldEntryPoint.
            return $"{region.RegionId}_Terrain";
        }

        private static float DistanceToRegion(Vector2 point, RegionDefinition region)
        {
            Rect rect = region.WorldRect;
            if (rect.Contains(point)) return 0f;

            float dx = Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax);
            float dy = Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // ---------- Diagnostico ----------
        public string GetDebugSummary()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== WorldStreamingManager ===");
            sb.AppendLine($"Regiones registradas: {_regionInfos.Count}");
            sb.AppendLine($"Cargas pendientes: {_pendingLoads.Count}");
            sb.AppendLine($"Descargas pendientes: {_pendingUnloads.Count}");
            sb.AppendLine($"Load radius: {loadRadius} m | Unload radius: {unloadRadius} m");
            sb.AppendLine();

            foreach (var kvp in _regionInfos)
            {
                RegionInfo info = kvp.Value;
                sb.AppendLine($"{info.Region.RegionId}: {info.State} | " +
                              $"Escena: {info.LoadedScene.name} | " +
                              $"Retries: {info.Retries} | " +
                              $"Error: {info.LastError ?? "-"}");
            }

            return sb.ToString();
        }

        private void OnGUI()
        {
            if (!drawGizmos) return;
            // Diagnostico simple en pantalla (esquina superior izquierda)
            GUILayout.BeginArea(new Rect(10, 10, 400, 300));
            GUILayout.Label(GetDebugSummary());
            GUILayout.EndArea();
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || worldDefinition == null) return;

            Vector3 center = _regionTracker != null && _regionTracker.Target != null
                ? _regionTracker.Target.position
                : Vector3.zero;

            Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
            Gizmos.DrawSphere(center, loadRadius);

            Gizmos.color = new Color(1f, 0.5f, 0f, 0.1f);
            Gizmos.DrawSphere(center, unloadRadius);

            foreach (RegionDefinition region in worldDefinition.Regions)
            {
                if (region == null) continue;
                RegionInfo info = GetOrCreateRegionInfo(region);
                Color c = info.State switch
                {
                    SectorState.Active => Color.green,
                    SectorState.Loading => Color.yellow,
                    SectorState.Loaded => Color.cyan,
                    SectorState.Activating => Color.magenta,
                    SectorState.Unloading => new Color(1f, 0.5f, 0f),
                    SectorState.Failed => Color.red,
                    _ => Color.white
                };
                Gizmos.color = c;
                Vector3 rectCenter = new Vector3(region.WorldRect.center.x, 0f, region.WorldRect.center.y);
                Gizmos.DrawWireCube(rectCenter, new Vector3(region.WorldRect.width, 1f, region.WorldRect.height));
            }
        }
    }

    /// <summary>Informacion de estado de una region en el sistema de streaming.</summary>
    [Serializable]
    public class RegionInfo
    {
        public RegionDefinition Region { get; }
        public SectorState State { get; set; } = SectorState.Unloaded;
        public Scene LoadedScene { get; set; }
        public AsyncOperation LoadOperation { get; set; }
        public AsyncOperation UnloadOperation { get; set; }
        public int Retries { get; set; }
        public float LastAttemptTime { get; set; }
        public float NextRetryTime { get; set; }
        public float LastActivateTime { get; set; }
        public string LastError { get; set; }

        public RegionInfo(RegionDefinition region)
        {
            Region = region;
        }
    }
}
