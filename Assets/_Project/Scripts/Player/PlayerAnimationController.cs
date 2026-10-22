using UnityEngine;

/// <summary>
/// Traduce el estado del motor jugable a parametros del Animator.
/// Prota reutiliza el Avatar humanoid propio y los clips de UAL1_Standard.
/// </summary>
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(PlayerMotor))]
public class PlayerAnimationController : MonoBehaviour
{
    [Header("Animation Parameters")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private string isGroundedParam = "IsGrounded";
    [SerializeField] private string isSprintingParam = "IsSprinting";
    [SerializeField] private string isCrouchedParam = "IsCrouched";
    [SerializeField] private string isSlidingParam = "IsSliding";
    [SerializeField] private string isDashingParam = "IsDashing";
    [SerializeField] private string isAimingParam = "IsAiming";
    [SerializeField] private string isShootingParam = "IsShooting";
    [SerializeField] private string isReloadingParam = "IsReloading";
    [SerializeField] private string isDeadParam = "IsDead";
    [SerializeField] private string aimPitchParam = "AimPitch";

    [Header("Triggers")]
    [SerializeField] private string jumpTrigger = "Jump";
    [SerializeField] private string slideTrigger = "Barrida";
    [SerializeField] private string shootTrigger = "Shoot";
    [SerializeField] private string landTrigger = "Land";
    [SerializeField] private string dashTrigger = "Dash";
    [SerializeField] private string hitTrigger = "Hit";
    [SerializeField] private string deathTrigger = "Death";
    [SerializeField] private string throwTrigger = "Throw";

    [Header("Settings")]
    [SerializeField] private float speedDampTime = 0.1f;

    private Animator _animator;
    private PlayerMotor _motor;
    private CharacterController _controller;
    private PlayerAimController _aim;
    private PlayerHealth _health;
    private WeaponManager _weapons;
    private GrenadeSystem _grenades;

    private float _speedVelocity;
    private bool _wasDashing;
    private bool _healthEventsHooked;
    private bool _grenadeEventHooked;
    private bool _isVehicleRiding;

    private bool _hasSpeed;
    private bool _hasGrounded;
    private bool _hasSprint;
    private bool _hasCrouch;
    private bool _hasSlide;
    private bool _hasDash;
    private bool _hasAim;
    private bool _hasShoot;
    private bool _hasReload;
    private bool _hasDead;
    private bool _hasAimPitch;
    private bool _hasJumpTrigger;
    private bool _hasSlideTrigger;
    private bool _hasShootTrigger;
    private bool _hasLandTrigger;
    private bool _hasDashTrigger;
    private bool _hasHitTrigger;
    private bool _hasDeathTrigger;
    private bool _hasThrowTrigger;

    private void Awake()
    {
        _animator = FindAnimator();
        _motor = GetComponent<PlayerMotor>();
        _controller = GetComponent<CharacterController>();
        ResolveReferences();
        CacheParameters();

        if (_animator == null)
            Debug.LogWarning("[PlayerAnimationController] No se encontro ningun Animator en el jugador ni en sus hijos.");
    }

    private void Start()
    {
        ResolveReferences();
        if (_animator == null)
        {
            _animator = FindAnimator();
            CacheParameters();
        }
        HookEvents();
    }

    private void OnEnable()
    {
        if (_motor != null)
        {
            _motor.OnJump += HandleJumpEvent;
            _motor.OnSlide += HandleSlideEvent;
            _motor.OnLand += HandleLandEvent;
        }
    }

    private void OnDisable()
    {
        if (_motor != null)
        {
            _motor.OnJump -= HandleJumpEvent;
            _motor.OnSlide -= HandleSlideEvent;
            _motor.OnLand -= HandleLandEvent;
        }

        UnhookEvents();
    }

    private void ResolveReferences()
    {
        if (_aim == null) _aim = GetComponent<PlayerAimController>();
        if (_health == null) _health = GetComponent<PlayerHealth>();
        if (_weapons == null) _weapons = GetComponent<WeaponManager>();
        if (_grenades == null) _grenades = GetComponent<GrenadeSystem>();
    }

    private void HookEvents()
    {
        if (!_healthEventsHooked && _health != null)
        {
            _health.OnDamaged.AddListener(HandleDamaged);
            _health.OnDeath.AddListener(HandleDeath);
            _healthEventsHooked = true;
        }

        if (!_grenadeEventHooked && _grenades != null)
        {
            _grenades.OnGrenadeThrown += HandleGrenadeThrown;
            _grenadeEventHooked = true;
        }
    }

    private void UnhookEvents()
    {
        if (_healthEventsHooked && _health != null)
        {
            _health.OnDamaged.RemoveListener(HandleDamaged);
            _health.OnDeath.RemoveListener(HandleDeath);
        }
        _healthEventsHooked = false;

        if (_grenadeEventHooked && _grenades != null)
        {
            _grenades.OnGrenadeThrown -= HandleGrenadeThrown;
        }
        _grenadeEventHooked = false;
    }

    private Animator FindAnimator()
    {
        Animator[] candidates = GetComponentsInChildren<Animator>(true);
        Animator firstWithoutController = null;

        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i] == null) continue;
            if (candidates[i].runtimeAnimatorController != null)
                return candidates[i];
            if (firstWithoutController == null)
                firstWithoutController = candidates[i];
        }

        return firstWithoutController;
    }

    private void CacheParameters()
    {
        if (_animator == null) return;

        AnimatorControllerParameter[] parameters = _animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter p = parameters[i];
            if (p == null) continue;

            if (p.name == speedParam) _hasSpeed = true;
            else if (p.name == isGroundedParam) _hasGrounded = true;
            else if (p.name == isSprintingParam) _hasSprint = true;
            else if (p.name == isCrouchedParam) _hasCrouch = true;
            else if (p.name == isSlidingParam) _hasSlide = true;
            else if (p.name == isDashingParam) _hasDash = true;
            else if (p.name == isAimingParam) _hasAim = true;
            else if (p.name == isShootingParam) _hasShoot = true;
            else if (p.name == isReloadingParam) _hasReload = true;
            else if (p.name == isDeadParam) _hasDead = true;
            else if (p.name == aimPitchParam) _hasAimPitch = true;
            else if (p.name == jumpTrigger) _hasJumpTrigger = true;
            else if (p.name == slideTrigger) _hasSlideTrigger = true;
            else if (p.name == shootTrigger) _hasShootTrigger = true;
            else if (p.name == landTrigger) _hasLandTrigger = true;
            else if (p.name == dashTrigger) _hasDashTrigger = true;
            else if (p.name == hitTrigger) _hasHitTrigger = true;
            else if (p.name == deathTrigger) _hasDeathTrigger = true;
            else if (p.name == throwTrigger) _hasThrowTrigger = true;
        }
    }

    private void HandleJumpEvent()
    {
        if (_animator != null && _hasJumpTrigger) _animator.SetTrigger(jumpTrigger);
    }

    private void HandleSlideEvent()
    {
        if (_animator != null && _hasSlideTrigger) _animator.SetTrigger(slideTrigger);
    }

    private void HandleLandEvent()
    {
        if (_animator != null && _hasLandTrigger) _animator.SetTrigger(landTrigger);
    }

    private void HandleDamaged()
    {
        if (_animator != null && _hasHitTrigger) _animator.SetTrigger(hitTrigger);
    }

    private void HandleDeath()
    {
        if (_animator != null && _hasDeathTrigger) _animator.SetTrigger(deathTrigger);
    }

    private void HandleGrenadeThrown()
    {
        if (_animator != null && _hasThrowTrigger) _animator.SetTrigger(throwTrigger);
    }

    private void Update()
    {
        ResolveReferences();
        HookEvents();

        if (_animator == null) _animator = FindAnimator();
        if (_animator == null || _motor == null) return;
        if (_isVehicleRiding)
        {
            UpdateVehicleRidingPose();
            return;
        }

        Vector3 horizontalVelocity = _controller != null
            ? new Vector3(_controller.velocity.x, 0f, _controller.velocity.z)
            : new Vector3(_motor.Velocity.x, 0f, _motor.Velocity.z);
        float horizontalSpeed = horizontalVelocity.magnitude;

        if (_hasSpeed)
            _animator.SetFloat(speedParam, horizontalSpeed, speedDampTime, Time.deltaTime);

        bool reloading = _weapons != null && _weapons.IsReloading;

        if (_hasGrounded) _animator.SetBool(isGroundedParam, _motor.IsGrounded);
        if (_hasSprint) _animator.SetBool(isSprintingParam, _motor.IsSprinting && _motor.HasMovementInput);
        if (_hasCrouch) _animator.SetBool(isCrouchedParam, _motor.IsCrouched || _motor.IsInCover);
        if (_hasSlide) _animator.SetBool(isSlidingParam, _motor.IsSliding);
        if (_hasDash) _animator.SetBool(isDashingParam, _motor.IsDashing);
        if (_hasAim) _animator.SetBool(isAimingParam, _motor.IsAiming);
        if (_hasShoot) _animator.SetBool(isShootingParam, _motor.IsShooting && !reloading);
        if (_hasReload) _animator.SetBool(isReloadingParam, reloading);
        if (_hasDead && _health != null) _animator.SetBool(isDeadParam, _health.IsDead);
        if (_hasAimPitch && _aim != null) _animator.SetFloat(aimPitchParam, _aim.AimPitch);

        if (_hasShootTrigger && _motor.ShootRequested)
        {
            _animator.SetTrigger(shootTrigger);
            _motor.ShootRequested = false;
        }

        if (_hasDashTrigger && _motor.IsDashing && !_wasDashing)
            _animator.SetTrigger(dashTrigger);

        _wasDashing = _motor.IsDashing;
    }

    public bool IsVehicleRiding => _isVehicleRiding;

    public void SetVehicleRiding(bool isRiding)
    {
        _isVehicleRiding = isRiding;
    }

    private void UpdateVehicleRidingPose()
    {
        if (_hasSpeed) _animator.SetFloat(speedParam, 0f, speedDampTime, Time.deltaTime);
        if (_hasGrounded) _animator.SetBool(isGroundedParam, true);
        if (_hasSprint) _animator.SetBool(isSprintingParam, false);
        if (_hasCrouch) _animator.SetBool(isCrouchedParam, false);
        if (_hasSlide) _animator.SetBool(isSlidingParam, false);
        if (_hasDash) _animator.SetBool(isDashingParam, false);
        if (_hasAim) _animator.SetBool(isAimingParam, false);
        if (_hasShoot) _animator.SetBool(isShootingParam, false);
        if (_hasReload) _animator.SetBool(isReloadingParam, false);
        if (_hasDead && _health != null) _animator.SetBool(isDeadParam, _health.IsDead);
        if (_hasAimPitch) _animator.SetFloat(aimPitchParam, 0f);
        _wasDashing = false;
    }

    // Se conserva por compatibilidad con scripts antiguos.
    public void TriggerLand()
    {
        if (_animator != null && _hasLandTrigger) _animator.SetTrigger(landTrigger);
    }

    // Se conserva por compatibilidad con scripts antiguos.
    public void TriggerShoot()
    {
        if (_animator != null && _hasShootTrigger) _animator.SetTrigger(shootTrigger);
    }
}
