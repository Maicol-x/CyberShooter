namespace CyberShooter.World
{
    /// <summary>
    /// Ciclo de vida de un sector de streaming.
    /// Estados explicitos para evitar operaciones en curso bloqueadas o duplicadas.
    /// </summary>
    public enum SectorState
    {
        /// <summary>No cargado. Ninguna escena ni contenido en memoria.</summary>
        Unloaded = 0,

        /// <summary>Carga asincronica en curso.</summary>
        Loading = 1,

        /// <summary>Escena cargada pero no activada (objetos inactivos).</summary>
        Loaded = 2,

        /// <summary>Transicionando a activo (activando objetos, inicializando).</summary>
        Activating = 3,

        /// <summary>Cargado y activo. El jugador puede interactuar con su contenido.</summary>
        Active = 4,

        /// <summary>Descarga asincronica en curso.</summary>
        Unloading = 5,

        /// <summary>Fallo en carga o descarga. Requiere reintento o intervención.</summary>
        Failed = 6
    }
}
