using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Nucleo del combate: dos armas con municion independiente, cambio de arma,
/// recarga, dispersion, trazadoras y dano hitscan. La pistola pesada es
/// semiautomatica y el fusil automatico. No usa el antiguo AmmoManager.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public class WeaponManager : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Trazadora")]
    [SerializeField, Min(0.01f)] private float tracerDuration = 0.045f;
    [SerializeField, Min(0.001f)] private float tracerWidth = 0.035f;
    [SerializeField] private Color tracerColor = new Color(0.2f, 0.95f, 1f, 1f);

    [Header("Arranque")]
    [SerializeField] private int startingWeaponIndex = 0;

    private PlayerMotor _motor;
    private PlayerAimController _aim;
    private CameraShake _cameraShake;
    private LineRenderer _tracerRenderer;
    private float _tracerHideTime;
    private float _nextFireTime;
    private WeaponRuntime[] _weapons;
    private WeaponVisual[] _visuals;
    private int _activeIndex;
    private Coroutine _reloadRoutine;
    private WeaponRuntime _reloadWeapon;

    public event Action<int, WeaponRuntime> OnWeaponChanged;
    public event Action<WeaponRuntime> OnAmmoChanged;

    public WeaponRuntime Current => _weapons != null && _activeIndex >= 0 && _activeIndex < _weapons.Length ? _weapons[_activeIndex] : null;
    public WeaponRuntime[] Weapons => _weapons;
    public int CurrentIndex => _activeIndex;
    public int WeaponCount => _weapons != null ? _weapons.Length : 0;
    public bool IsReloading => Current != null && Current.IsReloading;

    private void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _aim = GetComponent<PlayerAimController>();

        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera != null) _cameraShake = playerCamera.GetComponent<CameraShake>();

        BuildWeapons();
        SetupTracer();

        _activeIndex = Mathf.Clamp(startingWeaponIndex, 0, _weapons.Length - 1);
        SetActiveVisuals();
    }

    private void BuildWeapons()
    {
        _weapons = new WeaponRuntime[]
        {
            // Pistola pesada: poco cargador, mucho dano, semiautomatica.
            new WeaponRuntime(new WeaponStats
            {
                displayName = "PISTOLA PESADA",
                ammoType = AmmoType.HeavyPistol,
                damage = 42,
                pellets = 1,
                fireRate = 0.32f,
                automatic = false,
                range = 85f,
                hipSpread = 1.1f,
                aimSpread = 0.12f,
                magazineSize = 8,
                startingReserve = 40,
                maxReserve = 64,
                reloadTime = 1.35f,
                recoilKick = 0.055f,
                cameraShake = 0.03f
            }),

            // Fusil: cargador grande, cadencia alta, dano por bala menor.
            new WeaponRuntime(new WeaponStats
            {
                displayName = "FUSIL DE ASALTO",
                ammoType = AmmoType.Rifle,
                damage = 14,
                pellets = 1,
                fireRate = 0.09f,
                automatic = true,
                range = 140f,
                hipSpread = 2.1f,
                aimSpread = 0.22f,
                magazineSize = 30,
                startingReserve = 120,
                maxReserve = 240,
                reloadTime = 2.0f,
                recoilKick = 0.018f,
                cameraShake = 0.02f
            })
        };

        Transform hand = WeaponVisualFactory.FindRightHand(gameObject);
        Transform weaponMount = WeaponVisualFactory.GetOrCreateWeaponMount(hand);
        _visuals = new WeaponVisual[2];
        _visuals[0] = WeaponVisualFactory.CreatePistol(weaponMount, transform);
        _visuals[1] = WeaponVisualFactory.CreateRifle(gameObject, weaponMount, transform);
    }

    private void SetupTracer()
    {
        GameObject tracerObj = new GameObject("PlayerCombatTracer");
        tracerObj.transform.SetParent(transform, false);
        _tracerRenderer = tracerObj.AddComponent<LineRenderer>();
        _tracerRenderer.positionCount = 2;
        _tracerRenderer.startWidth = tracerWidth;
        _tracerRenderer.endWidth = tracerWidth * 0.35f;
        _tracerRenderer.numCapVertices = 2;
        _tracerRenderer.useWorldSpace = true;
        _tracerRenderer.startColor = tracerColor;
        _tracerRenderer.endColor = tracerColor;
        _tracerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _tracerRenderer.receiveShadows = false;
        _tracerRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        _tracerRenderer.enabled = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            _tracerRenderer.material = new Material(shader);
            if (_tracerRenderer.material.HasProperty("_BaseColor"))
                _tracerRenderer.material.SetColor("_BaseColor", tracerColor);
            _tracerRenderer.material.color = tracerColor;
        }
    }

    private void Update()
    {
        if (_tracerRenderer != null && _tracerRenderer.enabled && Time.time >= _tracerHideTime)
            _tracerRenderer.enabled = false;

        if (_aim == null) _aim = GetComponent<PlayerAimController>();

        // Mantiene la pose del arma activa sincronizada con el apuntado.
        WeaponVisual activeVisual = GetActiveVisual();
        if (activeVisual != null)
            activeVisual.SetAiming(IsAiming());
    }

    private bool IsAiming()
    {
        if (_aim != null) return _aim.IsAiming;
        return _motor != null && _motor.IsAiming;
    }

    /// <summary>
    /// Intenta disparar. triggerHeld se usa para las armas automaticas;
    /// triggerPressed marca el primer frame del clic (necesario para las semi).
    /// </summary>
    public bool TryFire(bool triggerHeld, bool triggerPressed)
    {
        WeaponRuntime weapon = Current;
        if (weapon == null || weapon.IsReloading) return false;

        if (!weapon.Stats.automatic && !triggerPressed) return false;
        if (Time.time < _nextFireTime) return false;

        if (weapon.Magazine <= 0)
        {
            // Recarga automatica al mantener el gatillo con el arma automatica;
            // la pistola semiautomatica necesita otro clic o R.
            if (triggerPressed || (weapon.Stats.automatic && triggerHeld)) TryReload();
            return false;
        }

        weapon.Magazine--;
        _nextFireTime = Time.time + Mathf.Max(0.02f, weapon.Stats.fireRate);

        FireShot(weapon);

        if (weapon.Magazine <= 0 && weapon.Reserve > 0)
            TryReload();

        OnAmmoChanged?.Invoke(weapon);
        return true;
    }

    private void FireShot(WeaponRuntime weapon)
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return;

        bool aiming = IsAiming();
        float spread = aiming ? weapon.Stats.aimSpread : weapon.Stats.hipSpread;

        for (int i = 0; i < Mathf.Max(1, weapon.Stats.pellets); i++)
        {
            Ray ray = playerCamera.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
            Vector3 direction = ray.direction;

            if (spread > 0.001f)
            {
                float yaw = UnityEngine.Random.Range(-spread, spread);
                float pitch = UnityEngine.Random.Range(-spread, spread);
                direction = Quaternion.Euler(pitch, yaw, 0f) * direction;
            }

            Vector3 endPoint;
            RaycastHit hit;
            EvaluateShot(ray.origin, direction, weapon.Stats.range, out hit, out endPoint);

            Transform muzzle = GetActiveMuzzle();
            Vector3 tracerStart = muzzle != null ? muzzle.position : ray.origin + direction * 0.4f;
            ShowTracer(tracerStart, endPoint);

            if (hit.collider != null)
                ApplyDamage(hit, weapon.Stats.damage);
        }

        _cameraShake?.ShakeForShoot();

        WeaponVisual visual = GetActiveVisual();
        if (visual != null) visual.Kick(weapon.Stats.recoilKick);

        if (_motor != null)
        {
            _motor.ShootRequested = true;
            _motor.TriggerShootEvent();
        }
    }

    private void EvaluateShot(Vector3 origin, Vector3 direction, float maxDistance,
                              out RaycastHit hit, out Vector3 endPoint)
    {
        hit = default(RaycastHit);
        endPoint = origin + direction * maxDistance;

        RaycastHit[] hits = Physics.RaycastAll(origin, direction, maxDistance, hitLayers, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null) continue;
            if (hits[i].collider.transform.root == transform.root) continue;

            hit = hits[i];
            endPoint = hit.point;
            return;
        }
    }

    private void ApplyDamage(RaycastHit hit, int damage)
    {
        EnemyHealth enemyHealth = hit.collider.GetComponentInParent<EnemyHealth>();
        if (enemyHealth != null)
        {
            enemyHealth.TakeDamage(damage);
            return;
        }

        // Compatibilidad con enemigos futuros que usen un componente propio.
        if (hit.collider.CompareTag("Enemy"))
        {
            EnemyHealth fallback = hit.collider.GetComponent<EnemyHealth>();
            if (fallback != null) fallback.TakeDamage(damage);
        }
    }

    private void ShowTracer(Vector3 start, Vector3 end)
    {
        if (_tracerRenderer == null) return;

        _tracerRenderer.SetPosition(0, start);
        _tracerRenderer.SetPosition(1, end);
        _tracerRenderer.enabled = true;
        _tracerHideTime = Time.time + tracerDuration;
    }

    private Transform GetActiveMuzzle()
    {
        WeaponVisual visual = GetActiveVisual();
        return visual != null ? visual.muzzle : null;
    }

    private WeaponVisual GetActiveVisual()
    {
        if (_visuals == null || _activeIndex < 0 || _activeIndex >= _visuals.Length) return null;
        return _visuals[_activeIndex];
    }

    private void SetActiveVisuals()
    {
        if (_visuals == null) return;

        for (int i = 0; i < _visuals.Length; i++)
        {
            if (_visuals[i] == null) continue;
            _visuals[i].gameObject.SetActive(i == _activeIndex);
            _visuals[i].SetAiming(IsAiming());
        }
    }

    public void SwitchWeapon(int index, bool wrap = false)
    {
        if (_weapons == null || _weapons.Length == 0) return;

        if (wrap)
        {
            int count = _weapons.Length;
            index = ((index % count) + count) % count;
        }

        index = Mathf.Clamp(index, 0, _weapons.Length - 1);
        if (index == _activeIndex) return;

        CancelReload();
        _activeIndex = index;
        _nextFireTime = 0f;

        if (_motor != null) _motor.IsShooting = false;
        SetActiveVisuals();
        OnWeaponChanged?.Invoke(_activeIndex, Current);
    }

    public void NextWeapon()
    {
        SwitchWeapon(_activeIndex + 1, true);
    }

    public void PreviousWeapon()
    {
        SwitchWeapon(_activeIndex - 1, true);
    }

    public bool TryReload()
    {
        WeaponRuntime weapon = Current;
        if (weapon == null || !weapon.CanReload) return false;

        CancelReload();
        _reloadWeapon = weapon;
        weapon.IsReloading = true;

        if (weapon.Stats.reloadTime <= 0.001f)
        {
            CompleteReload(weapon);
            return true;
        }

        _reloadRoutine = StartCoroutine(ReloadRoutine(weapon));
        OnAmmoChanged?.Invoke(weapon);
        return true;
    }

    private IEnumerator ReloadRoutine(WeaponRuntime weapon)
    {
        float endTime = Time.time + weapon.Stats.reloadTime;
        while (Time.time < endTime)
        {
            if (weapon != _reloadWeapon || !weapon.IsReloading) yield break;
            yield return null;
        }

        CompleteReload(weapon);
    }

    private void CompleteReload(WeaponRuntime weapon)
    {
        if (weapon == null) return;

        int needed = weapon.Stats.magazineSize - weapon.Magazine;
        int moved = Mathf.Clamp(needed, 0, weapon.Reserve);
        weapon.Magazine += moved;
        weapon.Reserve -= moved;

        weapon.IsReloading = false;
        _reloadRoutine = null;
        _reloadWeapon = null;

        OnAmmoChanged?.Invoke(weapon);
    }

    public void CancelReload()
    {
        if (_reloadRoutine != null)
        {
            StopCoroutine(_reloadRoutine);
            _reloadRoutine = null;
        }

        if (_reloadWeapon != null)
            _reloadWeapon.IsReloading = false;

        _reloadWeapon = null;
    }

    public bool CanAddAmmo(AmmoType type)
    {
        if (_weapons == null) return false;
        for (int i = 0; i < _weapons.Length; i++)
        {
            WeaponRuntime w = _weapons[i];
            if (w != null && w.Stats.ammoType == type && w.Reserve < w.Stats.maxReserve)
                return true;
        }
        return false;
    }

    /// <summary>Suma municion a las armas que usen ese tipo. Devuelve si se añadio algo.</summary>
    public bool AddAmmo(AmmoType type, int amount)
    {
        if (_weapons == null || amount <= 0) return false;

        bool added = false;
        for (int i = 0; i < _weapons.Length; i++)
        {
            WeaponRuntime w = _weapons[i];
            if (w == null || w.Stats.ammoType != type) continue;

            int before = w.Reserve;
            w.Reserve = Mathf.Clamp(w.Reserve + amount, 0, w.Stats.maxReserve);
            if (w.Reserve > before) added = true;
        }

        if (added) OnAmmoChanged?.Invoke(Current);
        return added;
    }

    private void OnDisable()
    {
        CancelReload();
        if (_motor != null) _motor.IsShooting = false;
    }
}
