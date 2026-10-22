using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Une el input del jugador con el sistema de combate nuevo. Sustituye al
/// PlayerShooting antiguo (lo desactiva) y reparte las teclas:
///   1 / 2 / rueda: cambiar arma     R: recargar
///   G: granada                      RMB: apuntar
///   LMB: disparar
///
/// El escudo de plasma es pasivo: no tiene tecla ni se activa/desactiva.
/// </summary>
[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(PlayerMotor))]
public class PlayerCombatController : MonoBehaviour
{
    private PlayerMotor _motor;
    private PlayerHealth _health;
    private WeaponManager _weapons;
    private GrenadeSystem _grenades;

    private void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _health = GetComponent<PlayerHealth>();

        // El sistema viejo tambien dispara con el clic: lo apagamos antes del
        // primer Update para que no se dupliquen disparos ni se gaste su municion.
        PlayerShooting legacy = GetComponent<PlayerShooting>();
        if (legacy != null) legacy.enabled = false;

        ResolveReferences();
    }

    private void Start()
    {
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        if (_weapons == null) _weapons = GetComponent<WeaponManager>();
        if (_grenades == null) _grenades = GetComponent<GrenadeSystem>();
    }

    private void Update()
    {
        if (_health != null && _health.IsDead)
        {
            if (_motor != null) _motor.IsShooting = false;
            return;
        }

        ResolveReferences();
        HandleWeaponSwitch();
        HandleActions();
        HandleFire();
    }

    private void HandleWeaponSwitch()
    {
        if (_weapons == null) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) _weapons.SwitchWeapon(0);
            if (keyboard.digit2Key.wasPressedThisFrame) _weapons.SwitchWeapon(1);
        }

        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (scroll > 0.01f) _weapons.NextWeapon();
            else if (scroll < -0.01f) _weapons.PreviousWeapon();
        }
    }

    private void HandleActions()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.rKey.wasPressedThisFrame && _weapons != null)
            _weapons.TryReload();

        if (keyboard.gKey.wasPressedThisFrame && _grenades != null)
            _grenades.TryThrow();
    }

    private void HandleFire()
    {
        bool held = Mouse.current != null && Mouse.current.leftButton.isPressed;
        bool pressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        if (_weapons != null && held)
            _weapons.TryFire(held, pressed);

        if (_motor != null)
            _motor.IsShooting = held;
    }

    private void OnDisable()
    {
        if (_motor != null) _motor.IsShooting = false;
    }
}
