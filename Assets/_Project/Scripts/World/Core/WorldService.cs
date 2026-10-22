using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Servicio de mundo: punto unico de consulta del registro de regiones.
    /// Vive en la escena persistente (00_Bootstrap) y no depende de la escena activa.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class WorldService : MonoBehaviour
    {
        public static WorldService Instance { get; private set; }

        [SerializeField] private WorldDefinition world;

        public WorldDefinition World => world;
        public bool IsReady => world != null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[WorldService] Ya existe una instancia activa. Se ignora esta.", this);
                return;
            }

            Instance = this;

            if (world == null)
            {
                Debug.LogError("[WorldService] Falta asignar el WorldDefinition.", this);
                return;
            }

            Debug.Log("[WorldService] Mundo cargado: " + world.WorldId +
                      " (" + world.GeographicRegion + ") con " + world.Regions.Count + " region(es).", this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Region que contiene una posicion XZ del mundo.</summary>
        public bool TryGetRegionAt(Vector2 worldXZ, out RegionDefinition region)
        {
            region = world != null ? world.FindRegionAt(worldXZ) : null;
            return region != null;
        }

        /// <summary>Region por ID.</summary>
        public bool TryGetRegion(string regionId, out RegionDefinition region)
        {
            region = world != null ? world.FindRegion(regionId) : null;
            return region != null;
        }

        /// <summary>Sector de una region para una posicion XZ del mundo.</summary>
        public Vector2Int GetSector(RegionDefinition region, Vector2 worldXZ)
        {
            return region != null ? region.GetSector(worldXZ) : Vector2Int.zero;
        }
    }
}
