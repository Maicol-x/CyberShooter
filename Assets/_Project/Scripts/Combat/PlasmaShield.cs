using UnityEngine;

/// <summary>
/// Escudo pasivo integrado en la armadura. No se activa con ninguna tecla ni
/// muestra una burbuja: absorbe dano automaticamente mientras tenga energia.
/// La energia se regenera solo tras un tiempo sin recibir ataques. Cuanta menos
/// carga tenga, menos eficiente es: cada golpe consume mas energia y el escudo
/// se agota antes. Aun con carga parcial sigue protegiendo hasta llegar a 0.
/// </summary>
public class PlasmaShield : MonoBehaviour
{
    [Header("Energia")]
    [SerializeField, Min(1f)] private float maxEnergy = 100f;
    [SerializeField, Min(0f)] private float regenPerSecond = 8f;
    [SerializeField, Min(0f)] private float regenDelay = 4f;

    [Header("Eficiencia")]
    [Tooltip("Multiplicador de gasto de energia cuando el escudo esta al 0%. A 100% el gasto es normal; a menos carga, cada golpe consume mas.")]
    [SerializeField, Range(1f, 4f)] private float depletedDamageMultiplier = 2f;

    private float _energy;
    private float _lastDamageTime = -1000f;
    private PlayerHealth _health;

    public bool IsActive => _energy > 0.01f;
    public bool IsDepleted => _energy <= 0.01f;
    public float Energy => _energy;
    public float MaxEnergy => maxEnergy;
    public float EnergyPercent => maxEnergy <= 0f ? 0f : Mathf.Clamp01(_energy / maxEnergy);

    private void Awake()
    {
        _health = GetComponent<PlayerHealth>();
        _energy = maxEnergy;
    }

    private void Update()
    {
        if (_energy >= maxEnergy) return;
        if (Time.time - _lastDamageTime < regenDelay) return;

        _energy = Mathf.Min(maxEnergy, _energy + regenPerSecond * Time.deltaTime);
    }

    /// <summary>
    /// Intenta absorber un golpe. Devuelve true si el escudo lo cubrio y la vida
    /// no debe recibir dano. Con carga parcial el gasto de energia es mayor.
    /// </summary>
    public bool TryAbsorb(int amount)
    {
        if (_energy <= 0f) return false;
        if (_health != null && _health.IsDead) return false;

        _lastDamageTime = Time.time;

        // A 100% de carga el escudo gasta 1 punto por punto de dano. A medida
        // que baja, el mismo ataque consume mas energia (hasta el multiplicador
        // configurado), por lo que se agota antes.
        float efficiency = Mathf.Lerp(depletedDamageMultiplier, 1f, EnergyPercent);
        float cost = Mathf.Max(1f, amount * efficiency);
        _energy = Mathf.Max(0f, _energy - cost);

        return true;
    }

    /// <summary>
    /// Lo llama PlayerHealth tambien cuando el escudo ya esta a 0 y el golpe
    /// entra a la vida. Sirve para que el escudo no empiece a regenerar mientras
    /// el jugador siga bajo ataques.
    /// </summary>
    public void NotifyDamageReceived()
    {
        _lastDamageTime = Time.time;
    }

    private void OnValidate()
    {
        maxEnergy = Mathf.Max(1f, maxEnergy);
        regenPerSecond = Mathf.Max(0f, regenPerSecond);
        regenDelay = Mathf.Max(0f, regenDelay);
        depletedDamageMultiplier = Mathf.Clamp(depletedDamageMultiplier, 1f, 4f);
    }
}
