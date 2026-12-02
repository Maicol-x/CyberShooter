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
    // droop largo (v3.1): absorbe los aterrizajes de saltos y caballitos; antes
    // 0.16 m y la rueda delantera pegaba demasiado seco al caer.
    [SerializeField, Min(0f)] private float suspensionDroop = 0.23f;
    // mas blanda para acompanar el droop largo: la transferencia de peso al
    // acelerar/frenar se nota mas natural y deja de sentirse dura de muelle.
    [SerializeField, Min(0f)] private float suspensionSpring = 29000f;
    [SerializeField, Min(0f)] private float suspensionDamper = 3600f;
    [SerializeField, Min(1f)] private float suspensionForceLimit = 1.8f;
    [Tooltip("Radio extra para detección de suelo en frenada/dirección (evita perder contacto en rampas pronunciadas)")]
    [SerializeField, Min(0f)] private float groundCheckRadius = 1.2f;
    [Tooltip("Distancia extra hacia abajo desde el COM para el sphere cast de frenada (m)")]
    [SerializeField, Min(0f)] private float groundCheckDownOffset = 0.4f;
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

    [Header("Afinado v3.1 (feedback de conduccion octubre 2026)")]
    [Tooltip("Retroceso del centro de masa (m) durante el caballito: lo estabiliza sin pedir mas torque")]
    [SerializeField, Min(0f)] private float wheelieComBackShift = 0.035f;
    [Tooltip("Pitch (grados) a partir del cual el centro de masa empieza a moverse atras")]
    [SerializeField, Min(1f)] private float wheelieComShiftPitch = 13f;
    [Tooltip("Respuesta del manillar a menos de 15 km/h (nerviosismo gamepad)")]
    [SerializeField, Min(0.5f)] private float steeringResponseLow = 5.0f;
    [Tooltip("Respuesta del manillar entre 15 y 60 km/h")]
    [SerializeField, Min(0.5f)] private float steeringResponseMid = 6.5f;
    [Tooltip("Fraccion de autoridad de giro que queda en caballito (antes 0.35: se sentia bloqueada)")]
    [SerializeField, Range(0.2f, 0.7f)] private float wheelieSteeringAuthority = 0.43f;
    [Tooltip("Fraccion del agarre lateral que queda durante el derrape (antes 0.015: hielo puro)")]
    [SerializeField, Range(0.01f, 0.05f)] private float driftResidualGripShare = 0.0215f;
    [Tooltip("Slip (grados) a partir del cual el derrape mete ruido impredecible")]
    [SerializeField, Min(10f)] private float driftNoiseSlipThreshold = 38f;
    [Tooltip("Par maximo del ruido de derrape (rad/s2), Perlin de baja frecuencia")]
    [SerializeField, Min(0f)] private float driftNoiseStrength = 0.55f;
    [SerializeField, Min(0.05f)] private float driftNoiseFrequency = 0.6f;
    [Tooltip("Pitch (grados) donde el motor empieza a bajar potencia en caballito")]
    [SerializeField, Range(20f, 50f)] private float wheeliePowerDipPitch = 30f;
    [Tooltip("Potencia minima del motor al limite del caballito (fraccion del empuje)")]
    [SerializeField, Range(0.3f, 0.9f)] private float wheeliePowerDipFloor = 0.5f;
    [Tooltip("Damping angular extra mientras dura el crash post-caballito")]
    [SerializeField, Min(0f)] private float crashAngularDamping = 4.5f;
    [Tooltip("Micro-freno de motor al soltar el gas de golpe a alta velocidad (m/s2)")]
    [SerializeField, Min(0f)] private float engineBrakeStrength = 0.5f;
    [Tooltip("Duracion del micro-freno de motor (s)")]
    [SerializeField, Min(0.05f)] private float engineBrakeDuration = 0.25f;
    [Tooltip("Fuerza del caballito en el aire (Shift saltado = acrobacia): fraccion de la tasa maxima de pitch")]
    [SerializeField, Range(0.1f, 1f)] private float airWheelieControlFactor = 0.6f;

    // v3.4: acrobacias aereas — par directo en lugar de cascada (la cascada
    // alcanzaba su tasa objetivo y la moto se quedaba vertical sin cerrar
    // la vuelta completa).
    [Tooltip("Aceleracion angular de pitch en el aire con Shift (rad/s2)")]
    [SerializeField, Min(0f)] private float airPitchAcceleration = 9f;
    [Tooltip("Tasa maxima de pitch aerea (rad/s); pasado este punto el torque deja de empujar")]
    [SerializeField, Min(0.5f)] private float airPitchMaxRate = 10f;
    [Tooltip("maxAngularVelocity en el aire con acrobacia; el tope de 7 de tierra no deja cerrar la voltereta")]
    [SerializeField, Min(3.5f)] private float airMaxAngularVelocity = 12f;
    [Tooltip("Color de humo con derrape agresivo (casi negro)")]
    [SerializeField] private Color driftSmokeDarkColor = new Color(0.09f, 0.09f, 0.10f, 0.50f);
    [Tooltip("Multiplicador maximo de tamano de humo en carreras de mas de 90-100 km/h")]
    [SerializeField, Min(1f)] private float driftSmokeHighSpeedSize = 2.1f;

    [Header("Wheelie / derrape")]
    [SerializeField, Min(0f)] private float autoWheelieThrottle = 0.55f;
    [SerializeField, Min(0f)] private float autoWheelieAngle = 10f;
    // corte del caballito automatico subido a 12.5 m/s (v3.1: 10 se sentia temprano)
    [SerializeField, Min(0f)] private float autoWheelieEndSpeed = 12.5f;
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
    // Dos frenos a la vez (espacio + S): no es un derrape abierto, es un
    // derrape cerrado y brusco. El yaw y la alineacion de la velocidad suben
    // juntos para que la moto pivote sobre si misma y la trazada se cierre.
    // El freno de servicio se suaviza para que el pivote se vea antes de
    // clavar la moto en seco.
    [SerializeField] private bool combinedBrakeDriftEnabled = true;
    [SerializeField, Range(1f, 3f)] private float combinedBrakeYawBoost = 1.7f;
    [SerializeField, Range(1f, 3f)] private float combinedBrakeAlignBoost = 1.6f;
    // derrape cerrado (v3.1): se suavizo el freno de servicio de 0.6 a 0.48
    // para que la moto pivote mas limpio y conserve mejor la velocidad.
    [SerializeField, Range(0.1f, 1f)] private float combinedBrakeDecelerationScale = 0.48f;

    [Header("Humo de derrape")]
    [SerializeField] private bool smokeEnabled = true;
    [SerializeField] private ParticleSystem driftSmoke;
    [SerializeField, Min(0f)] private float smokeRate = 45f;
    [SerializeField, Min(0.1f)] private float smokeLifetime = 0.9f;
    [SerializeField, Min(0.01f)] private float smokeSize = 0.5f;
    [SerializeField] private Color smokeColor = new Color(0.78f, 0.78f, 0.78f, 0.35f);

    [Header("Driving")]
    [Tooltip("Velocidad maxima base en 6ª marcha sin nitro: 72.22 m/s = 260 km/h")]
    [SerializeField, Min(1f)] private float maximumSpeed = 72.22f;
    [SerializeField, Min(0f)] private float reverseSpeed = 6f;
    [SerializeField, Min(0f)] private float acceleration = 9.5f;
    // v3.2: frenada de verdad (el doble). Antes 9/15: de 50 km/h bajaba
    // a 20 en "un buen rato" — insuficiente para detenerse.
    [SerializeField, Min(0f)] private float brakeDeceleration = 15f;
    [SerializeField, Min(0f)] private float hardBrakeDeceleration = 24f;

    [Header("Boost (nitro)")]
    [Tooltip("Segundos totales del tanque de nitro (recargable)")]
    [SerializeField, Min(0f)] private float boostCapacitySeconds = 20f;
    [Tooltip("Empuje extra del boost (m/s2), se suma a la aceleracion normal")]
    [SerializeField, Min(0f)] private float boostExtraAcceleration = 14f;
    [Tooltip("Velocidad maxima con boost activo: 83.33 m/s = 300 km/h")]
    [SerializeField, Min(1f)] private float boostSpeedMultiplier = 1.155f;
    [Tooltip("Recarga por segundo del tanque cuando el boost no esta activo")]
    [SerializeField, Min(0f)] private float boostRechargePerSecond = 2.5f;
    [Tooltip("Segundos de espera antes de empezar a recargar tras usar el boost")]
    [SerializeField, Min(0f)] private float boostRechargeDelay = 0.5f;
    [SerializeField, Min(0f)] private float rollingResistance = 0.35f;
    [SerializeField, Min(0f)] private float aerodynamicDrag = 0.0010f;

    [Header("Transmision / Caja de Cambios (6 Marchas)")]
    [SerializeField] private bool automaticTransmission = true;
    [Tooltip("Duracion del corte de inyeccion al meter marcha (segundos)")]
    [SerializeField, Range(0.08f, 0.35f)] private float shiftDipDuration = 0.18f;
    [Tooltip("Fuerza del tiron de retencion/freno motor durante el cambio de marcha (m/s2)")]
    [SerializeField, Range(0f, 6f)] private float shiftDipDeceleration = 2.0f;
    [Tooltip("RPM minimas (ralenti)")]
    [SerializeField] private float idleRPM = 1200f;
    [Tooltip("RPM maximas (corte de inyeccion)")]
    [SerializeField] private float maxRPM = 13500f;

    // Velocidades maximas por marcha en m/s:
    // 1ª: 70 km/h (19.5 m/s)
    // 2ª: 115 km/h (32.0 m/s)
    // 3ª: 160 km/h (44.5 m/s)
    // 4ª: 205 km/h (57.0 m/s)
    // 5ª: 235 km/h (65.5 m/s)
    // 6ª: 260 km/h (72.2 m/s) - Velocidad punta natural entre 240 y 260 km/h
    // Con Boost (Nitro): estira la 6ª hasta 300 km/h (83.33 m/s)
    private static readonly float[] GearMaxSpeeds = { 19.5f, 32.0f, 44.5f, 57.0f, 65.5f, 72.2f };
    private static readonly float[] GearTorqueMultipliers = { 1.40f, 1.15f, 0.95f, 0.80f, 0.68f, 0.58f };

    private int _currentGear = 1;
    private float _shiftTimer = 0f;
    private float _engineRPM = 1200f;
    [SerializeField, Min(0f)] private float steeringResponse = 7f;
    // v3.6: tasas de giro ARCADE (antes 1.45 / 0.48 = radio 24m a 80 km/h = bus).
    // Ahora: 3.5 rad/s (200°/s) en baja, 2.2 rad/s (126°/s) en alta = radio ~10m a 80 km/h.
    [SerializeField, Min(0f)] private float lowSpeedYawRate = 3.5f;
    [SerializeField, Min(0f)] private float highSpeedYawRate = 2.2f;
    [SerializeField, Range(0f, 45f)] private float maximumVisualSteerAngle = 24f;
    // v3.6: inclinación máxima real de moto deportiva (antes 26° = muy conservador).
    // 50° permite giro físico real a alta velocidad; el visual usa normalLeanAngle.
    [SerializeField, Range(0f, 60f)] private float maximumLeanAngle = 50f;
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
    // v3.5: contacto de suelo dedicado para freno/dirección (sphere cast desde el centro)
    private bool _brakingGrounded;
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
    private float _baseAngularDamping;
    private Vector3 _baseCenterOfMass;
    private float _wheelieComShift;
    private float _wheeliePowerFactor = 1f;
    private float _engineBrakeTimer;
    private float _previousThrottleInput;
    private float _boostRemaining;
    private float _boostRechargeTimer;
    private bool _boostActive;
    private bool _boostHeld;
    private GUIStyle _speedNumberStyle;
    private GUIStyle _speedUnitStyle;
    private float _nextNearbySearch;
    private float _messageUntil;
    private string _statusMessage;
    private Quaternion _visualBaseRotation;
    private bool _initialized;
    private bool _hasExternalControlOverride;
    private bool _isWrecked;
    private float _wreckSlideSign = 1f;
    private GUIStyle _hudPromptStyle;
    private GUIStyle _hudStatusStyle;
    private GUIStyle _gearBadgeStyle;
    private GUIStyle _barLabelStyle;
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
    public bool IsBoostActive => _boostActive;
    public int CurrentGear => _currentGear;
    public float EngineRPM => _engineRPM;

    public float GetShiftProgress()
    {
        if (_currentGear == -1)
            return Mathf.Clamp01(Mathf.Abs(PlanarSpeedMetersPerSecond) / reverseSpeed);
        int gearIdx = Mathf.Clamp(_currentGear - 1, 0, 5);
        float minSpeed = gearIdx == 0 ? 0f : GearMaxSpeeds[gearIdx - 1];
        float maxSpeed = GearMaxSpeeds[gearIdx];
        float speed = Mathf.Max(0f, PlanarSpeedMetersPerSecond);
        return Mathf.Clamp01(Mathf.InverseLerp(minSpeed, maxSpeed * 0.90f, speed));
    }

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
        _baseAngularDamping = body.angularDamping;
        // centro de masa a media altura (la moto con piloto lo tiene alto): da
        // transferencia de peso creible en frenadas y caballitos. El valor
        // anterior (0.08) dejaba la moto pegada al suelo como un juguete.
        body.centerOfMass = new Vector3(0f, 0.32f, -0.05f);
        // v3.1: la base del COM se captura DESPUES de asignar el valor afinado.
        // (Capturarlo antes tomaba el (0,0,0) serializado del prefab: el COM
        // caia a altura de rueda y la moto ya no se enderezaba sola.)
        _baseCenterOfMass = body.centerOfMass;
        if (visualRoot != null) _visualBaseRotation = visualRoot.localRotation;
        EnsureDriftSmoke();
        _initialized = true;
        _boostRemaining = boostCapacitySeconds;
        // Forzar top speeds en runtime para asegurar que ningun valor viejo serializado (ej. 40 m/s) bloquee las 6 marchas
        maximumSpeed = 72.22f; // 260 km/h en 6ª
        boostSpeedMultiplier = 1.155f; // 300 km/h con Boost
        aerodynamicDrag = 0.0010f;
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
            _boostHeld = false;
            _boostActive = false;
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
        UpdateBoost(Time.fixedDeltaTime);

        // v3.4: fix reversa — las fuerzas Acceleration NO despiertan cuerpos
        // dormidos: moto aparcada + S se ignoraba por completo. Cualquier
        // input del piloto despierta la fisica.
        if (body.IsSleeping() &&
            (Mathf.Abs(_throttleInput) > 0.001f || _brakeInput > 0.01f || Mathf.Abs(_steerInput) > 0.01f))
            body.WakeUp();

        // DEBUG v3.6: rastreo del estado de control en FixedUpdate.

        Vector3 averageGroundNormal = Vector3.zero;
        _frontGrounded = ApplySuspension(frontSuspensionPoint, frontWheelPivot, out Vector3 frontNormal);
        _rearGrounded = ApplySuspension(rearSuspensionPoint, rearWheelPivot, out Vector3 rearNormal);
        int groundedWheels = (_frontGrounded ? 1 : 0) + (_rearGrounded ? 1 : 0);
        
        // v3.6: detección de suelo para freno/dirección — sphere cast desde un punto
        // BAJO el COM (groundCheckDownOffset) con radio amplio. Usa WORLD DOWN
        // (Vector3.up) no bike-local-up: el suelo es horizontal.
        Vector3 groundCheckOrigin = body.worldCenterOfMass - Vector3.up * groundCheckDownOffset;
        _brakingGrounded = Physics.CheckSphere(groundCheckOrigin, groundCheckRadius + wheelRadius, groundLayers, QueryTriggerInteraction.Ignore);

        // en el aire se quita el damping lineal: conserva el impulso del salto
        body.linearDamping = groundedWheels > 0 ? _baseLinearDamping : 0f;
        // tras la expulsion por caballito, damping angular alto: la moto deja de
        // dar vueltas locas en el aire mientras dura el freno de crash (v3.1).
        body.angularDamping = _crashBrakeTime > 0f ? crashAngularDamping : _baseAngularDamping;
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
            _wheeliePowerFactor = 1f;
            _wheelieComShift = 0f;
            body.centerOfMass = _baseCenterOfMass;
        }

        if (_isWrecked)
        {
            // Moto accidentada en el suelo: arrastre lateral por chasis de metal/plastico
            Vector3 slideVel = Vector3.ProjectOnPlane(body.linearVelocity, averageGroundNormal);
            float slideSpeed = slideVel.magnitude;
            if (slideSpeed > 0.1f)
            {
                // Friccion de arrastre de chasis fuerte (frena en pocos metros)
                body.AddForce(-slideVel.normalized * 17f, ForceMode.Acceleration);
                // Par que hace girar la moto sobre su costado mientras derrapa
                body.AddTorque(Vector3.up * (_wreckSlideSign * 3f * Mathf.Clamp01(slideSpeed / 10f)), ForceMode.Acceleration);
            }
            else
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            return;
        }

        ApplyRollControl(forward, averageGroundNormal, groundedWheels);
        ApplyPitchControl(forward, right, averageGroundNormal, groundedWheels);
        ApplySteering(averageGroundNormal, groundedWheels);
        float forwardSpeed = Vector3.Dot(body.linearVelocity, forward);
        UpdateTransmission(Time.fixedDeltaTime, forwardSpeed);
        ApplyDriveForce(forward, right, averageGroundNormal, groundedWheels);
                // Inestabilidad aerodinamica a mas de 250 km/h (estirando con nitro hacia los 300 km/h)
        if (forwardSpeed > 69.5f && groundedWheels > 0)
        {
            float extremeIntensity = Mathf.InverseLerp(69.5f, 83.33f, forwardSpeed);
            float wobbleNoise = (Mathf.PerlinNoise(Time.time * 28f, 0f) * 2f - 1f) * extremeIntensity;
            body.AddTorque(averageGroundNormal * (wobbleNoise * 1.8f), ForceMode.Acceleration);
        }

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
        if (groundedWheels == 0 || _isWrecked) return;
        // Si no hay conductor y la moto se mueve, no tiene giroscopio magico: cae de lado
        if (_driver == null && body.linearVelocity.magnitude > 2.5f) return;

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
        // v3.2/v3.4/v3.5: acrobacias aereas — Shift en el aire dobla el morro.
        // Sin suelo no hay suspension ni caballito clasico: par de pitch puro.
        if (groundedWheels == 0)
        {
            // v3.5: usar el eje LOCAL right de la moto (body.rotation * Vector3.right)
            // en lugar del right horizontal calculado. El right horizontal es fijo
            // en mundo; al rotar la moto deja de ser el eje de pitch y a los 90°
            // intenta hacer roll, a 180° frena la vuelta (causa del 180° max).
            Vector3 localRight = body.rotation * Vector3.right;

            // v3.4: par directo. Sube = Shift; baja (picado para componer el
            // aterrizaje) = S. Cada lado empuja hasta su tasa maxima y ahi para:
            // soltar el input detiene el empuje y la inercia angular sigue sola.
            bool wantsUp = _wheelieInput > 0.05f;
            bool wantsDown = _brakeInput > 0.05f;
            if (wantsUp || wantsDown)
            {
                body.maxAngularVelocity = airMaxAngularVelocity;
                float airPitchRate = -Vector3.Dot(body.angularVelocity, localRight);
                float airTorque = 0f;
                if (wantsUp && airPitchRate < airPitchMaxRate)
                    airTorque = _wheelieInput * airPitchAcceleration;
                if (wantsDown && airPitchRate > -airPitchMaxRate)
                    airTorque -= _brakeInput * airPitchAcceleration;
                if (Mathf.Abs(airTorque) > 0.01f)
                    body.AddTorque(localRight * -airTorque, ForceMode.Acceleration);
            }
            return;
        }

        body.maxAngularVelocity = 7f; // el tope aereo alto no rige ya en el suelo
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float speed = Mathf.Abs(Vector3.Dot(planarVelocity, forward));

        // angulo del morro respecto del suelo (+ = levantado)
        float pitch = Mathf.Asin(Mathf.Clamp(
            Vector3.Dot(body.rotation * Vector3.forward, groundNormal), -1f, 1f)) * Mathf.Rad2Deg;

        // v3.1: retroceso suave del centro de masa durante el caballito.
        // El COM es espacio local del cuerpo: Vector3.back es la trasera.
        // Estabiliza levantando menos el torque de pitch; entra y sale progresivo.
        float comShiftTarget = Mathf.InverseLerp(wheelieComShiftPitch, wheelieComShiftPitch + 15f, Mathf.Max(0f, pitch)) *
                               wheelieComBackShift;
        _wheelieComShift = Mathf.MoveTowards(_wheelieComShift, comShiftTarget, 2f * Time.fixedDeltaTime);
        body.centerOfMass = _baseCenterOfMass + Vector3.back * _wheelieComShift;

        // v3.1: al filo del caballito el motor baja potencia suavemente
        // (no de golpe), sensacion de "estoy al limite" antes de la expulsion.
        _wheeliePowerFactor = Mathf.Lerp(1f, wheeliePowerDipFloor,
            Mathf.InverseLerp(wheeliePowerDipPitch, wheelieFallAngle, pitch));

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
            TriggerCrash("Caballito pasado del punto de equilibrio");
        }
        else if (_wheelieCrashed && pitch < 20f && !_isWrecked)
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
            // dos frenos: el derrape gira mas y entra mas brusco
            driftRate *= Mathf.Lerp(1f, combinedBrakeYawBoost, CombinedBrakeDrift());
            rate = Mathf.Max(rate, driftRate * throttleBlend * _handbrakeInput);
        }
        return rate;
    }

    // 0 = solo freno trasero; 1 = espacio + S a fondo. Es el mando que cierra
    // el derrape: sube el giro y la alineacion de la velocidad a la vez.
    private float CombinedBrakeDrift()
    {
        if (!combinedBrakeDriftEnabled) return 0f;
        float brake = Mathf.Clamp01((_brakeInput - 0.1f) / 0.9f);
        return brake * _handbrakeInput;
    }
    // inclinacion de curva: pedir mas giro del que sostiene la tumba vuelca la
    // moto. Se usa tambien para calcular la inclinacion (van de la mano).
    private float NominalYawRate(float speed)
    {
        float normalizedSpeed = Mathf.Clamp01(speed / maximumSpeed);
        return Mathf.Lerp(lowSpeedYawRate, highSpeedYawRate, normalizedSpeed);
    }

    // v3.1: respuesta del manillar dependiente de la velocidad. Menos de
    // 15 km/h -> suave (5.0), 15..60 -> progresiva, mas de 60 -> firme
    // (steeringResponse del prefab, 7). Evita el nerviosismo del gamepad
    // parado sin sacrificar precision a alta velocidad.
    private float SteeringResponseFor(float speed)
    {
        float kmh = speed * 3.6f;
        if (kmh < 15f) return steeringResponseLow;
        if (kmh < 60f) return Mathf.Lerp(steeringResponseLow, steeringResponseMid, Mathf.InverseLerp(15f, 60f, kmh));
        return Mathf.Lerp(steeringResponseMid, steeringResponse, Mathf.InverseLerp(60f, 110f, kmh));
    }

    private void ApplySteering(Vector3 groundNormal, int groundedWheels)
    {
        // v3.6: si hay contacto de frenada (sphere cast), permitimos girar aunque
        // los raycasts de suspension fallen (rampas pronunciadas).
        if (groundedWheels == 0 && !_brakingGrounded) return;
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        float directionSign = forwardSpeed < -0.2f ? -1f : 1f;
        float desiredYawRate = DesiredYawRate(Mathf.Abs(forwardSpeed));
        // Giro agil: responde inmediatamente desde parado o baja velocidad si hay aceleracion o giro.
        float lowSpeed = Mathf.InverseLerp(0.05f, 0.8f, Mathf.Abs(forwardSpeed));
        if (Mathf.Abs(_throttleInput) > 0.05f && Mathf.Abs(_steerInput) > 0.05f)
            lowSpeed = Mathf.Max(lowSpeed, 0.5f);
        if (_brakeInput > 0.5f)
            lowSpeed = Mathf.Max(lowSpeed, 0.4f);
        float targetYawRate = _steerInput * desiredYawRate * directionSign * lowSpeed;
        // Pequeno fraude anti-vuelco: mientras el cuerpo esta profusamente
        // inclinado la orientacion (yaw) pierde autoridad y gana el
        // recobro de ApplyRollControl, evitando girar boca abajo.
        float uprightness = Vector3.Dot(body.rotation * Vector3.up, groundNormal);
        float yawAuthority = uprightness < 0.3f ? 0.25f : 1f;
        // en caballito la rueda delantera no esta apoyada, asi que casi no hay
        // que direccionar: el tope se subio a 0.43 en v3.1 porque 0.35 se
        // sentia bloqueado y no dejaba corregir.
        if (!_frontGrounded) yawAuthority *= wheelieSteeringAuthority;
        float currentYawRate = Vector3.Dot(body.angularVelocity, groundNormal);
        if (_handbrakeInput > 0.01f)
        {
            float yawAcceleration = Mathf.Clamp((targetYawRate - currentYawRate) * SteeringResponseFor(Mathf.Abs(forwardSpeed)) * yawAuthority, -8f, 8f);
            // v3.1: ruido de derrape (Perlin de baja frecuencia): pasado ~38 de
            // slip el derrape deja de ser 100% predecible y mecanico. Suave.
            Vector3 driftNoiseVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
            Vector3 driftNoiseForward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, groundNormal).normalized;
            float driftNoiseSlip = driftNoiseVelocity.sqrMagnitude > 0.25f
                ? Vector3.Angle(driftNoiseVelocity.normalized, driftNoiseForward)
                : 0f;
            if (driftNoiseSlip > driftNoiseSlipThreshold)
            {
                float noiseAmount = Mathf.InverseLerp(driftNoiseSlipThreshold, driftMaxSlip, driftNoiseSlip);
                float noise = Mathf.PerlinNoise(Time.time * driftNoiseFrequency, 17.31f) * 2f - 1f;
                body.AddTorque(groundNormal * (noise * driftNoiseStrength * noiseAmount * _handbrakeInput), ForceMode.Acceleration);
            }
            // con el freno trasero apretado la cola se abre y la moto derrapa
            yawAcceleration += _handbrakeInput * _steerInput * driftYawBoost * lowSpeed;
            body.AddTorque(groundNormal * yawAcceleration, ForceMode.Acceleration);
        }
        else
        {
            // Giro normal: servo directo sobre la velocidad de giro.
            // v3.6: servo mas rapido (antes 9-14) para respuesta de moto agil.
            float servoRate = Mathf.Lerp(18f, 28f, Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maximumSpeed));
            float maxDelta = servoRate * Time.fixedDeltaTime * yawAuthority;
            float newYawRate = Mathf.MoveTowards(currentYawRate, targetYawRate, maxDelta);
            body.angularVelocity += groundNormal * (newYawRate - currentYawRate);
        }
    }

    private void UpdateTransmission(float dt, float forwardSpeed)
    {
        if (_shiftTimer > 0f)
            _shiftTimer -= dt;

        // Si estamos acelerando hacia atras o ya tenemos velocidad de retroceso: Reversa
        if ((_throttleInput < -0.05f && forwardSpeed < 0.5f) || forwardSpeed < -0.3f)
        {
            _currentGear = -1; // Reversa
            float revRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / reverseSpeed);
            _engineRPM = Mathf.Lerp(idleRPM, maxRPM * 0.7f, revRatio);
            return;
        }

        // Si aceleramos hacia adelante desde parado/retroceso bajo: Marcha 1 inmediata
        if (_throttleInput > 0.05f && forwardSpeed > -0.5f && _currentGear <= 1)
        {
            _currentGear = 1;
        }
        else if (Mathf.Abs(forwardSpeed) < 0.2f && Mathf.Abs(_throttleInput) < 0.05f)
        {
            _currentGear = 1;
            _engineRPM = idleRPM;
            return;
        }

        float absSpeed = Mathf.Max(0f, forwardSpeed);

        if (automaticTransmission && _shiftTimer <= 0f)
        {
            // Up-shift automatico y progresivo de 1ª a 6ª
            if (_currentGear < 6 && absSpeed > GearMaxSpeeds[_currentGear - 1] * 0.88f && _throttleInput > 0.1f)
            {
                _currentGear++;
                _shiftTimer = shiftDipDuration;
            }
            // Down-shift cuando la velocidad decae
            else if (_currentGear > 1 && absSpeed < GearMaxSpeeds[_currentGear - 2] * 0.70f)
            {
                _currentGear--;
                _shiftTimer = shiftDipDuration * 0.65f;
            }
        }

        // Calculo de RPM segun la marcha actual y velocidad
        int gearIdx = Mathf.Clamp(_currentGear - 1, 0, 5);
        float minGearSpeed = gearIdx == 0 ? 0f : GearMaxSpeeds[gearIdx - 1] * 0.70f;
        float maxGearSpeed = GearMaxSpeeds[gearIdx];
        float gearSpeedRatio = Mathf.InverseLerp(minGearSpeed, maxGearSpeed, absSpeed);
        
        float targetRPM = Mathf.Lerp(idleRPM + 2500f, maxRPM, gearSpeedRatio);
        if (_throttleInput < 0.05f)
            targetRPM = Mathf.Lerp(idleRPM, targetRPM, 0.35f);
        _engineRPM = Mathf.MoveTowards(_engineRPM, targetRPM, 14000f * dt);
    }

    private void ApplyDriveForce(Vector3 forward, Vector3 right, Vector3 groundNormal, int groundedWheels)
    {
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float forwardSpeed = Vector3.Dot(planarVelocity, forward);
        float driveLimit = _throttleInput < 0f ? reverseSpeed
            : _boostActive ? maximumSpeed * boostSpeedMultiplier : maximumSpeed;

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

        bool isReversing = _throttleInput < -0.001f;
        bool canDrive = groundedWheels > 0 || isReversing;
        
        // Multiplicador de marcha y corte por cambio (shift dip)
        bool isShifting = _shiftTimer > 0f && !isReversing;
        int gearIndex = Mathf.Clamp(_currentGear - 1, 0, 5);
        float gearTorque = isReversing ? 1.0f : GearTorqueMultipliers[gearIndex];

        // Durante el cambio de marcha: corte de inyeccion y sutil tiron de retencion
        if (isShifting && groundedWheels > 0 && planarVelocity.magnitude > 2f)
        {
            body.AddForce(-forward * shiftDipDeceleration, ForceMode.Acceleration);
        }

        if (_crashBrakeTime <= 0f && Mathf.Abs(_throttleInput) > 0.001f && Mathf.Abs(forwardSpeed) < driveLimit && canDrive && !isShifting)
        {
            float availableGrip = groundedWheels > 0 ? 1f : (isReversing ? 0.6f : 0.2f);
            float driftDrive = Mathf.Lerp(1f, driftThrottleShare, _handbrakeInput);
            if (_handbrakeInput > 0.01f)
            {
                float speedBlend = Mathf.InverseLerp(15f, 30f, planarVelocity.magnitude);
                driftDrive = Mathf.Lerp(driftDrive,
                    driftThrottleShare + driftHighSpeedDriveBonus, speedBlend * _handbrakeInput);
            }
            float effectiveAcceleration = (acceleration * gearTorque) + (_boostActive ? boostExtraAcceleration : 0f);
            Vector3 drive = forward * (_throttleInput * effectiveAcceleration * availableGrip * driftDrive * _wheeliePowerFactor);
            if (!isReversing && _rearGrounded) body.AddForceAtPosition(drive, rearContact, ForceMode.Acceleration);
            else body.AddForce(drive, ForceMode.Acceleration);
        }

        // en el aire no hay rueda que frene: apretar S solo frena con contacto
        // de suelo (sphere cast dedicado v3.6: world-down, radio amplio).
        // Fallback: si el sensor falla pero hay input de freno, frena al 40%.
        bool canBrake = _brakingGrounded || _brakeInput > 0f;
        if (canBrake && _brakeInput > 0f && planarVelocity.sqrMagnitude > 0.01f)
        {
            float deceleration = Mathf.Lerp(brakeDeceleration, hardBrakeDeceleration, _brakeInput);
            if (!_brakingGrounded) deceleration *= 0.4f; // sensor falla: freno reducido
            // con los dos frenos el derrape tiene que pivotar, no clavarse: se
            // suaviza el freno de servicio para que el giro se vea.
            deceleration *= Mathf.Lerp(1f, combinedBrakeDecelerationScale, CombinedBrakeDrift());
            body.AddForce(-planarVelocity.normalized * deceleration, ForceMode.Acceleration);
        }

        // freno trasero (espacio): frena, pero no clava la moto en seco
        if (_handbrakeInput > 0.001f && _brakingGrounded)
        {
            float brakeSign = forwardSpeed < 0f ? -1f : 1f;
            Vector3 rearDrag = -forward * (brakeSign * handbrakeDeceleration * _handbrakeInput);
            if (_rearGrounded) body.AddForceAtPosition(rearDrag, rearContact, ForceMode.Acceleration);
            else body.AddForce(rearDrag, ForceMode.Acceleration);
        }

        // v3.1: micro-freno de motor al soltar el gas de golpe a alta velocidad
        // (sensacion de cortar inyeccion); suave, no afecta al arcade.
        if (_previousThrottleInput > 0.3f && _throttleInput < 0.05f && planarVelocity.magnitude > 15f)
            _engineBrakeTimer = engineBrakeDuration;
        if (_throttleInput > 0.25f) _engineBrakeTimer = 0f;
        if (_engineBrakeTimer > 0f)
        {
            _engineBrakeTimer = Mathf.Max(0f, _engineBrakeTimer - Time.fixedDeltaTime);
            body.AddForce(-planarVelocity.normalized * engineBrakeStrength, ForceMode.Acceleration);
        }
        _previousThrottleInput = _throttleInput;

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
                // dos frenos: la trazada se cierra (la velocidad sigue al rumbo
                // mas rapido) sin perder el angulo agresivo del derrape
                alignRate *= Mathf.Lerp(1f, combinedBrakeAlignBoost, CombinedBrakeDrift());
                float overSlip = Mathf.Max(0f, slipRad * Mathf.Rad2Deg - driftMaxSlip);
                alignRate *= 1f + 3f * overSlip / Mathf.Max(1f, driftMaxSlip);
                float stepRad = slipRad * alignRate * Time.fixedDeltaTime * _handbrakeInput;
                Vector3 newDir = Vector3.RotateTowards(planarVelocity / speed, forward, stepRad, 0f);
                Vector3 vertical = Vector3.Project(body.linearVelocity, groundNormal);
                body.linearVelocity = newDir * speed + vertical;
                // agarre lateral residual minimo: casi hielo, solo evita que el
                // cuerpo quede girando sin traslacion (frena muy poco la deriva)
                body.AddForce(-right * lateralSpeed * (lateralGrip * driftResidualGripShare), ForceMode.Acceleration);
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
        float absoluteTopSpeed = maximumSpeed * boostSpeedMultiplier; // 300 km/h (83.33 m/s)

        // Tope fisico absoluto de seguridad (300 km/h con nitro). Sin nitro, la resistencia aerodinamica
        // frena suave y organicamente la moto hasta estabilizarla en 200 km/h sin cortes bruscos.
        if (currentForwardSpeed > absoluteTopSpeed)
        {
            body.linearVelocity -= forward * (currentForwardSpeed - absoluteTopSpeed);
        }
        else if (currentForwardSpeed < -reverseSpeed)
        {
            body.linearVelocity -= forward * (currentForwardSpeed - (-reverseSpeed));
        }
    }

    // v3.3: nitro. Gasta tanque solo con piloto; apagado, tras el delay de
    // recarga, vuelve a llenarse poco a poco.
    private void UpdateBoost(float dt)
    {
        if (_boostHeld && _driver != null && _boostRemaining > 0f)
        {
            _boostActive = true;
            _boostRemaining = Mathf.Max(0f, _boostRemaining - dt);
            _boostRechargeTimer = boostRechargeDelay;
        }
        else
        {
            _boostActive = false;
            if (_boostRechargeTimer > 0f)
                _boostRechargeTimer = Mathf.Max(0f, _boostRechargeTimer - dt);
            else
                _boostRemaining = Mathf.Min(boostCapacitySeconds, _boostRemaining + boostRechargePerSecond * dt);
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
            // v3.1: el humo crece con la velocidad (a mas de ~90-100 km/h
            // llega hasta x2.1) para leerse a distancia.
            float highSpeedGrow = Mathf.Lerp(1f, driftSmokeHighSpeedSize, Mathf.InverseLerp(25f, 28f, speed));
            emit.startSize = smokeSize * highSpeedGrow * UnityEngine.Random.Range(0.7f, 1.3f);
            // v3.1: el color se oscurece con el slip y el freno trasero:
            // derrape suave = gris claro; derrape agresivo frenando = casi negro.
            float darken = Mathf.Clamp01(slide * 0.75f + _handbrakeInput * 0.35f);
            Color color = Color.Lerp(smokeColor, driftSmokeDarkColor, darken);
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
            float rt = gamepad.rightTrigger.ReadValue();
            if (rt > 0.15f) y = Mathf.Max(y, rt);
        }

        _steerInput = Mathf.Clamp(x, -1f, 1f);
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);

        // Transicion automatica y fluida entre Marcha Adelante y Reversa (sin soltar tecla)
        if (forwardSpeed >= 0.5f)
        {
            if (y < -0.05f)
            {
                _throttleInput = 0f;
                _brakeInput = Mathf.Clamp01(-y);
            }
            else
            {
                _throttleInput = Mathf.Clamp01(y);
                _brakeInput = 0f;
            }
        }
        else if (forwardSpeed <= -0.5f)
        {
            if (y > 0.05f)
            {
                _throttleInput = 0f;
                _brakeInput = Mathf.Clamp01(y);
            }
            else
            {
                _throttleInput = Mathf.Clamp(y, -1f, 0f);
                _brakeInput = 0f;
            }
        }
        else
        {
            // Zona casi detenida (entre -0.5 y 0.5 m/s): responde inmediatamente en la direccion solicitada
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

        // v3.3: Boost de nitro - F (teclado) / LB (mando).
        _boostHeld = (keyboard != null && keyboard.fKey.isPressed) ||
                     (gamepad != null && gamepad.leftShoulder.isPressed);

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

        if (_isWrecked)
        {
            _isWrecked = false;
            // Levantar la moto derecha
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            transform.position += Vector3.up * 0.35f;
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
        _wheelieCrashed = false;
        _wheelieHoldTime = 0f;
        _crashBrakeTime = 0f;
        _statusMessage = "Conduccion: WASD mover, Shift caballito, Espacio derrape, F boost, E bajar.";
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

    public void TriggerCrash(string reason)
    {
        if (_isWrecked) return;
        _isWrecked = true;
        _crashBrakeTime = crashBrakeDuration;

        // Determinar lado de caida: hacia donde ya este ligeramente inclinada
        float currentRoll = Vector3.Dot(body.rotation * Vector3.right, Vector3.up);
        _wreckSlideSign = Mathf.Abs(currentRoll) > 0.05f ? Mathf.Sign(currentRoll) : (UnityEngine.Random.value > 0.5f ? 1f : -1f);

        if (_driver != null)
        {
            GameObject oldDriver = _driver;
            Vector3 ejectVelocity = body.linearVelocity * 0.8f + Vector3.up * 4.5f + (body.rotation * Vector3.right * _wreckSlideSign * 2.5f);
            ForceReleaseDriver(reason);
            ShowMessage("¡Accidente! Saliste despedido de la motocicleta.");

            Rigidbody driverRb = oldDriver.GetComponent<Rigidbody>();
            if (driverRb != null) driverRb.linearVelocity = ejectVelocity;
        }

        // Impulso de caida: volcar la moto hacia un costado para que derrape de lado
        Vector3 localFwd = body.rotation * Vector3.forward;
        body.AddTorque(localFwd * (_wreckSlideSign * 18f) + Vector3.up * (_wreckSlideSign * 6f), ForceMode.VelocityChange);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!_initialized || _isWrecked) return;
        // Impacto violento a mas de ~48 km/h (13.5 m/s) expulsa al piloto y tumba la moto
        if (collision.relativeVelocity.magnitude > 13.5f && _driver != null)
        {
            TriggerCrash("Impacto violento contra obstaculo");
        }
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
        EnsureHudStyles();

        if (_driver != null)
        {
            // Prompt para bajar (grande y nitido)
            DrawBanner(new Rect(Screen.width * 0.5f - 220f, Screen.height - 78f, 440f, 48f),
                       "[ E ] Bajar de la motocicleta", _hudPromptStyle, new Color(0.08f, 0.12f, 0.18f, 0.90f), new Color(0.35f, 0.7f, 1f, 0.85f));
            DrawSpeedometer();
        }
        else if (_candidate != null && (transform.position - _candidate.position).sqrMagnitude <= interactionRange * interactionRange)
        {
            // Prompt grande y claro para subir a la moto
            string enterText = _isWrecked ? "[ E ] Levantar y Subir a la Moto" : "[ E ] Subir a la Motocicleta";
            Color borderColor = _isWrecked ? new Color(1f, 0.55f, 0.2f, 0.95f) : new Color(0.25f, 0.80f, 1f, 0.95f);
            DrawBanner(new Rect(Screen.width * 0.5f - 240f, Screen.height - 82f, 480f, 52f),
                       enterText, _hudPromptStyle, new Color(0.05f, 0.08f, 0.14f, 0.92f), borderColor);
        }

        // Mensajes de estado (tutorial, avisos, etc.)
        if (!string.IsNullOrEmpty(_statusMessage) && Time.time < _messageUntil)
        {
            DrawBanner(new Rect(Screen.width * 0.5f - 320f, Screen.height - 144f, 640f, 48f),
                       _statusMessage, _hudStatusStyle, new Color(0.04f, 0.06f, 0.10f, 0.92f), new Color(1f, 0.82f, 0.3f, 0.85f));
        }
    }

    private void EnsureHudStyles()
    {
        if (_speedNumberStyle != null) return;
        Font hudFont = LoadHudFont();

        // Numeros de velocidad EXTRA GRANDES para máxima legibilidad
        _speedNumberStyle = new GUIStyle();
        _speedNumberStyle.font = hudFont;
        _speedNumberStyle.fontSize = 74;
        _speedNumberStyle.fontStyle = FontStyle.Bold;
        _speedNumberStyle.alignment = TextAnchor.UpperRight;
        _speedNumberStyle.normal.textColor = Color.white;

        _speedUnitStyle = new GUIStyle();
        _speedUnitStyle.font = hudFont;
        _speedUnitStyle.fontSize = 20;
        _speedUnitStyle.fontStyle = FontStyle.Bold;
        _speedUnitStyle.alignment = TextAnchor.UpperRight;
        _speedUnitStyle.normal.textColor = new Color(0.82f, 0.90f, 1.0f);

        _hudPromptStyle = new GUIStyle();
        _hudPromptStyle.font = hudFont;
        _hudPromptStyle.fontSize = 24;
        _hudPromptStyle.fontStyle = FontStyle.Bold;
        _hudPromptStyle.alignment = TextAnchor.MiddleCenter;
        _hudPromptStyle.normal.textColor = Color.white;

        _hudStatusStyle = new GUIStyle();
        _hudStatusStyle.font = hudFont;
        _hudStatusStyle.fontSize = 20;
        _hudStatusStyle.fontStyle = FontStyle.Bold;
        _hudStatusStyle.alignment = TextAnchor.MiddleCenter;
        _hudStatusStyle.normal.textColor = new Color(1f, 0.95f, 0.85f);

        _gearBadgeStyle = new GUIStyle();
        _gearBadgeStyle.font = hudFont;
        _gearBadgeStyle.fontSize = 32;
        _gearBadgeStyle.fontStyle = FontStyle.Bold;
        _gearBadgeStyle.alignment = TextAnchor.MiddleCenter;
        _gearBadgeStyle.normal.textColor = Color.white;

        _barLabelStyle = new GUIStyle();
        _barLabelStyle.font = hudFont;
        _barLabelStyle.fontSize = 12;
        _barLabelStyle.fontStyle = FontStyle.Bold;
        _barLabelStyle.alignment = TextAnchor.MiddleLeft;
        _barLabelStyle.normal.textColor = new Color(0.88f, 0.92f, 1.0f);
    }

    private static void DrawBanner(Rect rect, string text, GUIStyle style, Color bgColor, Color borderColor)
    {
        Color prev = GUI.color;
        // Fondo
        GUI.color = bgColor;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        // Borde superior e inferior resaltados
        GUI.color = borderColor;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height - 2f, rect.width, 2f), Texture2D.whiteTexture);

        // Texto con sombra para maximo contraste
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUI.Label(rect, text, style);
        GUI.color = prev;
    }

    // velocimetro real: numero grande + barra de velocidad. Se dibuja solo
    // mientras el jugador conduce.
    private void DrawSpeedometer()
    {
        EnsureHudStyles();

        float kmh = PlanarSpeedKilometersPerHour;
        float fraction = Mathf.Clamp01(kmh / (maximumSpeed * boostSpeedMultiplier * 3.6f));
        float boostFraction = boostCapacitySeconds > 0f
            ? Mathf.Clamp01(_boostRemaining / boostCapacitySeconds)
            : 0f;
        float shiftProgress = GetShiftProgress();

        // Panel grande y claro (310 x 180 px)
        const float width = 310f;
        const float height = 180f;
        Rect panel = new Rect(Screen.width - width - 26f, Screen.height - height - 24f, width, height);
        Color previous = GUI.color;

        // Fondo del panel con marco neon sutil
        GUI.color = new Color(0.04f, 0.06f, 0.10f, 0.90f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = new Color(0.25f, 0.60f, 1f, 0.55f);
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 2f, panel.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(panel.x, panel.y + panel.height - 2f, panel.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(panel.x + panel.width - 2f, panel.y, 2f, panel.height), Texture2D.whiteTexture);
        GUI.color = previous;

        // Indicador de Marcha Grande (Badge de 54x54 px)
        string gearLabel = _currentGear == -1 ? "R" : _currentGear == 0 ? "N" : _currentGear.ToString();
        Rect gearRect = new Rect(panel.x + 16f, panel.y + 14f, 54f, 54f);
        Color gearBgColor = _currentGear == -1 
            ? new Color(0.95f, 0.20f, 0.20f, 0.75f) 
            : (_boostActive ? new Color(0.85f, 0.35f, 1f, 0.80f) : new Color(0.18f, 0.55f, 0.95f, 0.65f));
        GUI.color = gearBgColor;
        GUI.DrawTexture(gearRect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(gearRect.x, gearRect.y, gearRect.width, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(gearRect.x, gearRect.y + gearRect.height - 2f, gearRect.width, 2f), Texture2D.whiteTexture);

        // Texto de marcha con sombra
        GUI.color = new Color(0f, 0f, 0f, 0.9f);
        GUI.Label(new Rect(gearRect.x + 2f, gearRect.y + 2f, gearRect.width, gearRect.height), gearLabel, _gearBadgeStyle);
        GUI.color = Color.white;
        GUI.contentColor = Color.white;
        GUI.Label(gearRect, gearLabel, _gearBadgeStyle);

        // Numero de velocidad (km/h) GRANDE (74pt) con sombra
        Rect speedNumRect = new Rect(panel.x + 76f, panel.y + 4f, panel.width - 92f, 76f);
        GUI.color = new Color(0f, 0f, 0f, 0.98f);
        GUI.Label(new Rect(speedNumRect.x + 3f, speedNumRect.y + 3f, speedNumRect.width, speedNumRect.height), kmh.ToString("0"), _speedNumberStyle);
        GUI.color = Color.white;
        GUI.Label(speedNumRect, kmh.ToString("0"), _speedNumberStyle);

        Rect unitRect = new Rect(panel.x + 76f, panel.y + 68f, panel.width - 92f, 26f);
        GUI.color = new Color(0f, 0f, 0f, 0.95f);
        GUI.Label(new Rect(unitRect.x + 1f, unitRect.y + 1f, unitRect.width, unitRect.height), "KM/H", _speedUnitStyle);
        GUI.color = Color.white;
        GUI.Label(unitRect, "KM/H", _speedUnitStyle);

        // 1. Barra de Progreso de Marcha / RPM (CAMBIO)
        float bar1Y = panel.y + 98f;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 16f, bar1Y - 2f, 65f, 18f), "CAMBIO", _barLabelStyle);
        Rect shiftBackground = new Rect(panel.x + 80f, bar1Y + 2f, panel.width - 96f, 10f);
        GUI.color = new Color(0.2f, 0.2f, 0.2f, 0.5f);
        GUI.DrawTexture(shiftBackground, Texture2D.whiteTexture);
        Rect shiftBar = new Rect(shiftBackground.x, shiftBackground.y, shiftBackground.width * shiftProgress, 10f);
        // De amarillo a rojo brillante al acercarse al cambio de marcha
        GUI.color = Color.Lerp(new Color(0.2f, 0.85f, 1f), new Color(1f, 0.35f, 0.15f), shiftProgress);
        GUI.DrawTexture(shiftBar, Texture2D.whiteTexture);

        // 2. Barra de Boost (NITRO)
        float bar2Y = panel.y + 122f;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 16f, bar2Y - 2f, 65f, 18f), "NITRO", _barLabelStyle);
        Rect boostBackground = new Rect(panel.x + 80f, bar2Y + 2f, panel.width - 96f, 10f);
        GUI.color = new Color(0.2f, 0.3f, 0.5f, 0.45f);
        GUI.DrawTexture(boostBackground, Texture2D.whiteTexture);
        Rect boostBar = new Rect(boostBackground.x, boostBackground.y, boostBackground.width * boostFraction, 10f);
        GUI.color = Color.Lerp(new Color(0.3f, 0.85f, 1f), new Color(0.95f, 0.45f, 1f), boostFraction);
        GUI.DrawTexture(boostBar, Texture2D.whiteTexture);

        // 3. Barra de Velocidad (VEL)
        float bar3Y = panel.y + 146f;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 16f, bar3Y - 2f, 65f, 18f), "VEL", _barLabelStyle);
        Rect velBackground = new Rect(panel.x + 80f, bar3Y + 2f, panel.width - 96f, 10f);
        GUI.color = new Color(0.2f, 0.2f, 0.2f, 0.5f);
        GUI.DrawTexture(velBackground, Texture2D.whiteTexture);
        Rect velBar = new Rect(velBackground.x, velBackground.y, velBackground.width * fraction, 10f);
        GUI.color = Color.Lerp(new Color(0.35f, 0.95f, 0.65f), new Color(1f, 0.35f, 0.2f), fraction);
        GUI.DrawTexture(velBar, Texture2D.whiteTexture);

        GUI.color = previous;
        GUI.contentColor = Color.white;
    }

    private static Font LoadHudFont()
    {
        string[] candidates = { "LegacyRuntime.ttf", "Arial.ttf" };
        foreach (string candidate in candidates)
        {
            try
            {
                Font builtin = Resources.GetBuiltinResource<Font>(candidate);
                if (builtin != null) return builtin;
            }
            catch
            {
                // siguiente candidato
            }
        }

        try { return Font.CreateDynamicFontFromOSFont("Arial", 44); }
        catch { return null; }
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
        maximumLeanAngle = Mathf.Clamp(maximumLeanAngle, 0f, 60f);
        maximumWheelieAngle = Mathf.Clamp(maximumWheelieAngle, 0f, 60f);
        leanStartSpeed = Mathf.Max(0f, leanStartSpeed);
        leanFullSpeed = Mathf.Max(leanStartSpeed + 0.1f, leanFullSpeed);
        leanResponse = Mathf.Max(0.1f, leanResponse);
        autoWheelieEndSpeed = Mathf.Max(0.1f, autoWheelieEndSpeed);
        driftMaxSlip = Mathf.Max(1f, driftMaxSlip);
        handbrakeAttack = Mathf.Max(0.1f, handbrakeAttack);
        combinedBrakeYawBoost = Mathf.Clamp(combinedBrakeYawBoost, 1f, 3f);
        combinedBrakeAlignBoost = Mathf.Clamp(combinedBrakeAlignBoost, 1f, 3f);
        combinedBrakeDecelerationScale = Mathf.Clamp(combinedBrakeDecelerationScale, 0.1f, 1f);
        smokeRate = Mathf.Max(0f, smokeRate);
        smokeLifetime = Mathf.Max(0.1f, smokeLifetime);
        smokeSize = Mathf.Max(0.01f, smokeSize);
    }
}
