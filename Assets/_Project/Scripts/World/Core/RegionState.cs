namespace CyberShooter.World
{
    /// <summary>
    /// Estado de guerra de una region. En E1 solo se almacena el estado inicial:
    /// la simulacion dinamica llega en una etapa posterior.
    /// </summary>
    public enum RegionState
    {
        Operational = 0,
        Threatened = 1,
        Contested = 2,
        Lost = 3,
        Recovered = 4
    }
}
