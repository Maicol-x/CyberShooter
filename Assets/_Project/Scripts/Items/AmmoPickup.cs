using UnityEngine;

/// <summary>
/// Municion recogible. Se coloca en el mapa con el simbolo 'A'.
///
/// Reglas:
///   - Solo la recoge el JUGADOR (por tag).
///   - Suma balas a la reserva del AmmoManager (no al cargador).
///   - Si la reserva ya esta al maximo, el objeto NO se gasta.
///   - Se destruye al recogerse.
/// </summary>
[RequireComponent(typeof(Collider))]
public class AmmoPickup : MonoBehaviour
{
    [Header("Municion")]
    [SerializeField, Min(1)] private int amount = 30;
    [SerializeField] private AmmoType ammoType = AmmoType.Rifle;

    [Header("Solo el jugador")]
    [SerializeField] private string playerTag = "Player";

    [Header("Animacion (opcional)")]
    [SerializeField] private float spinSpeed = 90f;
    [SerializeField] private float bobAmplitude = 0.12f;
    [SerializeField] private float bobSpeed = 2f;

    private Vector3 _startPosition;
    private bool _used = false;

    private void Awake()
    {
        _startPosition = transform.position;

        Collider col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    private void Update()
    {
        if (_used) return;

        if (spinSpeed != 0f)
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        if (bobAmplitude != 0f)
        {
            float y = _startPosition.y + Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
            transform.position = new Vector3(_startPosition.x, y, _startPosition.z);
        }
    }

    private void OnTriggerEnter(Collider other) => HandleTrigger(other);

    // Stay cubre el caso "reserva llena al tocarlo y se gasta despues sin salir".
    private void OnTriggerStay(Collider other) => HandleTrigger(other);

    private void HandleTrigger(Collider other)
    {
        if (_used || other == null) return;

        if (!other.CompareTag(playerTag)) return;

        // Sistema nuevo: la municion tiene tipo y cada arma tiene su reserva.
        WeaponManager weapons = other.GetComponentInParent<WeaponManager>();
        if (weapons != null)
        {
            if (ammoType == AmmoType.Grenade)
            {
                GrenadeSystem grenades = other.GetComponentInParent<GrenadeSystem>();
                if (grenades == null || !grenades.CanAddGrenades) return;

                int added = grenades.AddGrenades(amount);
                if (added <= 0) return;

                _used = true;
                Debug.Log("[AmmoPickup] Recogidas +" + added + " granadas.");
            }
            else
            {
                if (!weapons.CanAddAmmo(ammoType)) return;
                if (!weapons.AddAmmo(ammoType, amount)) return;

                _used = true;
                Debug.Log("[AmmoPickup] Recogida municion de tipo " + ammoType + " (+" + amount + ").");
            }

            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            return;
        }

        // Compatibilidad con el sistema antiguo (AmmoManager) si no hay
        // WeaponManager en el jugador.
        AmmoManager ammo = other.GetComponentInParent<AmmoManager>();
        if (ammo == null) return;

        // Sin hueco en la reserva: el objeto se queda disponible.
        if (ammo.Reserve >= ammo.MaxReserve) return;

        ammo.AddReserve(amount);
        _used = true;

        Debug.Log("[AmmoPickup] Recogido: +" + amount + " de reserva.");

        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }
}
