using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Definicion de un sector logico dentro de una region.
    /// Un sector es una subdivision espacial de una region usada para
    /// decidir que contenido mantener cargado segun la proximidad del jugador.
    ///
    /// En E3 el terreno de la region se carga como escena completa; los
    /// sectores controlan activacion/desactivacion de objetos logicos
    /// (POIs, props, enemigos, carreteras) dentro de esa escena.
    /// </summary>
    [CreateAssetMenu(menuName = "CyberShooter/World/Sector Definition", fileName = "S_NewSector")]
    public class SectorDefinition : ScriptableObject
    {
        [Header("Identidad")]
        [SerializeField] private string sectorId = "S_NewSector";
        [SerializeField] private string regionId = "R00";
        [SerializeField] private string displayName = "";

        [Header("Espacio (metros, XZ del mundo)")]
        [Tooltip("Esquina suroeste del sector en coordenadas de mundo.")]
        [SerializeField] private Vector2 worldOrigin = Vector2.zero;
        [SerializeField, Min(16f)] private float sizeMeters = 256f;

        [Header("Contenido")]
        [Tooltip("Nombre de escena aditiva asociada al sector (opcional). Vacío si el sector depende de la escena de la región.")]
        [SerializeField] private string sceneName = "";
        [Tooltip("IDs de sectores que deben estar activos antes que este.")]
        [SerializeField] private string[] dependencies = new string[0];

        [Header("Carga")]
        [SerializeField, Min(0f)] private float loadPriority = 0f;
        [SerializeField] private bool forceKeepLoaded = false;

        public string SectorId => sectorId;
        public string RegionId => regionId;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? sectorId : displayName;
        public Vector2 WorldOrigin => worldOrigin;
        public float SizeMeters => Mathf.Max(16f, sizeMeters);
        public string SceneName => sceneName;
        public string[] Dependencies => dependencies;
        public float LoadPriority => loadPriority;
        public bool ForceKeepLoaded => forceKeepLoaded;

        public Rect WorldRect => new Rect(worldOrigin.x, worldOrigin.y, sizeMeters, sizeMeters);

        public bool Contains(Vector2 worldXZ) => WorldRect.Contains(worldXZ);

        private void OnValidate()
        {
            sizeMeters = Mathf.Max(16f, sizeMeters);
            if (string.IsNullOrEmpty(sectorId)) sectorId = name;
            if (string.IsNullOrEmpty(regionId)) regionId = "R00";
        }
    }
}
