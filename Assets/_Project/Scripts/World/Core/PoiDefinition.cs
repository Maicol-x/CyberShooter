using System;
using UnityEngine;

namespace CyberShooter.World
{
    /// <summary>
    /// Definicion completa de un Punto de Interes (POI).
    /// Es la unidad basica de contenido jugable en el mundo.
    /// Se crea como ScriptableObject para ser reutilizable y configurable.
    /// </summary>
    [CreateAssetMenu(menuName = "CyberShooter/World/POI Definition", fileName = "POI_New")]
    public class PoiDefinition : ScriptableObject
    {
        [Header("Identidad")]
        public string poiId = "";
        public string displayName = "";
        [TextArea] public string description = "";
        public PoiType poiType = PoiType.None;

        [Header("Posicion y area (XZ, metros)")]
        public Vector2 worldPosition = Vector2.zero;
        public float activationRadius = 50f;     // Radio para detectar jugador y activar POI
        public float interactionRadius = 10f;    // Radio para interaccion directa (E key)
        public float height = 20f;               // Altura vertical del area

        [Header("Estado inicial y requisitos")]
        public PoiState initialState = PoiState.Undiscovered;
        public string[] requiredCompletedPois = new string[0]; // POIs que deben completarse antes
        public string[] requiredCompletedEncounters = new string[0]; // Encuentros previos
        public int requiredPlayerLevel = 0;      // Nivel minimo (integracion futura)
        public bool autoDiscoverOnApproach = true; // Descubrir al entrar en activationRadius

        [Header("Encuentros asociados")]
        public EncounterDefinition[] encounters = new EncounterDefinition[0];
        public bool sequentialEncounters = false; // Si true, solo uno activo a la vez en orden

        [Header("Objetivos del POI (opcional, aparte de encuentros)")]
        public ObjectiveDefinition[] objectives = new ObjectiveDefinition[0];

        [Header("Interaccion y descubrimiento")]
        public bool showMarkerWhenUndiscovered = false; // Mostrar marcador "?" antes de descubrir
        public string discoverMessage = "";   // Mensaje al descubrir
        public AudioClip discoverSound;       // Sonido al descubrir

        [Header("Comportamiento")]
        public bool canBeRepeated = false;    // Si se puede repetir tras completar
        public float repeatCooldown = 300f;   // 5 min por defecto
        public bool lockAreaOnActive = false; // Bloquear salida suave mientras hay actividad
        public float softBoundaryRadius = 0f; // 0 = activationRadius * 1.5

        [Header("Recompensas por completar POI (integracion futura)")]
        public int xpReward = 0;
        public int currencyReward = 0;
        public string[] unlocks = new string[0];

        [Header("Audio/Ambiente")]
        public AudioClip ambientTrack;        // Musica/ambiente al estar en POI
        public AudioClip completionStinger;

        [Header("Visual/HUD")]
        public string mapIconName = "";       // Nombre de icono en mapa
        public Color markerColor = Color.cyan;
        public bool showDistanceOnHud = true;

        [Header("Debug")]
        public bool showGizmos = true;

        private void OnValidate()
        {
            activationRadius = Mathf.Max(1f, activationRadius);
            interactionRadius = Mathf.Max(1f, interactionRadius);
            height = Mathf.Max(1f, height);
            if (softBoundaryRadius <= 0f) softBoundaryRadius = activationRadius * 1.5f;
        }

        /// <summary>Rectangulo XZ del area de activacion.</summary>
        public Rect ActivationBounds => new Rect(
            worldPosition.x - activationRadius,
            worldPosition.y - activationRadius,
            activationRadius * 2f,
            activationRadius * 2f);

        /// <summary>Rectangulo XZ del area de interaccion.</summary>
        public Rect InteractionBounds => new Rect(
            worldPosition.x - interactionRadius,
            worldPosition.y - interactionRadius,
            interactionRadius * 2f,
            interactionRadius * 2f);

        /// <summary>True si posicion XZ esta en area de activacion.</summary>
        public bool IsInActivationRange(Vector2 worldXZ) => ActivationBounds.Contains(worldXZ);

        /// <summary>True si posicion XZ esta en area de interaccion.</summary>
        public bool IsInInteractionRange(Vector2 worldXZ) => InteractionBounds.Contains(worldXZ);

        /// <summary>True si posicion 3D esta en volumen de activacion.</summary>
        public bool IsInActivationRange(Vector3 worldPos) => IsInActivationRange(new Vector2(worldPos.x, worldPos.z)) &&
            worldPos.y >= worldPosition.y - height * 0.5f && worldPos.y <= worldPosition.y + height * 0.5f;
    }
}