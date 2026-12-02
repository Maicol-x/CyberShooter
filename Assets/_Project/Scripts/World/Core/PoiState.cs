namespace CyberShooter.World
{
    /// <summary>
    /// Estado de un POI en el mundo. Separado de RegionState (estado de guerra).
    /// </summary>
    public enum PoiState
    {
        /// <summary>No descubierto. El jugador no sabe que existe.</summary>
        Undiscovered = 0,

        /// <summary>Descubierto (visible en mapa/HUD) pero no disponible para actividad.</summary>
        Discovered = 1,

        /// <summary>Disponible: el jugador puede iniciar una actividad aqui.</summary>
        Available = 2,

        /// <summary>Actividad en curso (encuentro activo, objetivo en progreso).</summary>
        Active = 3,

        /// <summary>Completado con exito. Puede ofrecer recompensas residuales o cambiar a estado final.</summary>
        Completed = 4,

        /// <summary>Fallado/abandonado. Puede reintentarse segun configuracion.</summary>
        Failed = 5,

        /// <summary>Desactivado permanentemente (ej. destruido, historia).</summary>
        Disabled = 6
    }
}