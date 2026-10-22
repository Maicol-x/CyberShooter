using UnityEngine;

public interface IControllableVehicle
{
    bool IsOccupied { get; }
    GameObject Driver { get; }
    float SpeedMetersPerSecond { get; }
    bool TryEnter(GameObject driver);
    bool TryExit(GameObject driver);
}
