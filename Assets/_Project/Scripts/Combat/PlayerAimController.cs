using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Apuntado con el boton derecho: acerca un poco la camara, reduce el FOV y
/// avisa a PlayerMotor para que baje la velocidad y a WeaponManager para que
/// reduzca la dispersion.
/// </summary>
public class PlayerAimController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private ThirdPersonCameraController cameraController;

    [Header("Apuntado")]
    [SerializeField] private float aimFov = 45f;
    [SerializeField] private Vector3 aimOffset = new Vector3(0.55f, 1.45f, -1.8f);
    [SerializeField] private float crouchCameraDrop = 0.35f;
    [SerializeField, Min(1f)] private float smoothSpeed = 12f;

    private PlayerMotor _motor;
    private PlayerHealth _health;
    private float _baseFov = 60f;
    private Vector3 _baseOffset;
    private bool _hasBaseOffset;

    public bool IsAiming { get; private set; }

    /// <summary>
    /// -1 mirando abajo, 0 al frente, +1 mirando arriba. Lo usa el blend tree
    /// de apuntado para elegir entre Pistol_Aim_Down / Neutral / Up.
    /// </summary>
    public float AimPitch { get; private set; }

    private void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _health = GetComponent<PlayerHealth>();

        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera != null) _baseFov = playerCamera.fieldOfView;

        if (cameraController == null && playerCamera != null)
            cameraController = playerCamera.GetComponent<ThirdPersonCameraController>();

        if (cameraController != null)
        {
            _baseOffset = cameraController.offset;
            _hasBaseOffset = true;
        }
    }

    private void Update()
    {
        bool wantsAim = Mouse.current != null && Mouse.current.rightButton.isPressed;
        if (_health != null && _health.IsDead) wantsAim = false;

        IsAiming = wantsAim;
        if (_motor != null) _motor.IsAiming = wantsAim;

        AimPitch = wantsAim ? GetAimPitchNormalized() : 0f;

        float targetFov = wantsAim ? Mathf.Min(aimFov, _baseFov - 5f) : _baseFov;
        if (playerCamera != null)
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFov, smoothSpeed * Time.deltaTime);

        if (_hasBaseOffset && cameraController != null)
        {
            Vector3 targetOffset = wantsAim ? aimOffset : _baseOffset;
            if (_motor != null && _motor.IsCrouched)
                targetOffset.y -= crouchCameraDrop;

            cameraController.offset = Vector3.Lerp(cameraController.offset, targetOffset, smoothSpeed * Time.deltaTime);
        }
    }

    private float GetAimPitchNormalized()
    {
        if (playerCamera == null) return 0f;

        float pitch = playerCamera.transform.eulerAngles.x;
        if (pitch > 180f) pitch -= 360f;

        // En Unity, un X positivo mira hacia abajo. Lo invertimos para que
        // +1 sea mirar arriba y -1 mirar abajo, como espera el blend tree.
        return Mathf.Clamp(-pitch / 45f, -1f, 1f);
    }

    private void OnDisable()
    {
        IsAiming = false;
        AimPitch = 0f;
        if (_motor != null) _motor.IsAiming = false;
        if (playerCamera != null) playerCamera.fieldOfView = _baseFov;
        if (_hasBaseOffset && cameraController != null) cameraController.offset = _baseOffset;
    }

    private void OnValidate()
    {
        aimFov = Mathf.Clamp(aimFov, 20f, 80f);
        smoothSpeed = Mathf.Max(1f, smoothSpeed);
        crouchCameraDrop = Mathf.Max(0f, crouchCameraDrop);
    }
}
