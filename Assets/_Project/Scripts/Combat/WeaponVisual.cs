using UnityEngine;

/// <summary>
/// Controla la posicion/rotacion de un modelo de arma anclado a la mano.
/// Guarda dos poses (cadera y apuntado), las interpola y aplica un pequeno
/// retroceso al disparar. No contiene logica de municion ni de dano.
/// </summary>
public class WeaponVisual : MonoBehaviour
{
    [Header("Punto de salida")]
    public Transform muzzle;

    [Header("Poses")]
    public Vector3 hipLocalPosition;
    public Vector3 hipLocalEuler;
    public Vector3 aimLocalPosition;
    public Vector3 aimLocalEuler;

    [Header("Modelo")]
    [Tooltip("Giro extra del modelo respecto a la pose de la mano. En el eje del canon (Z) no cambia hacia donde apunta.")]
    [SerializeField] private Vector3 modelRotationOffset = Vector3.zero;

    [Header("Suavizado")]
    [SerializeField, Min(0f)] private float aimBlendSpeed = 14f;
    [SerializeField, Min(0f)] private float kickRecoverySpeed = 18f;

    private bool _isAiming;
    private float _aimBlend;
    private float _kick;
    private bool _initialized;

    public bool IsAiming => _isAiming;

    /// <summary>Captura la pose actual como pose de cadera.</summary>
    public void CaptureCurrentPose()
    {
        hipLocalPosition = transform.localPosition;
        hipLocalEuler = transform.localEulerAngles;
        aimLocalPosition = hipLocalPosition + new Vector3(0f, 0.015f, -0.03f);
        aimLocalEuler = hipLocalEuler;
        _initialized = true;
    }

    public void Configure(Vector3 hipPosition, Vector3 hipEuler, Vector3 aimPosition, Vector3 aimEuler)
    {
        hipLocalPosition = hipPosition;
        hipLocalEuler = hipEuler;
        aimLocalPosition = aimPosition;
        aimLocalEuler = aimEuler;
        _initialized = true;
        ApplyPose(0f);
    }

    public void SetAiming(bool aiming)
    {
        _isAiming = aiming;
    }

    public void SetRotationOffset(Vector3 offset)
    {
        modelRotationOffset = offset;
        if (_initialized) ApplyPose(0f);
    }

    public void Kick(float amount)
    {
        _kick = Mathf.Max(_kick, Mathf.Max(0f, amount));
    }

    private void OnEnable()
    {
        if (!_initialized)
        {
            CaptureCurrentPose();
            ApplyPose(0f);
        }
    }

    private void LateUpdate()
    {
        float target = _isAiming ? 1f : 0f;
        _aimBlend = Mathf.MoveTowards(_aimBlend, target, aimBlendSpeed * Time.deltaTime);

        _kick = Mathf.MoveTowards(_kick, 0f, kickRecoverySpeed * Time.deltaTime);
        ApplyPose(_aimBlend);
    }

    private void ApplyPose(float blend)
    {
        Vector3 position = Vector3.Lerp(hipLocalPosition, aimLocalPosition, blend);
        Vector3 euler = Vector3.Lerp(hipLocalEuler, aimLocalEuler, blend) + modelRotationOffset;

        // El modelo mira a +Z: el retroceso lo empuja hacia -Z (hacia la mano).
        position += Vector3.back * _kick;

        transform.localPosition = position;
        transform.localRotation = Quaternion.Euler(euler);
    }
}

