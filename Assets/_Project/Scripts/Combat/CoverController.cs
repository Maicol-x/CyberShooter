using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Cobertura basica: con E cerca de una pared vertical, el jugador se agacha y
/// queda pegado a la cobertura. La proteccion real la da la geometria (los
/// enemigos ya usan raycast de linea de vision); este script añade la postura,
/// el estado y la salida automatica si te alejas o miras fuera de la pared.
/// </summary>
public class CoverController : MonoBehaviour
{
    [Header("Deteccion")]
    [SerializeField, Min(0.2f)] private float coverRange = 1.6f;
    [SerializeField, Min(0.5f)] private float exitRange = 2.4f;
    [SerializeField] private LayerMask coverLayers = -1;
    [SerializeField, Min(0.1f)] private float coverProbeHeight = 1.0f;

    private PlayerMotor _motor;
    private Camera _camera;
    private bool _wasCrouched;
    private bool _inCover;

    public bool IsInCover => _inCover;

    private void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _camera = Camera.main;
    }

    private void OnDisable()
    {
        // Si el componente se desactiva (muerte, cambio de escena, etc.) no
        // dejamos al motor atrapado en el estado de cobertura.
        if (_inCover) ExitCover();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            ToggleCover();

        if (!_inCover)
        {
            if (_motor != null) _motor.IsInCover = false;
            return;
        }

        if (_motor == null || !_motor.IsCrouched)
        {
            ExitCover();
            return;
        }

        RaycastHit hit;
        if (!TryFindWall(exitRange, out hit))
            ExitCover();
    }

    public void ToggleCover()
    {
        if (_inCover) ExitCover();
        else EnterCover();
    }

    private void EnterCover()
    {
        if (_motor == null || _motor.IsSliding) return;

        RaycastHit hit;
        if (!TryFindWall(coverRange, out hit)) return;

        _wasCrouched = _motor.IsCrouched;
        _inCover = true;
        _motor.IsInCover = true;
        _motor.SetCrouched(true);

        // Colocamos el cuerpo mirando hacia fuera de la pared. La camara sigue
        // siendo independiente, asi que se puede apuntar por encima del hombro.
        Vector3 outward = hit.normal;
        outward.y = 0f;
        if (outward.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(outward.normalized);
    }

    private void ExitCover()
    {
        if (!_inCover) return;

        _inCover = false;
        if (_motor != null)
        {
            _motor.IsInCover = false;
            if (!_wasCrouched) _motor.SetCrouched(false);
        }
    }

    private bool TryFindWall(float maxDistance, out RaycastHit coverHit)
    {
        coverHit = default(RaycastHit);

        Vector3 origin = transform.position + Vector3.up * coverProbeHeight;
        Vector3 direction = GetLookDirection();

        RaycastHit[] hits = Physics.RaycastAll(origin, direction, maxDistance, coverLayers,
                                               QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider == null) continue;
            if (hit.collider.transform.root == transform.root) continue;

            // Solo paredes verticales: fuera suelos y techos.
            if (Mathf.Abs(hit.normal.y) > 0.6f) continue;

            coverHit = hit;
            return true;
        }

        return false;
    }

    private Vector3 GetLookDirection()
    {
        if (_camera == null) _camera = Camera.main;

        Vector3 direction = _camera != null ? _camera.transform.forward : transform.forward;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) direction = transform.forward;
        return direction.normalized;
    }
}
