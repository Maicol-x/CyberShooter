using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Standalone third-person camera controller (no Cinemachine required).
/// Handles ALL camera rotation (yaw + pitch) via mouse.
/// PlayerMotor handles body rotation toward movement direction only.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ThirdPersonCameraController : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public Vector3 offset = new Vector3(0.5f, 1.5f, -3f); // Over-the-shoulder

    [Header("Rotation")]
    [SerializeField, Min(0.1f)] private float yawSensitivity = 2.5f;    // Sensibilidad horizontal (mouse X)
    [SerializeField, Min(0.1f)] private float pitchSensitivity = 2.5f;  // Sensibilidad vertical (mouse Y)
    [SerializeField] private float minPitch = -40f;  // Límite mirar abajo
    [SerializeField] private float maxPitch = 70f;   // Límite mirar arriba
    [SerializeField] private bool invertY = false;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionLayers = -1;
    [SerializeField] private float cameraRadius = 0.3f;
    [SerializeField] private float minDistance = 0.5f;
    [SerializeField] private float collisionSmoothTime = 0.1f;

    [Header("Input")]
    public InputActionAsset inputActions;
    public string lookActionName = "Look";

    [Header("Debug")]
    public bool showDebugRays = false;

    [Header("Camera Shake")]
    [SerializeField] private Vector3 shakeOffset = Vector3.zero;
    [SerializeField] private bool speedShakeEnabled = true;
    [Tooltip("Velocidad a partir de la cual el shake de velocidad se hace mas notorio (al pasar de 5ta marcha)")]
    [SerializeField] private float speedShakeStartKmh = 160f;
    [Tooltip("Velocidad a la cual el shake alcanza su maxima intensidad")]
    [SerializeField] private float speedShakeFullKmh = 300f;
    [Tooltip("Amplitud maxima de vibracion de posicion (metros)")]
    [SerializeField] private float maxShakeAmount = 0.055f;
    [Tooltip("Amplitud maxima de vibracion angular/roll (grados)")]
    [SerializeField] private float maxShakeAngle = 0.75f;
    [Tooltip("Frecuencia del shake a alta velocidad")]
    [SerializeField] private float shakeFrequency = 35f;
    [Tooltip("Multiplicador extra de shake cuando el nitro esta activo")]
    [SerializeField] private float boostShakeMultiplier = 1.7f;

    [Header("FOV por velocidad")]
    [SerializeField] private bool speedFovEnabled = true;
    [Tooltip("0 = usa el FOV con el que arranca la camara")]
    [SerializeField] private float speedFovBase = 0f;
    [SerializeField] private float speedFovMax = 86f;
    [Tooltip("Velocidad (km/h) a la que se alcanza el FOV maximo")]
    [SerializeField] private float speedFovFullKmh = 300f;
    [SerializeField] private float speedFovSmooth = 4.5f;

    private InputAction _lookAction;
    private bool _ownsLookAction = false;
    private float _currentYaw = 0f;
    private float _currentPitch = 0f;
    private float _currentDistance;
    private float _targetDistance;
    private float _distanceVelocity;
    private Camera _camera;
    private float _baseFov;
    private MotorcycleVehicleController _speedSource;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        _baseFov = speedFovBase > 0f ? speedFovBase : (_camera != null ? _camera.fieldOfView : 60f);

        if (target == null)
        {
            var player = GameObject.FindWithTag("Player");
            if (player != null) target = player.transform;
        }

        _currentDistance = offset.magnitude;
        _targetDistance = _currentDistance;

        ResolveLookAction();
    }

    private void ResolveLookAction()
    {
        if (inputActions != null)
        {
            _lookAction = inputActions.FindAction(lookActionName, false)
                          ?? inputActions.FindAction($"Player/{lookActionName}", false);
        }

        if (_lookAction == null)
        {
            _lookAction = new InputAction("Look", InputActionType.Value, expectedControlType: "Vector2");
            _lookAction.AddBinding("<Mouse>/delta");
            _ownsLookAction = true;
        }
    }

    private void OnEnable()
    {
        _lookAction?.Enable();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Initialize yaw/pitch from current transform
        Vector3 angles = transform.eulerAngles;
        _currentYaw = angles.y;
        _currentPitch = angles.x > 180f ? angles.x - 360f : angles.x;
    }

    private void OnDisable()
    {
        _lookAction?.Disable();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnDestroy()
    {
        if (_ownsLookAction)
            _lookAction?.Dispose();
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        HandleRotation();
        HandlePosition();
        HandleCollision();

        // El shake se aplica SIEMPRE al final y en espacio local de la camara:
        // asi HandleCollision (que recalcula la posicion) no lo sobrescribe.
        HandleCameraShake();

        HandleSpeedFov();
    }

    private void HandleCameraShake()
    {
        Vector3 dynamicOffset = Vector3.zero;
        float rotRoll = 0f;
        float rotPitch = 0f;

        if (speedShakeEnabled && _speedSource != null)
        {
            float kmh = _speedSource.PlanarSpeedKilometersPerHour;
            bool isBoosting = _speedSource.IsBoostActive;

            // 1. Suave vibracion de carretera a partir de 50 km/h (sensacion tactil de asfalto)
            float roadFeel = Mathf.Clamp01((kmh - 50f) / 110f) * 0.10f;

            // 2. Shake agresivo a partir de 5ta marcha (160 km/h) hasta 300 km/h
            float highSpeedFactor = 0f;
            if (kmh > speedShakeStartKmh)
            {
                float t = Mathf.Clamp01((kmh - speedShakeStartKmh) / Mathf.Max(1f, speedShakeFullKmh - speedShakeStartKmh));
                highSpeedFactor = t * t; // Cuadratico: se intensifica contundentemente a 230-300 km/h
            }

            float totalIntensity = Mathf.Max(roadFeel, highSpeedFactor);
            if (isBoosting)
            {
                // Con nitro el shake es adrenalina pura
                totalIntensity = Mathf.Max(totalIntensity, 0.40f) * boostShakeMultiplier;
            }

            if (totalIntensity > 0.01f)
            {
                float time = Time.time * shakeFrequency;
                float noiseX = (Mathf.PerlinNoise(time, 0.17f) * 2f - 1f);
                float noiseY = (Mathf.PerlinNoise(0.83f, time) * 2f - 1f);
                float noiseZ = (Mathf.PerlinNoise(time * 0.65f, time * 0.65f) * 2f - 1f) * 0.4f;

                dynamicOffset = new Vector3(noiseX, noiseY, noiseZ) * (maxShakeAmount * totalIntensity);

                // Rotational jitter (sutil roll y pitch para vibracion realista sin mareos)
                rotRoll = (Mathf.PerlinNoise(time * 1.15f, 5.2f) * 2f - 1f) * (maxShakeAngle * totalIntensity);
                rotPitch = (Mathf.PerlinNoise(7.4f, time * 1.15f) * 2f - 1f) * (maxShakeAngle * 0.45f * totalIntensity);
            }
        }

        Vector3 totalShake = shakeOffset + dynamicOffset;
        if (totalShake != Vector3.zero)
        {
            transform.position += transform.rotation * totalShake;
        }

        if (Mathf.Abs(rotRoll) > 0.001f || Mathf.Abs(rotPitch) > 0.001f)
        {
            transform.rotation *= Quaternion.Euler(rotPitch, 0f, rotRoll);
        }
    }

    // Abre el campo de vision a medida que sube la velocidad.
    // Especialmente notorio al pasar de 5ta marcha (>160 km/h) y con nitro hasta 300 km/h.
    private void HandleSpeedFov()
    {
        if (!speedFovEnabled || _camera == null) return;

        float kmh = _speedSource != null ? _speedSource.PlanarSpeedKilometersPerHour : 0f;
        float wanted = _baseFov;

        if (kmh > 15f)
        {
            if (kmh <= 160f)
            {
                // Marchas 1 a 4 (0 - 160 km/h): ampliacion suave de vision periferica (+6 deg)
                float t = kmh / 160f;
                wanted = Mathf.Lerp(_baseFov, _baseFov + 6f, t);
            }
            else
            {
                // 5ta y 6ta marcha (160 km/h a 300 km/h): tunel de velocidad pronunciado
                float tHigh = Mathf.Clamp01((kmh - 160f) / Mathf.Max(1f, speedFovFullKmh - 160f));
                float curvedT = Mathf.Pow(tHigh, 1.25f);
                wanted = Mathf.Lerp(_baseFov + 6f, speedFovMax, curvedT);
            }
        }

        if (_speedSource != null && _speedSource.IsBoostActive)
        {
            // Patada visual de nitro (+4? extra)
            wanted += 4f;
        }

        float blend = 1f - Mathf.Exp(-speedFovSmooth * Time.deltaTime);
        _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, wanted, blend);
    }

    // El vehiculo avisa cuando el jugador conduce para que la camara sepa de
    // donde leer la velocidad (y lo limpia al bajar).
    public void SetSpeedSource(MotorcycleVehicleController source)
    {
        _speedSource = source;
    }

    private void HandleRotation()
    {
        Vector2 lookInput = _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;

        // Use raw mouse delta for more precise control
        if (Mouse.current != null)
        {
            lookInput = Mouse.current.delta.ReadValue();
        }

        // YAW (horizontal) - orbita alrededor del target
        _currentYaw += lookInput.x * yawSensitivity * 0.01f; // 0.01f para convertir delta a grados razonables

        // PITCH (vertical) - rota la cámara arriba/abajo
        float pitchDelta = lookInput.y * pitchSensitivity * 0.01f * (invertY ? 1f : -1f);
        _currentPitch = Mathf.Clamp(_currentPitch + pitchDelta, minPitch, maxPitch);

        // Apply rotation: orbit around target
        Quaternion targetRotation = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
        transform.rotation = targetRotation;
    }

    private void HandlePosition()
    {
        // Calculate desired position based on rotation and offset
        Vector3 rotatedOffset = transform.rotation * offset;
        Vector3 desiredPosition = target.position + rotatedOffset;

        transform.position = desiredPosition;
    }

    private void HandleCollision()
    {
        if (target == null) return;

        Vector3 direction = (transform.position - target.position).normalized;
        float currentDist = Vector3.Distance(target.position, transform.position);

        RaycastHit hit;
        bool hasHit = Physics.SphereCast(
            target.position,
            cameraRadius,
            direction,
            out hit,
            currentDist,
            collisionLayers,
            QueryTriggerInteraction.Ignore
        );

        if (showDebugRays)
        {
            Debug.DrawRay(target.position, direction * currentDist, hasHit ? Color.red : Color.green);
            if (hasHit)
                Debug.DrawLine(hit.point, hit.point + Vector3.up * cameraRadius, Color.red);
        }

        if (hasHit)
        {
            _targetDistance = Mathf.Max(hit.distance - cameraRadius * 0.5f, minDistance);
        }
        else
        {
            _targetDistance = offset.magnitude;
        }

        _currentDistance = Mathf.SmoothDamp(_currentDistance, _targetDistance, ref _distanceVelocity, collisionSmoothTime);
        transform.position = target.position + direction * _currentDistance;
    }

    private void OnDrawGizmosSelected()
    {
        if (!showDebugRays || target == null) return;

        Vector3 direction = (transform.position - target.position).normalized;
        float currentDist = Vector3.Distance(target.position, transform.position);

        RaycastHit hit;
        bool hasHit = Physics.SphereCast(
            target.position,
            cameraRadius,
            direction,
            out hit,
            currentDist,
            collisionLayers,
            QueryTriggerInteraction.Ignore
        );

        Gizmos.color = hasHit ? Color.red : Color.green;
        Gizmos.DrawRay(target.position, direction * currentDist);
        if (hasHit)
        {
            Gizmos.DrawWireSphere(hit.point, cameraRadius);
        }
    }

    public void SetShakeOffset(Vector3 offset)
    {
        shakeOffset = offset;
    }

    // Phase 7 update
    private void OnValidate()
    {
        minDistance = Mathf.Max(0.1f, minDistance);
        cameraRadius = Mathf.Max(0.05f, cameraRadius);
        
        // Clamp pitch limits
        minPitch = Mathf.Clamp(minPitch, -89f, 0f);
        maxPitch = Mathf.Clamp(maxPitch, 0f, 89f);
        if (minPitch >= maxPitch) maxPitch = minPitch + 1f;
    }
}