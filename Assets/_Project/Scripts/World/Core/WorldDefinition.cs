using System.Collections.Generic;
using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Registro global del mundo: contiene las regiones que existen y como se
    /// relacionan con el mapa de referencia. Es un asset de datos, no codigo.
    /// </summary>
    [CreateAssetMenu(menuName = "CyberShooter/World/World Definition", fileName = "World_New")]
    public class WorldDefinition : ScriptableObject
    {
        [Header("Identidad")]
        [SerializeField] private string worldId = "World_Provisional";
        [Tooltip("Hemisferio o conjunto geografico al que pertenece este registro.")]
        [SerializeField] private string region = "North Hemisphere";

        [Header("Regiones")]
        [SerializeField] private RegionDefinition[] regions = new RegionDefinition[0];

        public string WorldId => worldId;
        public string GeographicRegion => region;
        public IReadOnlyList<RegionDefinition> Regions => regions;

        /// <summary>Busca una region por ID (sin distinguir mayusculas).</summary>
        public RegionDefinition FindRegion(string id)
        {
            if (string.IsNullOrEmpty(id) || regions == null) return null;

            for (int i = 0; i < regions.Length; i++)
            {
                RegionDefinition r = regions[i];
                if (r == null) continue;
                if (string.Equals(r.RegionId, id, System.StringComparison.OrdinalIgnoreCase))
                    return r;
            }

            return null;
        }

        /// <summary>Region que contiene una posicion XZ del mundo. Null si cae fuera de todas.</summary>
        public RegionDefinition FindRegionAt(Vector2 worldXZ)
        {
            if (regions == null) return null;

            for (int i = 0; i < regions.Length; i++)
            {
                RegionDefinition r = regions[i];
                if (r != null && r.Contains(worldXZ)) return r;
            }

            return null;
        }

        private void OnValidate()
        {
            if (regions == null) return;

            // Detecta IDs duplicados o vacios en el editor.
            var seen = new HashSet<string>();
            for (int i = 0; i < regions.Length; i++)
            {
                RegionDefinition r = regions[i];
                if (r == null) continue;
                if (string.IsNullOrEmpty(r.RegionId))
                {
                    Debug.LogWarning("[WorldDefinition] Region sin ID en el indice " + i + ".", this);
                    continue;
                }
                if (!seen.Add(r.RegionId.ToLowerInvariant()))
                    Debug.LogWarning("[WorldDefinition] ID de region duplicado: " + r.RegionId, this);
            }
        }
    }
}
