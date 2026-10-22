using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Definicion de una region del mundo.
    /// Es la unidad de geografia, de estado de guerra y (mas adelante) de streaming.
    /// Todos los valores son datos: no hay coordenadas ni identificadores en codigo.
    /// </summary>
    [CreateAssetMenu(menuName = "CyberShooter/World/Region Definition", fileName = "R_NewRegion")]
    public class RegionDefinition : ScriptableObject
    {
        [Header("Identidad")]
        [SerializeField] private string regionId = "R00";
        [SerializeField] private string displayName = "";
        [Tooltip("Marca el contenido como provisional: aun no es geografia o narrativa definitiva.")]
        [SerializeField] private bool provisional = true;

        [Header("Espacio jugable (metros)")]
        [Tooltip("Esquina suroeste de la region en la rejilla global del mundo.")]
        [SerializeField] private Vector2 worldOrigin = Vector2.zero;
        [SerializeField] private Vector2 sizeMeters = new Vector2(2048f, 2048f);
        [Tooltip("Lado de la celda de streaming. No se autora por sector: se deduce del tamano de la region.")]
        [SerializeField, Min(16f)] private float sectorSize = 256f;

        [Header("Geografia (mapa de referencia)")]
        [Tooltip("Posicion normalizada del pin sobre la imagen del mapa (0..1).")]
        [SerializeField, Range(0f, 1f)] private float mapAnchorX = 0.5f;
        [SerializeField, Range(0f, 1f)] private float mapAnchorY = 0.5f;

        [Header("Estado y conexiones")]
        [SerializeField] private RegionState initialState = RegionState.Threatened;
        [Tooltip("IDs de las regiones con las que comparte frontera. Vacio en el vertical slice.")]
        [SerializeField] private string[] adjacentRegionIds = new string[0];

        public string RegionId => regionId;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? regionId : displayName;
        public bool IsProvisional => provisional;
        public Vector2 WorldOrigin => worldOrigin;
        public Vector2 SizeMeters => sizeMeters;
        public float SectorSize => Mathf.Max(16f, sectorSize);
        public float MapAnchorX => mapAnchorX;
        public float MapAnchorY => mapAnchorY;
        public RegionState InitialState => initialState;
        public string[] AdjacentRegionIds => adjacentRegionIds;

        /// <summary>Rectangulo de la region en coordenadas de mundo (XZ).</summary>
        public Rect WorldRect => new Rect(worldOrigin.x, worldOrigin.y, sizeMeters.x, sizeMeters.y);

        public Vector2Int SectorCount
        {
            get
            {
                float s = SectorSize;
                int x = Mathf.Max(1, Mathf.CeilToInt(sizeMeters.x / s));
                int y = Mathf.Max(1, Mathf.CeilToInt(sizeMeters.y / s));
                return new Vector2Int(x, y);
            }
        }

        /// <summary>True si la posicion XZ del mundo cae dentro de la region.</summary>
        public bool Contains(Vector2 worldXZ)
        {
            return WorldRect.Contains(worldXZ);
        }

        /// <summary>Sector (X, Y) que contiene una posicion XZ del mundo.</summary>
        public Vector2Int GetSector(Vector2 worldXZ)
        {
            return GetSectorFromLocal(worldXZ - worldOrigin);
        }

        /// <summary>Sector (X, Y) a partir de una posicion local de la region.</summary>
        public Vector2Int GetSectorFromLocal(Vector2 localXZ)
        {
            Vector2Int count = SectorCount;
            int x = Mathf.FloorToInt(localXZ.x / SectorSize);
            int y = Mathf.FloorToInt(localXZ.y / SectorSize);
            return new Vector2Int(Mathf.Clamp(x, 0, count.x - 1), Mathf.Clamp(y, 0, count.y - 1));
        }

        /// <summary>Centro en mundo (XZ) de un sector.</summary>
        public Vector2 GetSectorCenter(Vector2Int sector)
        {
            float s = SectorSize;
            return new Vector2(
                worldOrigin.x + (sector.x + 0.5f) * s,
                worldOrigin.y + (sector.y + 0.5f) * s);
        }

        private void OnValidate()
        {
            sizeMeters.x = Mathf.Max(16f, sizeMeters.x);
            sizeMeters.y = Mathf.Max(16f, sizeMeters.y);
            sectorSize = Mathf.Clamp(sectorSize, 16f, Mathf.Min(sizeMeters.x, sizeMeters.y));
            if (string.IsNullOrEmpty(regionId)) regionId = name;
        }
    }
}
