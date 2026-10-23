using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class MotorcycleVehicleController : MonoBehaviour, IControllableVehicle
{
    public enum VehicleState
    {
        Available,
        Driven
    }

    [Header("Physics")]
    [SerializeField] private Rigidbody body;
    [SerializeField] private LayerMask groundLayers = -1;
    [SerializeField, Min(0.05f)] private float wheelRadius = 0.35f;
    [SerializeField, Min(0.05f)] private float suspensionRestLength = 0.18f;
    [SerializeField, Min(0f)] private float suspensionDroop = 0.16f;
    [SerializeField, Min(0f)] private float suspensionSpring = 32000f;
    [SerializeField, Min(0f)] private float suspensionDamper = 3600f;
    [SerializeField, Min(1f)] private float suspensionForceLimit = 1.8f;
    // Control de balanceo en cascada (estilo GTA): el error de angulo pide una
    // velocidad de giro y el error de velocidad pide par. A diferencia del PD
    // anterior, en steer=0 el equilibrio es exactamente vertical y es simetrico
    // hacia ambos lados, sin pelear contra el par de gravedad.
    [SerializeField, Min(0f)] private float rollStiffness = 8f;
    [SerializeField, Min(0f)] private float rollResponse = 16f;
    [SerializeField, Min(0f)] private float rollIntegralGain = 1.5f;
    [SerializeField, Min(0f)] private float maximumRollRate = 2.6f;
    [SerializeField, Min(0f)] private float maximumRollAcceleration = 42f;
    [SerializeField, Min(1f)] private float fallenRollAngle = 55f;
    [SerializeField, Min(1f)] private float fallenAuthorityMultiplier = 2.2f;
    [SerializeField, Min(0f)] private float lateralGrip = 6f;

    [Header("Wheelie / derrape")]
    [SerializeField, Min(0f)] private float autoWheelieThrottle = 0.55f;
    [SerializeField, Min(0f)] private float autoWheelieAngle = 10f;
    [SerializeField, Min(0f)] private float autoWheelieEndSpeed = 10f;
    [SerializeField, Min(0f)] private float maximumWheelieAngle = 34f;
    // el caballito manual no es infinito: pasado el tiempo seguro la moto se
    // sigue yendo para atras y si el piloto no suelta, sale despedido.
    [SerializeField, Min(0f)] private float wheelieSafeTime = 0.9f;
    [SerializeField, Min(0f)] private float wheelieOverRotateRate = 26f;
    [SerializeField, Min(1f)] private float wheelieFallAngle = 62f;
    // tras salir despedido la moto no puede seguir sola como un misil: se
    // clava unos instantes para que quede cerca y se pueda recuperar
    [SerializeField, Min(0f)] private float crashBrakeDuration = 2.5f;
    [SerializeField, Min(0f)] private float crashBrakeDeceleration = 14f;
    [SerializeField, Min(0f)] private float wheelieStiffness = 18f;
    [SerializeField, Min(0f)] private float wheelieResponse = 20f;
    [SerializeField, Min(0f)] private float wheelieIntegralGain = 1.5f;
    [SerializeField, Min(0f)] private float maximumWheelieRate = 3.2f;
    [SerializeField, Min(0f)] private float maximumWheelieAcceleration = 65f;
    [SerializeField, Min(0f)] private float handbrakeDeceleration = 1f;
    [SerializeField, Min(0f)] private float driftYawBoost = 3f;
    // derrape: la velocidad gira con el rumbo (conserva velocidad) a esta
    // cadencia; mas baja = derrape mas abierto. A mas velocidad se abre un
    // poco mas, para que la moto se tumbe mas cuanto mas rapido entra.
    [SerializeField, Min(0.1f)] private float driftAlignRate = 1.6f;
    [SerializeField, Min(0.1f)] private float driftAlignRateHighSpeed = 1.4f;
    // con el freno trasero apretado el motor no empuja igual (si no, el
    // derrape aceleraria en vez de mantener la velocidad)
    [SerializeField, Range(0f, 1f)] private float driftThrottleShare = 0.45f;
    // a alta velocidad el derrape consume mas energia; el motor empuja un poco
    // mas para que la moto mantenga la velocidad en vez de ir frenandose
    [SerializeField, Range(0f, 0.5f)] private float driftHighSpeedDriveBonus = 0.35f;
    [SerializeField, Min(1f)] private float driftMaxSlip = 52f;
    // el freno trasero entra progresivamente (no es un interruptor): asi el
    // derrape se siente suelto y no rigido como un cambio de carril
    [SerializeField, Min(0.1f)] private float handbrakeAttack = 12f;
    // en derrape la moto se tumba MAS que en una curva normal; cuanto mas
    // rapido y fuerte es el derrape mas se inclina (se calcula con v * yaw)
    [SerializeField, Min(0f)] private float driftMaximumLean = 42f;
    [SerializeField, Min(0f)] private float driftYawRate = 1.45f;

    [Header("Humo de derrape")]
    [SerializeField] private bool smokeEnabled = true;
    [SerializeField] private ParticleSystem driftSmoke;
    [SerializeField, Min(0f)] private float smokeRate = 45f;
    [SerializeField, Min(0.1f)] private float smokeLifetime = 0.9f;
    [SerializeField, Min(0.01f)] private float smokeSize = 0.5f;
    [SerializeField] private Color smokeColor = new Color(0.78f, 0.78f, 0.78f, 0.35f);

    [Header("Driving")]
    [SerializeField, Min(1f)] private float maximumSpeed = 40f;
    [SerializeField, Min(0f)] private float reverseSpeed = 3f;
    [SerializeField, Min(0f)] private float acceleration = 9.5f;
    [SerializeField, Min(0f)] private float brakeDeceleration = 9f;
    [SerializeField, Min(0f)] private float hardBrakeDeceleration = 15f;
    [SerializeField, Min(0f)] private float rollingResistance = 0.35f;
    [SerializeField, Min(0f)] private float aerodynamicDrag = 0.0015f;
    [SerializeField, Min(0f)] private float steeringResponse = 7f;
    [SerializeField, Min(0f)] private float lowSpeedYawRate = 1.45f;
    [SerializeField, Min(0f)] private float highSpeedYawRate = 0.48f;
    [SerializeField, Range(0f, 45f)] private float maximumVisualSteerAngle = 24f;
    [SerializeField, Range(0f, 45f)] private float maximumLeanAngle = 26f;
    // inclinacion maxima en una curva normal. El derrape conserva la suya
    // (maximumLeanAngle/driftMaximumLean): mas tumba normal = la moto dobla
    // de verdad en vez de sentirse como un camion de una tonelada.
    [SerializeField, Range(0f, 45f)] private float normalLeanAngle = 40f;
    [SerializeField, Min(0f)] private float leanStartSpeed = 3f;
    [SerializeField, Min(0.1f)] private float leanFullSpeed = 14f;
    [SerializeField, Min(0.1f)] private float leanResponse = 9f;
    // fraccion del angulo de inclinacion que se suma solo en la malla visual
    // (la fisica ya inclina el cuerpo entero; un extra grande se ve doblado)
    [SerializeField, Range(0f, 1f)] private float visualLeanShare = 0.2f;

    [Header("References")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Transform frontSuspensionPoint;
    [SerializeField] private Transform rearSuspensionPoint;
    [SerializeField] private Transform frontWheelPivot;
    [SerializeField] private Transform rearWheelPivot;
    [SerializeField] private Transform frontWheelVisual;
    [SerializeField] private Transform rearWheelVisual;
    [SerializeField] private Transform seatAnchor;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private Transform cameraAnchor;

    [Header("Interaction")]
    [SerializeField, Min(0.5f)] private float interactionRange = 3f;
    [SerializeField, Min(0f)] private float maximumExitSpeed = 0.8f;
    [SerializeField, Min(0.1f)] private float riderCapsuleHeight = 1.8f;
    [SerializeField, Min(0.05f)] private float riderCapsuleRadius = 0.3f;
    [SerializeField] private bool showInteractionPrompt = true;
    [SerializeField] private string playerActionMapName = "Player";
    [SerializeField] private string moveActionName = "Move";
    [SerializeField] private string interactActionName = "Interact";

    [Header("Diagnostics")]
    [SerializeField] private bool drawSuspensionGizmos = true;

    private readonly RaycastHit[] _groundHits = new RaycastHit[12];
    private readonly Collider[] _exitOverlaps = new Collider[32];
    private readonly Collider[] _nearbyColliders = new Collider[32];
    private Transform _candidate;
    private GameObject _driver;
    private CharacterController _driverController;
    private PlayerMotor _driverMotor;
    private PlayerShooting _driverShooting;
    private PlayerCombatController _driverCombat;
    private PlayerAimController _driverAim;
    private WeaponManager _driverWeapons;
    private GrenadeSystem _driverGrenades;
    private PlayerAnimationController _driverAnimationController;
    private ThirdPersonCameraController _cameraController;
    private InputAction _moveAction;
    private InputAction _interactAction;
    private Transform _previousCameraTarget;
    private Vector3 _previousCameraOffset;
    private Transform _previousParent;
    private bool _controllerWasEnabled;
    private bool _motorWasEnabled;
    private bool _shootingWasEnabled;
    private bool _combatWasEnabled;
    private bool _aimWasEnabled;
    private bool _weaponsWereEnabled;
    private bool _grenadesWereEnabled;
    private bool _animationWasRiding;
    private bool _moveActionWasEnabled;
    private bool _interactActionWasEnabled;
    private bool _frontGrounded;
    private bool _rearGrounded;
    private float _wheelRotation;
    private float _steerInput;
    private float _throttleInput;
    private float _brakeInput;
    private float _handbrakeInput;
    private float _handbrakeTarget;
    private float _wheelieInput;
    private float _wheelieTarget;
    private float _smokeAccumulator;
    private float _leanAngle;
    private float _rollIntegral;
    private float _pitchIntegral;
    private float _wheelieHoldTime;
    private bool _wheelieCrashed;
    private float _crashBrakeTime;
    private float _baseLinearDamping;
    private GUIStyle _speedNumberStyle;
    private GUIStyle _speedUnitStyle;
    private float _nextNearbySearch;
    private float _messageUntil;
    private string _statusMessage;
    private Quaternion _visualBaseRotation;
    private bool _initialized;
    private bool _hasExternalControlOverride;
    private Vector3 _previousLocalScale;

    public VehicleState State { get { return _driver == null ? VehicleState.Available : VehicleState.Driven; } }
    public bool IsOccupied { get { return _driver != null; } }
    public GameObject Driver { get { return _driver; } }
    public float SpeedMetersPerSecond { get { return body != null ? body.linearVelocity.magnitude : 0f; } }
    public float SpeedKilometersPerHour { get { return SpeedMetersPerSecond * 3.6f; } }
    // velocidad horizontal: es la que marca un velocimetro y la que importa
    // para la sensacion de velocidad (no cuenta la caida vertical)
    public float PlanarSpeedMetersPerSecond { get { return body != null ? Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude : 0f; } }
    public float PlanarSpeedKilometersPerHour { get { return PlanarSpeedMetersPerSecond * 3.6f; } }
    public bool IsGrounded { get { return _frontGrounded || _rearGrounded; } }
    public bool IsDrifting { get; private set; }
    public float InteractionRange { get { return interactionRange; } }

    // distancia del origen del conductor bajo el ancla del asiento, en metros reales
    [SerializeField] private float seatDropWorld = 0.9f;
    public event Action<MotorcycleVehicleController, GameObject> DriverEntered;
    public event Action<MotorcycleVehicleController, GameObject> DriverExited;

    public bool SetControlInput(float throttle, float brake, float steer)
    {
        return SetControlInput(throttle, brake, steer, 0f, 0f);
    }

    public bool SetControlInput(float throttle, float brake, float steer, float handbrake, float wheelie)
    {
        if (_driver == null) return false;

        // fuerzas tipo Acceleration no despiertan cuerpos dormidos: con la moto
        // aparcada el input se ignoraria hasta que algo la empujara.
        if (body != null && body.IsSleeping())
            body.WakeUp();

        _hasExternalControlOverride = true;
        _throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        _brakeInput = Mathf.Clamp01(brake);
        _steerInput = Mathf.Clamp(steer, -1f, 1f);
        _handbrakeTarget = Mathf.Clamp01(handbrake);
        _wheelieTarget = Mathf.Clamp01(wheelie);
        return true;
    }

    public void ClearControlInputOverride()
    {
        _hasExternalControlOverride = false;
        _throttleInput = 0f;
        _brakeInput = 0f;
        _steerInput = 0f;
        _handbrakeTarget = 0f;
        _wheelieTarget = 0f;
    }

    private void Reset()
    {
        body = GetComponent<Rigidbody>();
    }

    private void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody>();
        if (body == null)
        {
            Debug.LogError("[Motorcycle] Requires a Rigidbody.", this);
            enabled = false;
            return;
        }

        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxAngularVelocity = 7f;
        // se guarda para quitarlo en el aire: si no, un salto pierde impulso
        // como si la moto arrastrara un paracaidas.
        _baseLinearDamping = body.linearDamping;
        // centro de masa a media altura (la moto con piloto lo tiene alto): da
        // transferencia de peso creible en frenadas y caballitos. El valor
        // anterior (0.08) dejaba la moto pegada al suelo como un juguete.
        body.centerOfMass = new Vector3(0f, 0.32f, -0.05f);
        if (visualRoot != null) _visualBaseRotation = visualRoot.localRotation;
        EnsureDriftSmoke();
        _initialized = true;
        body.WakeUp(); // garantizar arranque de fisica al montar por primera vez
    }

    private void Update()
    {
        bool interactPressed;
        if (_driver == null)
        {
            if (_cameraController != null || _driverMotor != null)
                ClearDriverIfDestroyed();
            UpdateNearbyPlayer();
            ReadInteractionInput(out interactPressed);
            if (interactPressed && _candidate != null &&
                (transform.position - _candidate.position).sqrMagnitude <= interactionRange * interactionRange)
            {
                TryEnter(_candidate.gameObject);
            }
            _throttleInput = 0f;
            _brakeInput = 0f;
            _steerInput = 0f;
            _handbrakeInput = 0f;
            _handbrakeTarget = 0f;
            _wheelieInput = 0f;
            _wheelieTarget = 0f;
            _hasExternalControlOverride = false;
            return;
        }

        if (_driverHealthIsDead())
        {
            ForceReleaseDriver("El piloto quedó incapacitado; se restauraron sus controles.");
            return;
        }

        if (_hasExternalControlOverride)
            ReadInteractionInput(out interactPressed);
        else
            ReadDrivingInput(out interactPressed);
        if (interactPressed) TryExit(_driver);
    }

    private void UpdateNearbyPlayer()
    {
        if (_candidate != null && (transform.position - _candidate.position).sqrMagnitude >
            interactionRange * interactionRange)
        {
            _candidate = null;
        }

        if (Time.time < _nextNearbySearch) return;
        _nextNearbySearch = Time.time + 0.2f;

        int count = Physics.OverlapSphereNonAlloc(transform.position, interactionRange, _nearbyColliders, ~0,
            QueryTriggerInteraction.Ignore);
        Transform nearest = null;
        float nearestDistance = interactionRange * interactionRange;
        for (int i = 0; i < count; i++)
        {
            Collider nearbyCollider = _nearbyColliders[i];
            if (nearbyCollider == null) continue;

            PlayerMotor motor = nearbyCollider.GetComponentInParent<PlayerMotor>();
            Transform candidate = motor != null ? motor.transform : nearbyCollider.transform;
            if (candidate == null || !candidate.CompareTag("Player")) continue;

            float distance = (candidate.position - transform.position).sqrMagnitude;
            if (distance > nearestDistance) continue;

            nearestDistance = distance;
            nearest = candidate;
        }

        _candidate = nearest;
        PlayerMotor candidateMotor = nearest != null ? nearest.GetComponent<PlayerMotor>() : null;
        InputActionAsset inputActions = candidateMotor != null ? candidateMotor.InputActions : null;
        _interactAction = FindPlayerAction(inputActions, interactActionName);
    }

    private void FixedUpdate()
    {
        if (!_initialized || body == null) return;

        // el freno trasero y el caballito entran/salen progresivamente
        float inputStep = handbrakeAttack * Time.fixedDeltaTime;
        _handbrakeInput = Mathf.MoveTowards(_handbrakeInput, _handbrakeTarget, inputStep);
        _wheelieInput = Mathf.MoveTowards(_wheelieInput, _wheelieTarget, inputStep);

        Vector3 averageGroundNormal = Vector3.zero;
        _frontGrounded = ApplySuspension(frontSuspensionPoint, frontWheelPivot, out Vector3 frontNormal);
        _rearGrounded = ApplySuspension(rearSuspensionPoint, rearWheelPivot, out Vector3 rearNormal);
        int groundedWheels = (_frontGrounded ? 1 : 0) + (_rearGrounded ? 1 : 0);
        // en el aire se quita el damping lineal: conserva el impulso del salto
        body.linearDamping = groundedWheels > 0 ? _baseLinearDamping : 0f;
        if (_frontGrounded) averageGroundNormal += frontNormal;
        if (_rearGrounded) averageGroundNormal += rearNormal;
        if (averageGroundNormal.sqrMagnitude < 0.001f) averageGroundNormal = Vector3.up;
        else averageGroundNormal.Normalize();

        // ejes de trabajo sobre el plano del suelo
        Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, averageGroundNormal);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
        forward.Normalize();
        Vector3 right = Vector3.Cross(averageGroundNormal, forward);
        if (right.sqrMagnitude < 0.0001f)
            right = Vector3.ProjectOnPlane(body.rotation * Vector3.right, averageGroundNormal).normalized;

        // sin apoyo no hay control posible: se limpian los integradores
        if (groundedWheels == 0)
        {
            _rollIntegral = 0f;
            _pitchIntegral = 0f;
        }

        ApplyRollControl(forward, averageGroundNormal, groundedWheels);
        ApplyPitchControl(forward, right, averageGroundNormal, groundedWheels);
        ApplySteering(averageGroundNormal, groundedWheels);
        ApplyDriveForce(forward, right, averageGroundNormal, groundedWheels);
        UpdateDriftSmoke(forward, right, averageGroundNormal);
        UpdateWheelVisuals();
        UpdateVisualLean();
    }

    private bool ApplySuspension(Transform mount, Transform wheelPivot, out Vector3 groundNormal)
    {
        float compression = -suspensionDroop;
        groundNormal = Vector3.up;
        if (mount == null || wheelPivot == null) return false;

        // El apoyo se mide en vertical de mundo, NO a lo largo del eje de la moto:
        // con la moto tumbada 45 grados un rayo inclinado deja de tocar el suelo,
        // el control de balanceo se apagaba y la moto quedaba tirada de costado.
        Vector3 up = Vector3.up;
        Vector3 origin = mount.position + up * 0.3f;
        float castDistance = 0.3f + suspensionRestLength + suspensionDroop + wheelRadius;
        int hitCount = Physics.RaycastNonAlloc(origin, -up, _groundHits, castDistance, groundLayers, QueryTriggerInteraction.Ignore);
        int bestIndex = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = _groundHits[i].collider;
            if (hitCollider == null || hitCollider.attachedRigidbody == body || hitCollider.transform.IsChildOf(transform)) continue;
            if (_groundHits[i].distance < bestDistance)
            {
                bestDistance = _groundHits[i].distance;
                bestIndex = i;
            }
        }

        if (bestIndex >= 0)
        {
            RaycastHit hit = _groundHits[bestIndex];
            float wheelCenterDistance = hit.distance - 0.3f - wheelRadius;
            compression = suspensionRestLength - wheelCenterDistance;
            if (compression >= -suspensionDroop)
            {
                groundNormal = hit.normal;
                float normalSpeed = Vector3.Dot(body.GetPointVelocity(hit.point), hit.normal);
                float springForce = Mathf.Max(0f, compression * suspensionSpring - normalSpeed * suspensionDamper);
                springForce = Mathf.Min(springForce, body.mass * Physics.gravity.magnitude * suspensionForceLimit);
                if (springForce > 0f)
                    body.AddForceAtPosition(hit.normal * springForce, hit.point, ForceMode.Force);
                compression = Mathf.Clamp(compression, -suspensionDroop, suspensionRestLength);
                wheelPivot.localPosition = mount.localPosition - Vector3.up * (suspensionRestLength - compression);
                return true;
            }
        }

        wheelPivot.localPosition = mount.localPosition - Vector3.up * (suspensionRestLength + suspensionDroop);
        return false;
    }

    private void ApplyRollControl(Vector3 forward, Vector3 groundNormal, int groundedWheels)
    {
        if (groundedWheels == 0) return;

        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float speed = Mathf.Abs(Vector3.Dot(planarVelocity, forward));

        // inclinacion pedida: el piloto tumba la moto hacia la curva. Al
        // derrapar la moto se tumba MAS, y cuanto mayor es la velocidad y la
        // fuerza del derrape mas se inclina (no basta con apretar espacio).
        // En curva normal la tumba sale del giro que se esta pidiendo
        // (tan(lean) = v * omega / g): asi a baja velocidad la moto tambien se
        // tumba y dobla, en vez de girar vertical como un camion. Parada no se
        // tumba, para que no se caiga al girar el manillar quieta.
        float requestedYaw = NominalYawRate(speed) * Mathf.Abs(_steerInput);
        float cornerLean = Mathf.Atan2(speed * requestedYaw, 9.81f) * Mathf.Rad2Deg;
        float normalLean = Mathf.Sign(_steerInput) *
            Mathf.Min(normalLeanAngle, cornerLean) *
            Mathf.InverseLerp(0.4f, 1.6f, speed);
        float targetRoll = -normalLean;
        if (_handbrakeInput > 0.01f && speed > 3f)
        {
            // inclinacion que pide el giro real: tan(lean) = v * omega / g
            float yaw = Vector3.Dot(body.angularVelocity, groundNormal);
            float physicalLean = Mathf.Atan2(speed * Mathf.Abs(yaw), 9.81f) * Mathf.Rad2Deg;
            // y la fuerza del derrape: mas velocidad + mas freno trasero = mas tumbada
            float intensity = Mathf.Clamp01(speed / 26f) * Mathf.Clamp01(_handbrakeInput);
            float driftLean = Mathf.Min(
                Mathf.Lerp(maximumLeanAngle * 0.85f, driftMaximumLean, intensity),
                physicalLean);
            // la direccion la manda el giro real (asi el contravolante no
            // endereza la moto de golpe); si aun no gira, el volante
            float leanDirection = Mathf.Abs(yaw) > 0.12f ? -Mathf.Sign(yaw) : -Mathf.Sign(_steerInput);
            float driftBlend = Mathf.Clamp01(_handbrakeInput * Mathf.InverseLerp(3f, 7f, speed));
            targetRoll = leanDirection * Mathf.Lerp(Mathf.Abs(normalLean), driftLean, driftBlend);
        }

        // angulo de balanceo medido con el eje derecho del cuerpo: es inmune al
        // cabeceo (caballito), a diferencia de SignedAngle sobre "up", que
        // confundia levantar el morro con inclinarse de costado.
        Vector3 bodyRight = body.rotation * Vector3.right;
        float roll = Mathf.Asin(Mathf.Clamp(Vector3.Dot(bodyRight, groundNormal), -1f, 1f)) * Mathf.Rad2Deg;
        float rollRate = Vector3.Dot(body.angularVelocity, forward);

        bool fallen = Mathf.Abs(roll) > fallenRollAngle;
        float stiffness = rollStiffness * (fallen ? fallenAuthorityMultiplier : 1f);
        float response = rollResponse * (fallen ? fallenAuthorityMultiplier : 1f);
        float authority = maximumRollAcceleration * (fallen ? fallenAuthorityMultiplier : 1f);

        // integral con anti-windup: solo corrige con error pequeño y sin
        // velocidad de giro (regimen), para no "cargarse" en las transiciones
        float errorRad = (targetRoll - roll) * Mathf.Deg2Rad;
        if (Mathf.Abs(errorRad) < 0.22f && Mathf.Abs(rollRate) < 0.4f)
        {
            _rollIntegral = Mathf.Clamp(
                _rollIntegral + errorRad * rollIntegralGain * Time.fixedDeltaTime,
                -0.45f, 0.45f);
        }
        else if (Mathf.Abs(errorRad) > 0.3f)
        {
            _rollIntegral = Mathf.MoveTowards(_rollIntegral, 0f, 2f * Time.fixedDeltaTime);
        }

        // cascada: error de angulo -> velocidad de giro objetivo -> par
        float targetRate = Mathf.Clamp(errorRad * stiffness + _rollIntegral,
            -maximumRollRate, maximumRollRate);
        float torque = Mathf.Clamp((targetRate - rollRate) * response, -authority, authority);
        body.AddTorque(forward * torque, ForceMode.Acceleration);
    }

    private void ApplyPitchControl(Vector3 forward, Vector3 right, Vector3 groundNormal, int groundedWheels)
    {
        if (groundedWheels == 0) return;

        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float speed = Mathf.Abs(Vector3.Dot(planarVelocity, forward));

        // angulo del morro respecto del suelo (+ = levantado)
        float pitch = Mathf.Asin(Mathf.Clamp(
            Vector3.Dot(body.rotation * Vector3.forward, groundNormal), -1f, 1f)) * Mathf.Rad2Deg;

        // si el piloto sostiene el caballito manual mas alla de la ventana
        // segura, el morro sigue subiendo hasta pasarse de largo.
        // El contador solo corre mientras la moto esta realmente arriba.
        if (_wheelieInput > 0.5f && speed > 5f && pitch > maximumWheelieAngle - 8f)
            _wheelieHoldTime += Time.fixedDeltaTime;
        else
            _wheelieHoldTime = Mathf.MoveTowards(_wheelieHoldTime, 0f, 3f * Time.fixedDeltaTime);

        float manualWheelie = Mathf.Abs(_wheelieInput) * maximumWheelieAngle;
        if (Mathf.Abs(_wheelieInput) > 0.5f)
        {
            float over = Mathf.Max(0f, _wheelieHoldTime - wheelieSafeTime);
            manualWheelie = Mathf.Min(
                maximumWheelieAngle + over * wheelieOverRotateRate,
                wheelieFallAngle + 15f);
        }

        // caballito automatico al acelerar fuerte desde baja velocidad (GTA)
        float auto = Mathf.InverseLerp(autoWheelieThrottle, 1f, Mathf.Max(0f, _throttleInput));
        auto *= 1f - Mathf.InverseLerp(autoWheelieEndSpeed * 0.4f, autoWheelieEndSpeed, speed);
        float target = Mathf.Max(auto * autoWheelieAngle, manualWheelie);

        // pasado el punto de equilibrio el piloto sale despedido. Solo cuenta
        // como caballito (rueda trasera apoyada, delantera en el aire): un
        // salto normal no expulsa a nadie.
        if (!_wheelieCrashed && _wheelieInput > 0.5f && pitch > wheelieFallAngle &&
            _rearGrounded && !_frontGrounded)
        {
            _wheelieCrashed = true;
            _wheelieHoldTime = 0f;
            _crashBrakeTime = crashBrakeDuration;
            if (_driver != null)
            {
                ForceReleaseDriver("Caballito pasado del punto de equilibrio");
                ShowMessage("Te pasaste de caballito: saliste despedido.");
            }
        }
        else if (_wheelieCrashed && pitch < 20f)
        {
            _wheelieCrashed = false;
        }

        float pitchUpRate = -Vector3.Dot(body.angularVelocity, right);
        float pitchError = (target - pitch) * Mathf.Deg2Rad;
        if (Mathf.Abs(pitchError) < 0.2f && Mathf.Abs(pitchUpRate) < 0.4f)
        {
            _pitchIntegral = Mathf.Clamp(
                _pitchIntegral + pitchError * wheelieIntegralGain * Time.fixedDeltaTime,
                -0.4f, 0.4f);
        }
        else if (Mathf.Abs(pitchError) > 0.3f)
        {
            _pitchIntegral = Mathf.MoveTowards(_pitchIntegral, 0f, 2f * Time.fixedDeltaTime);
        }
        float desiredRate = Mathf.Clamp(pitchError * wheelieStiffness + _pitchIntegral,
            -maximumWheelieRate, maximumWheelieRate);
        float torqueUp = Mathf.Clamp((desiredRate - pitchUpRate) * wheelieResponse,
            -maximumWheelieAcceleration, maximumWheelieAcceleration);
        body.AddTorque(right * -torqueUp, ForceMode.Acceleration);
    }

    // Velocidad de giro (yaw) que pide la moto a una velocidad dada. Sin freno
    // trasero respeta el tope fisico de la inclinacion maxima: pedir mas giro
    // del que sostiene la tumba maxima vuelca la moto. Con el freno trasero
    // apretado ese tope sube y la cola se abre de verdad, sobre todo a alta
    // velocidad y con gas (asi el derrape no es solo "apretar espacio").
    private float DesiredYawRate(float speed)
    {
        float rate = NominalYawRate(speed);

        if (_handbrakeInput > 0.01f && speed > 3f)
        {
            float speedBlend = Mathf.InverseLerp(4f, 22f, speed);
            float throttleBlend = 1f + 0.2f * Mathf.Max(0f, _throttleInput);
            float driftRate = Mathf.Lerp(lowSpeedYawRate * 0.5f, driftYawRate, speedBlend);
            rate = Mathf.Max(rate, driftRate * throttleBlend * _handbrakeInput);
        }
        return rate;
    }

    // Giro normal (sin freno trasero). Respeta el tope fisico de la
    // inclinacion de curva: pedir mas giro del que sostiene la tumba vuelca la
    // moto. Se usa tambien para calcular la inclinacion (van de la mano).
    private float NominalYawRate(float speed)
    {
        float normalizedSpeed = Mathf.Clamp01(speed / maximumSpeed);
        float rate = Mathf.Lerp(lowSpeedYawRate, highSpeedYawRate, normalizedSpeed);
        float leanLimit = normalLeanAngle * 0.95f * Mathf.Deg2Rad;
        float maxYawForLean = 9.81f * Mathf.Tan(leanLimit) / Mathf.Max(2f, speed);
        return Mathf.Min(rate, maxYawForLean);
    }

    private void ApplySteering(Vector3 groundNormal, int groundedWheels)
    {
        if (groundedWheels == 0) return;
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        float directionSign = forwardSpeed < -0.2f ? -1f : 1f;
        float desiredYawRate = DesiredYawRate(Mathf.Abs(forwardSpeed));
        float targetYawRate = _steerInput * desiredYawRate * directionSign;
        // Pequeño fraude anti-vuelco: mientras el cuerpo esta profusamente
        // inclinado la orientacion (yaw) pierde autoridad y gana el
        // recobro de ApplyRollControl, evitando girar boca abajo.
        float uprightness = Vector3.Dot(body.rotation * Vector3.up, groundNormal);
        float yawAuthority = uprightness < 0.3f ? 0.25f : 1f;
        // en caballito la rueda delantera no esta apoyada: casi no direcciona
        if (!_frontGrounded) yawAuthority *= 0.35f;
        float currentYawRate = Vector3.Dot(body.angularVelocity, groundNormal);
        if (_handbrakeInput > 0.01f)
        {
            float yawAcceleration = Mathf.Clamp((targetYawRate - currentYawRate) * steeringResponse * yawAuthority, -8f, 8f);
            // con el freno trasero apretado la cola se abre y la moto derrapa
            yawAcceleration += _handbrakeInput * _steerInput * driftYawBoost;
            body.AddTorque(groundNormal * yawAcceleration, ForceMode.Acceleration);
        }
        else
        {
            // Giro normal: servo directo sobre la velocidad de giro. El par solo
            // se quedaba corto (sobre todo con la moto tumbada a alta velocidad:
            // la inercia y el control de balanceo se comian el giro y la moto
            // seguia casi recta). Asi el giro pedido se cumple siempre, suave.
            float lowSpeed = Mathf.InverseLerp(0.3f, 1.5f, Mathf.Abs(forwardSpeed));
            float maxDelta = 12f * Time.fixedDeltaTime * yawAuthority;
            float newYawRate = Mathf.MoveTowards(currentYawRate, targetYawRate * lowSpeed, maxDelta);
            body.angularVelocity += groundNormal * (newYawRate - currentYawRate);
        }
    }

    private void ApplyDriveForce(Vector3 forward, Vector3 right, Vector3 groundNormal, int groundedWheels)
    {
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float forwardSpeed = Vector3.Dot(planarVelocity, forward);
        float driveLimit = _throttleInput < 0f ? reverseSpeed : maximumSpeed;

        // si el piloto salio despedido la moto no puede seguir sola como un
        // misil: se clava unos segundos y queda cerca para poder recuperarla
        if (_crashBrakeTime > 0f)
        {
            _crashBrakeTime = Mathf.Max(0f, _crashBrakeTime - Time.fixedDeltaTime);
            if (groundedWheels > 0 && planarVelocity.sqrMagnitude > 0.04f)
                body.AddForce(-planarVelocity.normalized * crashBrakeDeceleration, ForceMode.Acceleration);
        }

        Vector3 rearContact = rearWheelPivot != null
            ? rearWheelPivot.position - body.rotation * Vector3.up * wheelRadius
            : body.worldCenterOfMass;

        // el empuje va en el punto de contacto trasero, no en el centro de masa:
        // asi la moto levanta el morro sola al acelerar (transferencia de peso real)
        if (_crashBrakeTime <= 0f && Mathf.Abs(_throttleInput) > 0.001f && Mathf.Abs(forwardSpeed) < driveLimit)
        {
            float availableGrip = groundedWheels > 0 ? 1f : 0.2f;
            float driftDrive = Mathf.Lerp(1f, driftThrottleShare, _handbrakeInput);
            if (_handbrakeInput > 0.01f)
            {
                float speedBlend = Mathf.InverseLerp(15f, 30f, planarVelocity.magnitude);
                driftDrive = Mathf.Lerp(driftDrive,
                    driftThrottleShare + driftHighSpeedDriveBonus, speedBlend * _handbrakeInput);
            }
            Vector3 drive = forward * (_throttleInput * acceleration * availableGrip * driftDrive);
            if (_rearGrounded) body.AddForceAtPosition(drive, rearContact, ForceMode.Acceleration);
            else body.AddForce(drive, ForceMode.Acceleration);
        }

        // en el aire no hay rueda que frene: apretar S solo frena en contacto
        if (groundedWheels > 0 && _brakeInput > 0f && planarVelocity.sqrMagnitude > 0.01f)
        {
            float deceleration = Mathf.Lerp(brakeDeceleration, hardBrakeDeceleration, _brakeInput);
            body.AddForce(-planarVelocity.normalized * deceleration, ForceMode.Acceleration);
        }

        // freno trasero (espacio): frena, pero no clava la moto en seco
        if (_handbrakeInput > 0.001f && groundedWheels > 0)
        {
            float brakeSign = forwardSpeed < 0f ? -1f : 1f;
            Vector3 rearDrag = -forward * (brakeSign * handbrakeDeceleration * _handbrakeInput);
            if (_rearGrounded) body.AddForceAtPosition(rearDrag, rearContact, ForceMode.Acceleration);
            else body.AddForce(rearDrag, ForceMode.Acceleration);
        }

        if (groundedWheels > 0)
        {
            float lateralSpeed = Vector3.Dot(planarVelocity, right);
            float speed = planarVelocity.magnitude;
            float slipRad = speed > 0.5f
                ? Vector3.Angle(planarVelocity / speed, forward) * Mathf.Deg2Rad
                : 0f;

            if (_handbrakeInput > 0.01f && speed > 1.5f)
            {
                // Derrape estilo GTA: en vez de frenar la velocidad de costado
                // (que se comia 2/3 de la velocidad), la velocidad GIRA hacia el
                // rumbo manteniendo su magnitud. El angulo de derrape queda en el
                // equilibrio entre el giro que pide la moto y esta alineacion:
                // a mas velocidad, derrape algo mas abierto; y si se pasa del
                // limite, la alineacion se acelera para no trompear.
                float alignRate = Mathf.Lerp(driftAlignRate, driftAlignRateHighSpeed,
                    Mathf.Clamp01(speed / 30f));
                float overSlip = Mathf.Max(0f, slipRad * Mathf.Rad2Deg - driftMaxSlip);
                alignRate *= 1f + 3f * overSlip / Mathf.Max(1f, driftMaxSlip);
                float stepRad = slipRad * alignRate * Time.fixedDeltaTime * _handbrakeInput;
                Vector3 newDir = Vector3.RotateTowards(planarVelocity / speed, forward, stepRad, 0f);
                Vector3 vertical = Vector3.Project(body.linearVelocity, groundNormal);
                body.linearVelocity = newDir * speed + vertical;
                // agarre lateral residual minimo: casi hielo, solo evita que el
                // cuerpo quede girando sin traslacion (frena muy poco la deriva)
                body.AddForce(-right * lateralSpeed * (lateralGrip * 0.015f), ForceMode.Acceleration);
            }
            else
            {
                body.AddForce(-right * lateralSpeed * lateralGrip, ForceMode.Acceleration);
            }
        }

        if (planarVelocity.sqrMagnitude > 0.001f)
        {
            // la rodadura solo existe con ruedas en el suelo; en el aire solo
            // queda la resistencia del aire, para no frenar los saltos.
            if (groundedWheels > 0)
                body.AddForce(-planarVelocity.normalized * rollingResistance, ForceMode.Acceleration);
            body.AddForce(-planarVelocity * (planarVelocity.magnitude * aerodynamicDrag), ForceMode.Acceleration);
        }

        Vector3 currentPlanarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float currentForwardSpeed = Vector3.Dot(currentPlanarVelocity, forward);
        float activeLimit = currentForwardSpeed < 0f ? reverseSpeed : maximumSpeed;
        if (Mathf.Abs(currentForwardSpeed) > activeLimit)
        {
            body.linearVelocity -= forward * (currentForwardSpeed - Mathf.Sign(currentForwardSpeed) * activeLimit);
        }
    }

    private void UpdateDriftSmoke(Vector3 forward, Vector3 right, Vector3 groundNormal)
    {
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float speed = planarVelocity.magnitude;
        float slipDeg = speed > 1f
            ? Mathf.Abs(Vector3.SignedAngle(forward, planarVelocity / speed, groundNormal))
            : 0f;
        float speedFactor = Mathf.InverseLerp(2f, 9f, speed);
        float slide = Mathf.InverseLerp(8f, 26f, slipDeg);
        float intensity = Mathf.Max(_handbrakeInput * speedFactor, slide * speedFactor * 0.85f);
        if (_brakeInput > 0.85f && speed > 6f) intensity = Mathf.Max(intensity, 0.3f);
        IsDrifting = intensity > 0.15f;

        if (!smokeEnabled || driftSmoke == null || !_rearGrounded || intensity < 0.03f)
            return;

        Vector3 contact = rearWheelPivot != null
            ? rearWheelPivot.position - Vector3.up * wheelRadius
            : body.position;
        _smokeAccumulator += intensity * smokeRate * Time.fixedDeltaTime;
        int count = Mathf.Clamp(Mathf.FloorToInt(_smokeAccumulator), 0, 6);
        if (count <= 0) return;
        _smokeAccumulator -= count;

        for (int i = 0; i < count; i++)
        {
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();
            emit.position = contact
                + right * UnityEngine.Random.Range(-0.12f, 0.12f)
                + forward * UnityEngine.Random.Range(-0.25f, 0.12f)
                + Vector3.up * 0.06f;
            emit.velocity = planarVelocity * 0.12f
                + right * UnityEngine.Random.Range(-0.5f, 0.5f)
                + forward * UnityEngine.Random.Range(-0.4f, 0.4f)
                + Vector3.up * UnityEngine.Random.Range(0.15f, 0.45f);
            emit.startLifetime = smokeLifetime * UnityEngine.Random.Range(0.7f, 1.2f);
            emit.startSize = smokeSize * UnityEngine.Random.Range(0.7f, 1.3f);
            Color color = smokeColor;
            color.a *= Mathf.Lerp(0.55f, 1f, intensity);
            emit.startColor = color;
            emit.rotation = UnityEngine.Random.Range(0f, 360f);
            driftSmoke.Emit(emit, 1);
        }
    }

    private void EnsureDriftSmoke()
    {
        if (!smokeEnabled || driftSmoke != null) return;

        GameObject smokeObject = new GameObject("DriftSmoke");
        smokeObject.transform.SetParent(transform, false);
        if (rearWheelPivot != null)
            smokeObject.transform.position = rearWheelPivot.position;

        driftSmoke = smokeObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = driftSmoke.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(smokeLifetime * 0.7f, smokeLifetime * 1.2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(smokeSize * 0.6f, smokeSize * 1.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(smokeColor);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.gravityModifier = -0.02f;

        // la emision es manual (Emit) para que solo salga humo cuando derrapa
        ParticleSystem.EmissionModule emission = driftSmoke.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = driftSmoke.shape;
        shape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule fade = driftSmoke.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.55f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule grow = driftSmoke.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.6f)));

        ParticleSystemRenderer smokeRenderer = driftSmoke.GetComponent<ParticleSystemRenderer>();
        smokeRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        smokeRenderer.sharedMaterial = CreateSmokeMaterial();
        smokeRenderer.sortMode = ParticleSystemSortMode.Distance;
        smokeRenderer.minParticleSize = 0.02f;
        smokeRenderer.maxParticleSize = 2f;

        driftSmoke.Play();
    }

    private static Material CreateSmokeMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material material = new Material(shader);
        material.name = "MotoDriftSmoke (Runtime)";
        Texture2D texture = CreateSmokeTexture();
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        material.SetOverrideTag("RenderType", "Transparent");
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }

    private static Texture2D CreateSmokeTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "MotoSmokeSoftCircle";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - radius), 2.2f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private void UpdateWheelVisuals()
    {
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        _wheelRotation = Mathf.Repeat(_wheelRotation + forwardSpeed / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg * Time.fixedDeltaTime, 360f);
        float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maximumSpeed);
        float steeringAngle = _steerInput * maximumVisualSteerAngle * Mathf.Lerp(1f, 0.45f, speedRatio);
        // al derrapar el manillar contravolantea (apunta hacia donde se desliza):
        // el deslizamiento con signo da el angulo y se mezcla con el del freno
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        if (planarVelocity.sqrMagnitude > 1f && _handbrakeInput > 0.01f)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;
            float slipSigned = Vector3.SignedAngle(flatForward, planarVelocity.normalized, Vector3.up);
            float counterSteer = Mathf.Clamp(slipSigned * 1.1f, -maximumVisualSteerAngle, maximumVisualSteerAngle);
            steeringAngle = Mathf.Lerp(steeringAngle, counterSteer, _handbrakeInput);
        }
        if (frontWheelPivot != null)
            frontWheelPivot.localRotation = Quaternion.Euler(0f, steeringAngle, 0f);
        SetWheelSpin(frontWheelVisual);
        SetWheelSpin(rearWheelVisual);
    }

    private void SetWheelSpin(Transform wheel)
    {
        if (wheel != null)
            wheel.localRotation = Quaternion.Euler(0f, 0f, 90f) *
                                  Quaternion.AngleAxis(_wheelRotation, Vector3.up);
    }

    private void UpdateVisualLean()
    {
        if (visualRoot == null) return;
        float speed = Mathf.Abs(Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward));
        float speedRatio = Mathf.InverseLerp(leanStartSpeed, Mathf.Max(leanStartSpeed + 0.1f, leanFullSpeed), speed);
        float targetLean = -_steerInput * maximumLeanAngle * speedRatio * visualLeanShare;
        float blend = 1f - Mathf.Exp(-leanResponse * Time.fixedDeltaTime);
        _leanAngle = Mathf.Lerp(_leanAngle, targetLean, blend);
        visualRoot.localRotation = _visualBaseRotation * Quaternion.Euler(0f, 0f, _leanAngle);
    }



    private void ReadInteractionInput(out bool pressed)
    {
        pressed = _interactAction != null && _interactAction.WasPressedThisFrame();
        if (!pressed) pressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        if (!pressed && Gamepad.current != null) pressed = Gamepad.current.buttonSouth.wasPressedThisFrame;
    }

    private void ReadDrivingInput(out bool interactPressed)
    {
        Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        float x = moveInput.x;
        float y = moveInput.y;
        Keyboard keyboard = Keyboard.current;
        if (moveInput.sqrMagnitude < 0.0001f && keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            Vector2 stick = gamepad.leftStick.ReadValue();
            if (moveInput.sqrMagnitude < 0.0001f && Mathf.Abs(x) < 0.01f) x = stick.x;
            if (moveInput.sqrMagnitude < 0.0001f && Mathf.Abs(y) < 0.01f) y = stick.y;
            y = Mathf.Max(y, gamepad.rightTrigger.ReadValue());
        }

        _steerInput = Mathf.Clamp(x, -1f, 1f);
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        if (y < -0.05f && forwardSpeed > 0.6f)
        {
            _throttleInput = 0f;
            _brakeInput = Mathf.Clamp01(-y);
        }
        else if (y > 0.05f && forwardSpeed < -0.6f)
        {
            _throttleInput = 0f;
            _brakeInput = Mathf.Clamp01(y);
        }
        else
        {
            _throttleInput = Mathf.Clamp(y, -1f, 1f);
            _brakeInput = 0f;
        }

        // Espacio / LT: freno trasero a fondo -> derrape. Entra progresivamente
        // en FixedUpdate (handbrakeAttack), no de golpe.
        bool handbrake = keyboard != null && keyboard.spaceKey.isPressed;
        // Shift / RB: caballito manual.
        bool wheelie = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        if (gamepad != null)
        {
            handbrake = handbrake || gamepad.leftTrigger.ReadValue() > 0.15f;
            wheelie = wheelie || gamepad.rightShoulder.isPressed;
        }
        _handbrakeTarget = handbrake ? 1f : 0f;
        _wheelieTarget = wheelie ? 1f : 0f;

        interactPressed = _interactAction != null && _interactAction.WasPressedThisFrame();
        if (!interactPressed) interactPressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        if (!interactPressed && gamepad != null) interactPressed = gamepad.buttonSouth.wasPressedThisFrame;
    }

    public bool TryEnter(GameObject driver)
    {
        if (_driver != null || driver == null || seatAnchor == null || !driver.CompareTag("Player")) return false;
        if ((transform.position - driver.transform.position).sqrMagnitude > interactionRange * interactionRange) return false;

        PlayerHealth health = driver.GetComponent<PlayerHealth>();
        if (health != null && health.IsDead) return false;

        _driver = driver;
        _previousParent = driver.transform.parent;
        _previousLocalScale = driver.transform.localScale;
        _driverController = driver.GetComponent<CharacterController>();
        _driverMotor = driver.GetComponent<PlayerMotor>();
        _driverShooting = driver.GetComponent<PlayerShooting>();
        _driverCombat = driver.GetComponent<PlayerCombatController>();
        _driverAim = driver.GetComponent<PlayerAimController>();
        _driverWeapons = driver.GetComponent<WeaponManager>();
        _driverGrenades = driver.GetComponent<GrenadeSystem>();
        _driverAnimationController = driver.GetComponent<PlayerAnimationController>();
        InputActionAsset inputActions = _driverMotor != null ? _driverMotor.InputActions : null;
        _moveAction = FindPlayerAction(inputActions, moveActionName);
        _interactAction = FindPlayerAction(inputActions, interactActionName);

        _controllerWasEnabled = _driverController != null && _driverController.enabled;
        _motorWasEnabled = _driverMotor != null && _driverMotor.enabled;
        _shootingWasEnabled = _driverShooting != null && _driverShooting.enabled;
        _combatWasEnabled = _driverCombat != null && _driverCombat.enabled;
        _aimWasEnabled = _driverAim != null && _driverAim.enabled;
        _weaponsWereEnabled = _driverWeapons != null && _driverWeapons.enabled;
        _grenadesWereEnabled = _driverGrenades != null && _driverGrenades.enabled;
        _animationWasRiding = _driverAnimationController != null && _driverAnimationController.IsVehicleRiding;
        _moveActionWasEnabled = _moveAction != null && _moveAction.enabled;
        _interactActionWasEnabled = _interactAction != null && _interactAction.enabled;

        if (_driverController != null) _driverController.enabled = false;
        SetEnabled(_driverMotor, false);
        SetEnabled(_driverShooting, false);
        SetEnabled(_driverCombat, false);
        SetEnabled(_driverAim, false);
        SetEnabled(_driverWeapons, false);
        SetEnabled(_driverGrenades, false);
        if (_driverAnimationController != null) _driverAnimationController.SetVehicleRiding(true);
        _moveAction?.Enable();
        _interactAction?.Enable();

        driver.transform.SetParent(seatAnchor, false);
        // escala constante en mundo: divide entre la escala combinada del vehiculo
        // para que el conductor conserve su tamano real subido y al bajar.
        Vector3 seatScale = seatAnchor.lossyScale;
        driver.transform.localScale = new Vector3(
            _previousLocalScale.x / seatScale.x,
            _previousLocalScale.y / seatScale.y,
            _previousLocalScale.z / seatScale.z);
        // anclaje del asiento en terminos de mundo (independiente de la escala
        // del prefab: evita que un parentscale >1 hunda al conductor bajo el piso)
        Vector3 seatWorld = seatAnchor.position +
                            seatAnchor.rotation * new Vector3(0f, -seatDropWorld, -0.08f);
        driver.transform.localPosition = seatAnchor.InverseTransformPoint(seatWorld);
        driver.transform.localRotation = Quaternion.identity;

        Camera camera = Camera.main;
        _cameraController = camera != null ? camera.GetComponent<ThirdPersonCameraController>() : null;
        if (_cameraController != null)
        {
            _previousCameraTarget = _cameraController.target;
            _previousCameraOffset = _cameraController.offset;
            _cameraController.target = cameraAnchor != null ? cameraAnchor : seatAnchor;
            _cameraController.offset = new Vector3(0.25f, 1.55f, -4.2f);
            _cameraController.SetSpeedSource(this);
        }

        _wheelieCrashed = false;
        _wheelieHoldTime = 0f;
        _crashBrakeTime = 0f;
        _statusMessage = "Conducción: WASD/flechas, Shift caballito, Espacio derrape, E bajar (detenida).";
        _messageUntil = Time.time + 4f;
        DriverEntered?.Invoke(this, driver);
        return true;
    }

    public bool TryExit(GameObject driver)
    {
        if (_driver == null || driver == null || driver != _driver) return false;
        if (SpeedMetersPerSecond > maximumExitSpeed)
        {
            ShowMessage("Reduce la velocidad para bajar.");
            return false;
        }

        Vector3 exitPosition;
        if (!TryFindSafeExit(out exitPosition))
        {
            ShowMessage("No hay espacio seguro para bajar.");
            return false;
        }

        RestoreDriver(exitPosition, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        return true;
    }

    private bool TryFindSafeExit(out Vector3 position)
    {
        position = exitPoint != null ? exitPoint.position : transform.position + transform.right * 1.4f;
        RaycastHit groundHit;
        if (Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out groundHit, 8f, groundLayers, QueryTriggerInteraction.Ignore))
            position = groundHit.point + Vector3.up * 0.06f;

        Vector3 bottom = position + Vector3.up * riderCapsuleRadius;
        Vector3 top = position + Vector3.up * Mathf.Max(riderCapsuleRadius, riderCapsuleHeight - riderCapsuleRadius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, riderCapsuleRadius, _exitOverlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider overlap = _exitOverlaps[i];
            if (overlap == null || overlap.attachedRigidbody == body || overlap.transform.IsChildOf(transform)) continue;
            if (_driver != null && (overlap.transform == _driver.transform || overlap.transform.IsChildOf(_driver.transform))) continue;
            return false;
        }
        return true;
    }

    private void RestoreDriver(Vector3 position, Quaternion rotation)
    {
        if (_driver == null) return;
        GameObject oldDriver = _driver;
        oldDriver.transform.SetParent(_previousParent, false);
        oldDriver.transform.localScale = _previousLocalScale; // deshace la compensacion de escala del montaje
        oldDriver.transform.SetPositionAndRotation(position, rotation);

        if (_driverController != null) _driverController.enabled = _controllerWasEnabled;
        SetEnabled(_driverMotor, _motorWasEnabled);
        SetEnabled(_driverShooting, _shootingWasEnabled);
        SetEnabled(_driverCombat, _combatWasEnabled);
        SetEnabled(_driverAim, _aimWasEnabled);
        SetEnabled(_driverWeapons, _weaponsWereEnabled);
        SetEnabled(_driverGrenades, _grenadesWereEnabled);
        if (_driverAnimationController != null)
            _driverAnimationController.SetVehicleRiding(_animationWasRiding);
        if (_moveAction != null)
        {
            if (_moveActionWasEnabled) _moveAction.Enable();
            else _moveAction.Disable();
        }
        if (_interactAction != null)
        {
            if (_interactActionWasEnabled) _interactAction.Enable();
            else _interactAction.Disable();
        }

        if (_cameraController != null)
        {
            _cameraController.target = _previousCameraTarget != null ? _previousCameraTarget : oldDriver.transform;
            _cameraController.offset = _previousCameraOffset;
            _cameraController.SetSpeedSource(null);
        }

        _driver = null;
        _hasExternalControlOverride = false;
        _candidate = oldDriver.transform;
        _driverController = null;
        _driverMotor = null;
        _driverShooting = null;
        _driverCombat = null;
        _driverAim = null;
        _driverWeapons = null;
        _driverGrenades = null;
        _driverAnimationController = null;
        _moveAction = null;
        _interactAction = null;
        _cameraController = null;
        _previousCameraTarget = null;
        _throttleInput = 0f;
        _brakeInput = 0f;
        _steerInput = 0f;
        _handbrakeInput = 0f;
        _handbrakeTarget = 0f;
        _wheelieInput = 0f;
        _wheelieTarget = 0f;
        _statusMessage = "Has bajado de la motocicleta.";
        _messageUntil = Time.time + 3f;
        DriverExited?.Invoke(this, oldDriver);
    }

    private void ForceReleaseDriver(string reason)
    {
        if (_driver == null) return;
        Vector3 position;
        if (!TryFindSafeExit(out position))
            position = transform.position + transform.right * 1.5f + Vector3.up * 0.1f;
        Debug.LogWarning("[Motorcycle] " + reason, this);
        RestoreDriver(position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
    }

    private bool _driverHealthIsDead()
    {
        PlayerHealth health = _driver != null ? _driver.GetComponent<PlayerHealth>() : null;
        return health != null && health.IsDead;
    }

    private void ClearDriverIfDestroyed()
    {
        if (_driver != null) return;
        if (_cameraController != null)
        {
            _cameraController.target = _previousCameraTarget;
            _cameraController.offset = _previousCameraOffset;
            _cameraController.SetSpeedSource(null);
        }
        _driverController = null;
        _driverMotor = null;
        _driverShooting = null;
        _driverCombat = null;
        _driverAim = null;
        _driverWeapons = null;
        _driverGrenades = null;
        _driverAnimationController = null;
        _cameraController = null;
        _previousCameraTarget = null;
        _moveAction = null;
        _interactAction = null;
        _throttleInput = 0f;
        _brakeInput = 0f;
        _steerInput = 0f;
        _handbrakeInput = 0f;
        _handbrakeTarget = 0f;
        _wheelieInput = 0f;
        _wheelieTarget = 0f;
        IsDrifting = false;
    }

    private void OnDisable()
    {
        if (_driver != null)
        {
            Vector3 position;
            if (!TryFindSafeExit(out position))
                position = transform.position + transform.right * 1.5f + Vector3.up * 0.1f;
            RestoreDriver(position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        }
        else
        {
            if (_cameraController != null || _driverMotor != null)
                ClearDriverIfDestroyed();
        }
    }

    private void OnGUI()
    {
        if (!showInteractionPrompt) return;
        if (_driver != null)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 150f, Screen.height - 78f, 360f, 28f), "E: bajar (solo detenida)");
            DrawSpeedometer();
        }
        else if (_candidate != null && (transform.position - _candidate.position).sqrMagnitude <= interactionRange * interactionRange)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 100f, Screen.height - 78f, 260f, 28f), "E: subir a la motocicleta");
        }
        if (!string.IsNullOrEmpty(_statusMessage) && Time.time < _messageUntil)
            GUI.Label(new Rect(Screen.width * 0.5f - 210f, Screen.height - 108f, 460f, 28f), _statusMessage);
    }

    // velocimetro real: numero grande + barra de velocidad. Se dibuja solo
    // mientras el jugador conduce.
    private void DrawSpeedometer()
    {
        if (_speedNumberStyle == null)
        {
            _speedNumberStyle = new GUIStyle(GUI.skin.label);
            _speedNumberStyle.fontSize = 44;
            _speedNumberStyle.fontStyle = FontStyle.Bold;
            _speedNumberStyle.alignment = TextAnchor.UpperRight;
            _speedNumberStyle.normal.textColor = Color.white;

            _speedUnitStyle = new GUIStyle(GUI.skin.label);
            _speedUnitStyle.fontSize = 15;
            _speedUnitStyle.alignment = TextAnchor.UpperRight;
            _speedUnitStyle.normal.textColor = new Color(0.75f, 0.82f, 0.9f);
        }

        float kmh = PlanarSpeedKilometersPerHour;
        float fraction = Mathf.Clamp01(kmh / (maximumSpeed * 3.6f));

        const float width = 196f;
        const float height = 104f;
        Rect panel = new Rect(Screen.width - width - 22f, Screen.height - height - 20f, width, height);
        Color previous = GUI.color;

        GUI.color = new Color(0.02f, 0.03f, 0.05f, 0.55f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = previous;

        GUI.Label(new Rect(panel.x + 10f, panel.y + 0f, panel.width - 22f, 58f), kmh.ToString("0"), _speedNumberStyle);
        GUI.Label(new Rect(panel.x + 10f, panel.y + 54f, panel.width - 22f, 20f), "km/h", _speedUnitStyle);

        Rect barBackground = new Rect(panel.x + 14f, panel.y + height - 20f, panel.width - 28f, 6f);
        GUI.color = new Color(1f, 1f, 1f, 0.16f);
        GUI.DrawTexture(barBackground, Texture2D.whiteTexture);
        Rect bar = new Rect(barBackground.x, barBackground.y, barBackground.width * fraction, barBackground.height);
        GUI.color = Color.Lerp(new Color(0.35f, 0.95f, 0.65f), new Color(1f, 0.35f, 0.2f), fraction);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private void ShowMessage(string message)
    {
        _statusMessage = message;
        _messageUntil = Time.time + 2f;
    }

    private static void SetEnabled(Behaviour behaviour, bool value)
    {
        if (behaviour != null) behaviour.enabled = value;
    }

    private InputAction FindPlayerAction(InputActionAsset inputActions, string actionName)
    {
        if (inputActions == null || string.IsNullOrEmpty(actionName)) return null;
        InputAction action = inputActions.FindAction(actionName, false);
        if (action == null && !string.IsNullOrEmpty(playerActionMapName))
            action = inputActions.FindAction(playerActionMapName + "/" + actionName, false);
        return action;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = IsOccupied ? Color.red : Color.cyan;
        Gizmos.DrawWireSphere(transform.position, interactionRange);
        DrawSuspensionGizmo(frontSuspensionPoint);
        DrawSuspensionGizmo(rearSuspensionPoint);
        if (exitPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(exitPoint.position, riderCapsuleRadius);
        }
    }

    private void DrawSuspensionGizmo(Transform mount)
    {
        if (!drawSuspensionGizmos || mount == null) return;
        Vector3 up = transform.up;
        Vector3 end = mount.position - up * (suspensionRestLength + suspensionDroop + wheelRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(mount.position, end);
        Gizmos.DrawWireSphere(end, wheelRadius);
    }

    private void OnValidate()
    {
        maximumLeanAngle = Mathf.Clamp(maximumLeanAngle, 0f, 45f);
        maximumWheelieAngle = Mathf.Clamp(maximumWheelieAngle, 0f, 60f);
        leanStartSpeed = Mathf.Max(0f, leanStartSpeed);
        leanFullSpeed = Mathf.Max(leanStartSpeed + 0.1f, leanFullSpeed);
        leanResponse = Mathf.Max(0.1f, leanResponse);
        autoWheelieEndSpeed = Mathf.Max(0.1f, autoWheelieEndSpeed);
        driftMaxSlip = Mathf.Max(1f, driftMaxSlip);
        handbrakeAttack = Mathf.Max(0.1f, handbrakeAttack);
        smokeRate = Mathf.Max(0f, smokeRate);
        smokeLifetime = Mathf.Max(0.1f, smokeLifetime);
        smokeSize = Mathf.Max(0.01f, smokeSize);
    }
}
