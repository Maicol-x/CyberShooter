using System;
using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Una carretera o camino dentro de una region. Los puntos son coordenadas
    /// XZ del mundo; la altura se deduce del terreno al generar la malla.
    /// </summary>
    [Serializable]
    public class RoadDefinition
    {
        public string roadId = "road";
        [Min(2f)] public float width = 7.5f;
        public bool dirt = false;
        public Vector2[] points = new Vector2[0];
    }

    /// <summary>
    /// Red de carreteras de una region. Es un asset de datos para que el
    /// generador de terreno, la navegacion y las pruebas usen la misma fuente.
    /// </summary>
    [CreateAssetMenu(menuName = "CyberShooter/World/Road Network", fileName = "RoadNetwork")]
    public class RoadNetworkDefinition : ScriptableObject
    {
        [SerializeField] private RoadDefinition[] roads = new RoadDefinition[0];

        public RoadDefinition[] Roads => roads;

        public RoadDefinition Find(string roadId)
        {
            if (roads == null || string.IsNullOrEmpty(roadId)) return null;
            for (int i = 0; i < roads.Length; i++)
            {
                if (roads[i] != null && roads[i].roadId == roadId) return roads[i];
            }
            return null;
        }
    }
}
