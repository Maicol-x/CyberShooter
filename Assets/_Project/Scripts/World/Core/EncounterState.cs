namespace CyberShooter.World
{
    /// <summary>
    /// Ciclo de vida de un encuentro de combate.
    /// </summary>
    public enum EncounterState
    {
        /// <summary>No iniciado. Esperando condiciones de activacion.</summary>
        Dormant = 0,

        /// <summary>Preparando: spawneando enemigos, configurando area, avisando al jugador.</summary>
        Preparing = 1,

        /// <summary>Encuentro activo: el jugador esta dentro del area y el combate esta en curso.</summary>
        Active = 2,

        /// <summary>Resolviendo: comprobando condiciones de victoria/derrota, limpiando.</summary>
        Resolving = 3,

        /// <summary>Victoria: condiciones de victoria cumplidas.</summary>
        Victory = 4,

        /// <summary>Derrota: jugador muerto o condiciones de fracaso.</summary>
        Defeat = 5,

        /// <summary>Abandonado: jugador salio del area sin resolver.</summary>
        Abandoned = 6,

        /// <summary>Error: no se pudo inicializar (prefab faltante, posicion invalida, etc.).</summary>
        Error = 7
    }
}