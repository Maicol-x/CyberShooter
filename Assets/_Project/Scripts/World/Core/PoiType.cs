namespace CyberShooter.World
{
    /// <summary>
    /// Tipos de punto de interes. Sirven para categorizar y para iconos/HUD.
    /// </summary>
    public enum PoiType
    {
        None = 0,
        Gateway = 1,          // Punto de entrada/control
        Industrial = 2,       // Fabrica, procesado, almacen
        Settlement = 3,       // Asentamiento, poblado
        Landmark = 4,         // Punto de referencia natural/artificial
        Canyon = 5,           // Cañon, area natural peligrosa
        Military = 6,         // Base, puesto avanzado
        Research = 7,         // Laboratorio, instalacion cientifica
        Underground = 8,      // Bunker, minas, subterraneo
        Event = 9             // Evento temporal/dinamico
    }
}