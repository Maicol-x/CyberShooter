using System;
using UnityEngine;

/// <summary>
/// Inventario y lanzamiento de granadas. Las granadas no comparten municion con
/// las armas: tienen su propio contador y se lanzan con G.
/// </summary>
public class GrenadeSystem : MonoBehaviour
{
    [Header("Inventario")]
    [SerializeField, Min(0)] private int maxGrenades = 3;
    [SerializeField, Min(0)] private int startingGrenades = 3;

    [Header("Lanzamiento")]
    [SerializeField, Min(1f)] private float throwForce = 12f;
    [SerializeField, Min(0.1f)] private float throwCooldown = 0.8f;
    [SerializeField, Min(0.2f)] private float fuseTime = 2.4f;
    [SerializeField, Min(0.5f)] private float explosionRadius = 5f;
    [SerializeField, Min(1)] private int explosionDamage = 70;

    private Camera _camera;
    private float _nextThrowTime;
    private int _grenades;

    public event Action OnGrenadeThrown;

    public int CurrentGrenades => _grenades;
    public int MaxGrenades => maxGrenades;
    public bool CanAddGrenades => _grenades < maxGrenades;

    private void Awake()
    {
        _camera = Camera.main;
        _grenades = Mathf.Clamp(startingGrenades, 0, maxGrenades);
    }

    public bool TryThrow()
    {
        if (_grenades <= 0 || Time.time < _nextThrowTime) return false;

        if (_camera == null) _camera = Camera.main;
        Vector3 direction = _camera != null ? _camera.transform.forward : transform.forward;
        if (direction.sqrMagnitude < 0.001f) direction = transform.forward;
        direction.Normalize();

        Vector3 origin = transform.position + Vector3.up * 1.25f + direction * 0.55f;

        _grenades--;
        _nextThrowTime = Time.time + throwCooldown;

        GrenadeProjectile.Spawn(origin, direction, throwForce, fuseTime, explosionRadius,
                                explosionDamage, transform.root);

        OnGrenadeThrown?.Invoke();
        return true;
    }

    public int AddGrenades(int amount)
    {
        if (amount <= 0) return 0;

        int before = _grenades;
        _grenades = Mathf.Clamp(_grenades + amount, 0, maxGrenades);
        return _grenades - before;
    }

    private void OnValidate()
    {
        maxGrenades = Mathf.Max(0, maxGrenades);
        startingGrenades = Mathf.Clamp(startingGrenades, 0, maxGrenades);
        throwForce = Mathf.Max(1f, throwForce);
        throwCooldown = Mathf.Max(0.1f, throwCooldown);
        fuseTime = Mathf.Max(0.2f, fuseTime);
        explosionRadius = Mathf.Max(0.5f, explosionRadius);
        explosionDamage = Mathf.Max(1, explosionDamage);
    }
}
