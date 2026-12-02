using System;
using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Sigue una posicion (normalmente el jugador) y notifica en que region y
    /// sector esta. No carga ni descarga nada: eso es responsabilidad del
    /// streaming, que se implementara en una etapa posterior.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RegionTracker : MonoBehaviour
    {
        public static RegionTracker Instance { get; private set; }

        [Header("Referencias")]
        [SerializeField] private WorldService worldService;
        [Tooltip("Transform que se sigue. Si se deja vacio se busca el objeto con tag Player.")]
        [SerializeField] private Transform _target;

        /// <summary>Transform seguido. Puede ser nulo si no se ha resuelto.</summary>
        public Transform Target => _target;

        [Header("Frecuencia")]
        [SerializeField, Min(0.02f)] private float updateInterval = 0.2f;
        [SerializeField] private bool logChanges = true;

        /// <summary>Region actual. Null cuando la posicion cae fuera de todas las regiones.</summary>
        public RegionDefinition CurrentRegion { get; private set; }

        /// <summary>Sector actual dentro de la region (X, Y).</summary>
        public Vector2Int CurrentSector { get; private set; }

        /// <summary>True si la posicion esta dentro de alguna region registrada.</summary>
        public bool HasRegion => CurrentRegion != null;

        /// <summary>Se dispara al entrar o salir de una region (null al salir de todas).</summary>
        public event Action<RegionDefinition> RegionChanged;

        /// <summary>Se dispara al cambiar de sector dentro de la region actual.</summary>
        public event Action<RegionDefinition, Vector2Int> SectorChanged;

        private float _nextEvaluateTime;
        private bool _initialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[RegionTracker] Ya existe una instancia. Se destruye esta.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (worldService == null) worldService = WorldService.Instance;
            if (_target == null) ResolveTarget();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            Evaluate();
        }

        private void Update()
        {
            if (Time.time < _nextEvaluateTime) return;
            _nextEvaluateTime = Time.time + updateInterval;
            Evaluate();
        }

        /// <summary>Fuerza una evaluacion inmediata (utilidad de pruebas).</summary>
        public void ForceEvaluate()
        {
            Evaluate();
        }

        private void ResolveTarget()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) _target = player.transform;
        }

        private void Evaluate()
        {
            if (worldService == null) worldService = WorldService.Instance;
            if (_target == null)
            {
                ResolveTarget();
                if (_target == null) return;
            }
            if (worldService == null || !worldService.IsReady) return;

            Vector2 xz = new Vector2(_target.position.x, _target.position.z);

            RegionDefinition region = null;
            worldService.TryGetRegionAt(xz, out region);

            Vector2Int sector = region != null ? region.GetSector(xz) : Vector2Int.zero;

            bool firstEvaluation = !_initialized;
            bool regionChanged = region != CurrentRegion;
            bool sectorChanged = sector != CurrentSector;

            CurrentRegion = region;
            CurrentSector = sector;

            if (firstEvaluation)
            {
                _initialized = true;
                if (logChanges) LogCurrentState();
                if (region != null)
                {
                    RegionChanged?.Invoke(region);
                    SectorChanged?.Invoke(region, sector);
                }
                return;
            }

            if (regionChanged)
            {
                if (logChanges)
                {
                    if (region == null)
                        Debug.Log("[RegionTracker] Fuera de toda region registrada.");
                    else
                        Debug.Log("[RegionTracker] Region: " + region.DisplayName + " (" + region.RegionId + ") | Sector " + sector);
                }

                RegionChanged?.Invoke(region);
                SectorChanged?.Invoke(region, sector);
                return;
            }

            if (sectorChanged)
            {
                if (logChanges)
                    Debug.Log("[RegionTracker] Sector " + sector + " en " + region.RegionId);

                SectorChanged?.Invoke(region, sector);
            }
        }

        private void LogCurrentState()
        {
            if (CurrentRegion == null)
            {
                Debug.Log("[RegionTracker] Sin region: la posicion esta fuera del registro.");
                return;
            }

            Debug.Log("[RegionTracker] Region: " + CurrentRegion.DisplayName +
                      " (" + CurrentRegion.RegionId + ")" +
                      " | Sector " + CurrentSector +
                      " de " + CurrentRegion.SectorCount +
                      " | Posicion " + _target.position.ToString("F1"));
        }
    }
}
