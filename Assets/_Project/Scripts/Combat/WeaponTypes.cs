using System;
using UnityEngine;

/// <summary>
/// Tipos de municion del proyecto. Cada arma consume SU propio tipo: la pistola
/// pesada no gasta balas de fusil y viceversa. Las granadas tambien se cuentan
/// aparte, porque no son "balas".
/// </summary>
public enum AmmoType
{
    HeavyPistol = 0,
    Rifle = 1,
    Grenade = 2
}

/// <summary>
/// Datos de un arma. Es una clase serializable para poder ajustar valores desde
/// el Inspector cuando el sistema se configure de forma persistente.
/// </summary>
[Serializable]
public class WeaponStats
{
    [Header("Identidad")]
    public string displayName = "Arma";
    public AmmoType ammoType = AmmoType.Rifle;

    [Header("Dano")]
    [Min(1)] public int damage = 10;
    [Min(1)] public int pellets = 1;

    [Header("Cadencia")]
    [Tooltip("Segundos entre disparos.")]
    [Min(0.02f)] public float fireRate = 0.1f;
    [Tooltip("Si es false, hay que volver a pulsar el clic para disparar.")]
    public bool automatic = true;

    [Header("Alcance y precision")]
    [Min(1f)] public float range = 120f;
    [Tooltip("Dispersion en grados con el arma baja (sin apuntar).")]
    [Min(0f)] public float hipSpread = 1.8f;
    [Tooltip("Dispersion en grados apuntando con el raton derecho.")]
    [Min(0f)] public float aimSpread = 0.25f;

    [Header("Municion")]
    [Min(1)] public int magazineSize = 30;
    [Min(0)] public int startingReserve = 120;
    [Min(1)] public int maxReserve = 240;
    [Min(0f)] public float reloadTime = 2f;

    [Header("Sensacion")]
    [Min(0f)] public float recoilKick = 0.03f;
    [Min(0f)] public float cameraShake = 0.03f;

    public WeaponStats Clone()
    {
        return (WeaponStats)MemberwiseClone();
    }
}

/// <summary>
/// Estado en tiempo de ejecucion de un arma: sus datos + cargador y reserva.
/// El HUD y el sistema de combate leen esta clase; no guardan contadores propios.
/// </summary>
public class WeaponRuntime
{
    public readonly WeaponStats Stats;
    public int Magazine;
    public int Reserve;
    public bool IsReloading;

    public WeaponRuntime(WeaponStats stats)
    {
        Stats = stats.Clone();
        Magazine = Mathf.Clamp(Stats.magazineSize, 0, Stats.magazineSize);
        Reserve = Mathf.Clamp(Stats.startingReserve, 0, Stats.maxReserve);
    }

    public bool IsMagazineFull => Magazine >= Stats.magazineSize;
    public bool IsMagazineEmpty => Magazine <= 0;
    public bool IsCompletelyEmpty => Magazine <= 0 && Reserve <= 0;
    public bool CanReload => !IsReloading && !IsMagazineFull && Reserve > 0;

    public float MagazinePercent => Stats.magazineSize <= 0 ? 0f : (float)Magazine / Stats.magazineSize;
    public float ReservePercent => Stats.maxReserve <= 0 ? 0f : (float)Reserve / Stats.maxReserve;
}
