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
    [SerializeField, Min(0f)] private float uprightStrength = 13f;
    [SerializeField, Min(0f)] private float uprightDamping = 4.5f;
    [SerializeField, Min(0f)] private float maximumUprightAcceleration = 24f;
    [SerializeField, Min(0f)] private float lateralGrip = 6f;

    [Header("Driving")]
    [SerializeField, Min(1f)] private float maximumSpeed = 22f;
    [SerializeField, Min(0f)] private float reverseSpeed = 3f;
    [SerializeField, Min(0f)] private float acceleration = 7f;
    [SerializeField, Min(0f)] private float brakeDeceleration = 9f;
    [SerializeField, Min(0f)] private float hardBrakeDeceleration = 15f;
    [SerializeField, Min(0f)] private float rollingResistance = 0.35f;
    [SerializeField, Min(0f)] private float aerodynamicDrag = 0.006f;
    [SerializeField, Min(0f)] private float steeringResponse = 7f;
    [SerializeField, Min(0f)] private float lowSpeedYawRate = 1.45f;
    [SerializeField, Min(0f)] private float highSpeedYawRate = 0.48f;
    [SerializeField, Range(0f, 45f)] private float maximumVisualSteerAngle = 24f;
    [SerializeField, Range(0f, 15f)] private float maximumLeanAngle = 10f;
    [SerializeField, Min(0f)] private float leanStartSpeed = 3f;
    [SerializeField, Min(0.1f)] private float leanFullSpeed = 14f;
    [SerializeField, Min(0.1f)] private float leanResponse = 5f;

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
    private float _leanAngle;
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
    public bool IsGrounded { get { return _frontGrounded || _rearGrounded; } }
    public float InteractionRange { get { return interactionRange; } }

    // distancia del origen del conductor bajo el ancla del asiento, en metros reales
    [SerializeField] private float seatDropWorld = 0.9f;
    public event Action<MotorcycleVehicleController, GameObject> DriverEntered;
    public event Action<MotorcycleVehicleController, GameObject> DriverExited;

    public bool SetControlInput(float throttle, float brake, float steer)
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
        return true;
    }

    public void ClearControlInputOverride()
    {
        _hasExternalControlOverride = false;
        _throttleInput = 0f;
        _brakeInput = 0f;
        _steerInput = 0f;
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
        body.centerOfMass = new Vector3(0f, 0.08f, -0.05f);
        if (visualRoot != null) _visualBaseRotation = visualRoot.localRotation;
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

        Vector3 averageGroundNormal = Vector3.zero;
        _frontGrounded = ApplySuspension(frontSuspensionPoint, frontWheelPivot, out Vector3 frontNormal);
        _rearGrounded = ApplySuspension(rearSuspensionPoint, rearWheelPivot, out Vector3 rearNormal);
        int groundedWheels = (_frontGrounded ? 1 : 0) + (_rearGrounded ? 1 : 0);
        if (_frontGrounded) averageGroundNormal += frontNormal;
        if (_rearGrounded) averageGroundNormal += rearNormal;
        if (averageGroundNormal.sqrMagnitude < 0.001f) averageGroundNormal = Vector3.up;
        else averageGroundNormal.Normalize();

        ApplyUprightAssist(averageGroundNormal, groundedWheels);
        ApplySteering(averageGroundNormal, groundedWheels);
        ApplyDriveForce(groundedWheels);
        UpdateWheelVisuals();
        UpdateVisualLean();
    }

    private bool ApplySuspension(Transform mount, Transform wheelPivot, out Vector3 groundNormal)
    {
        float compression = -suspensionDroop;
        groundNormal = Vector3.up;
        if (mount == null || wheelPivot == null) return false;

        Vector3 up = body.rotation * Vector3.up;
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

    private void ApplyUprightAssist(Vector3 groundNormal, int groundedWheels)
    {
        if (groundedWheels == 0) return;
        if (groundNormal.sqrMagnitude < 0.001f) groundNormal = Vector3.up;
        else groundNormal.Normalize();

        Vector3 projectedForward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, groundNormal);
        if (projectedForward.sqrMagnitude < 0.001f) return;
        projectedForward.Normalize();

        // Roll objetivo: la moto "se inclina" hacia la curva dentro de un tope en
        // lugar de caer hacia el lado. Sigue la misma convencion de signo que el
        // lean visual (-steer), asi fisica y cosmetica coinciden.
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, groundNormal);
        float speed = Mathf.Abs(Vector3.Dot(planarVelocity, projectedForward));
        float rollFactor = Mathf.Clamp01(speed / Mathf.Max(0.1f, leanFullSpeed));
        float rollTarget = -_steerInput * maximumLeanAngle * rollFactor * 1.6f;
        rollTarget = Mathf.Clamp(rollTarget, -maximumLeanAngle * 3f, maximumLeanAngle * 3f);
        Vector3 targetUp = Quaternion.AngleAxis(rollTarget, projectedForward) * groundNormal;

        Quaternion desired = Quaternion.LookRotation(projectedForward, targetUp);
        Quaternion difference = desired * Quaternion.Inverse(body.rotation);
        difference.ToAngleAxis(out float angle, out Vector3 axis);

        if (angle > 180f)
        {
            angle = 360f - angle;
            axis = -axis;
        }

        // Estado "volcada" (mas de ~50 grados del eje vertical): refuerzo de
        // recuperacion. Sin esto la moto queda arrastrada de costado.
        bool fallen = angle > 50f;
        float strength = uprightStrength * (fallen ? 3f : 1f);
        float authority = maximumUprightAcceleration * (fallen ? 2.5f : 1f);

        Vector3 tiltAngularVelocity = Vector3.ProjectOnPlane(body.angularVelocity, groundNormal);
        Vector3 tiltAxis = Vector3.ProjectOnPlane(axis, groundNormal);
        if (tiltAxis.sqrMagnitude < 0.0001f) return;
        tiltAxis.Normalize();
        Vector3 correction = tiltAxis * (angle * Mathf.Deg2Rad * strength) -
                             tiltAngularVelocity * uprightDamping;
        correction = Vector3.ClampMagnitude(correction, authority);
        body.AddTorque(correction, ForceMode.Acceleration);
    }

    private void ApplySteering(Vector3 groundNormal, int groundedWheels)
    {
        if (groundedWheels == 0) return;
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        float normalizedSpeed = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maximumSpeed);
        float directionSign = forwardSpeed < -0.2f ? -1f : 1f;
        float targetYawRate = _steerInput * Mathf.Lerp(lowSpeedYawRate, highSpeedYawRate, normalizedSpeed) * directionSign;
        // Pequeño fraude anti-vuelco: mientras el cuerpo esta profusamente
        // inclinado la orientacion (yaw) pierde autoridad y gana el
        // recobro de ApplyUprightAssist, evitando girar boca abajo.
        float uprightness = Vector3.Dot(body.rotation * Vector3.up, groundNormal);
        float yawAuthority = uprightness < 0.3f ? 0.25f : 1f;
        float currentYawRate = Vector3.Dot(body.angularVelocity, groundNormal);
        float yawAcceleration = Mathf.Clamp((targetYawRate - currentYawRate) * steeringResponse * yawAuthority, -8f, 8f);
        body.AddTorque(groundNormal * yawAcceleration, ForceMode.Acceleration);
    }

    private void ApplyDriveForce(int groundedWheels)
    {
        Vector3 forward = body.rotation * Vector3.forward;
        Vector3 right = body.rotation * Vector3.right;
        Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        float forwardSpeed = Vector3.Dot(planarVelocity, forward);
        float maxSpeed = _throttleInput < 0f ? reverseSpeed : maximumSpeed;

        if (_brakeInput > 0f && planarVelocity.sqrMagnitude > 0.01f)
        {
            float deceleration = Mathf.Lerp(brakeDeceleration, hardBrakeDeceleration, _brakeInput);
            body.AddForce(-planarVelocity.normalized * deceleration, ForceMode.Acceleration);
        }
        else if (Mathf.Abs(_throttleInput) > 0.001f && Mathf.Abs(forwardSpeed) < maxSpeed)
        {
            float availableGrip = groundedWheels > 0 ? 1f : 0.2f;
            body.AddForce(forward * (_throttleInput * acceleration * availableGrip), ForceMode.Acceleration);
        }

        if (groundedWheels > 0)
        {
            float lateralSpeed = Vector3.Dot(planarVelocity, right);
            body.AddForce(-right * lateralSpeed * lateralGrip, ForceMode.Acceleration);
        }

        if (planarVelocity.sqrMagnitude > 0.001f)
        {
            body.AddForce(-planarVelocity.normalized * rollingResistance, ForceMode.Acceleration);
            body.AddForce(-planarVelocity * (planarVelocity.magnitude * aerodynamicDrag), ForceMode.Acceleration);
        }

        Vector3 currentPlanarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        float currentForwardSpeed = Vector3.Dot(currentPlanarVelocity, forward);
        float activeLimit = currentForwardSpeed < 0f ? reverseSpeed : maximumSpeed;
        if (Mathf.Abs(currentForwardSpeed) > activeLimit)
        {
            body.linearVelocity -= forward * (currentForwardSpeed - Mathf.Sign(currentForwardSpeed) * activeLimit);
        }
    }

    private void UpdateWheelVisuals()
    {
        float forwardSpeed = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward);
        _wheelRotation = Mathf.Repeat(_wheelRotation + forwardSpeed / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg * Time.fixedDeltaTime, 360f);
        float speedRatio = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maximumSpeed);
        float steeringAngle = _steerInput * maximumVisualSteerAngle * Mathf.Lerp(1f, 0.45f, speedRatio);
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
        float targetLean = -_steerInput * maximumLeanAngle * speedRatio;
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
            bool hardBrake = keyboard != null && keyboard.spaceKey.isPressed;
            if (gamepad != null) hardBrake = hardBrake || gamepad.leftTrigger.ReadValue() > 0.15f;
            _brakeInput = hardBrake ? 1f : 0f;
        }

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
        }

        _statusMessage = "Conducción activada: WASD/flechas, Espacio frena, E baja (detenida).";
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
            GUI.Label(new Rect(Screen.width * 0.5f - 150f, Screen.height - 78f, 360f, 28f), "E: bajar (solo detenida)   " + SpeedKilometersPerHour.ToString("0") + " km/h");
        }
        else if (_candidate != null && (transform.position - _candidate.position).sqrMagnitude <= interactionRange * interactionRange)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 100f, Screen.height - 78f, 260f, 28f), "E: subir a la motocicleta");
        }
        if (!string.IsNullOrEmpty(_statusMessage) && Time.time < _messageUntil)
            GUI.Label(new Rect(Screen.width * 0.5f - 210f, Screen.height - 108f, 460f, 28f), _statusMessage);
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
        maximumUprightAcceleration = Mathf.Max(0f, maximumUprightAcceleration);
        maximumLeanAngle = Mathf.Clamp(maximumLeanAngle, 0f, 15f);
        leanStartSpeed = Mathf.Max(0f, leanStartSpeed);
        leanFullSpeed = Mathf.Max(leanStartSpeed + 0.1f, leanFullSpeed);
        leanResponse = Mathf.Max(0.1f, leanResponse);
    }
}
