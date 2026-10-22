using UnityEngine;

/// <summary>
/// Apoyo visual para el agachado. El Animator actual no tiene una animacion de
/// crouch, asi que comprimimos ligeramente el modelo (manteniendo los pies en el
/// suelo) para que la postura coincida con la altura reducida del CharacterController.
/// Es un recurso de prototipo: cuando haya animaciones de crouch, se puede quitar.
/// </summary>
public class PlayerCrouchVisual : MonoBehaviour
{
    [SerializeField] private Transform visualRoot;
    [SerializeField, Range(0.45f, 1f)] private float crouchScaleY = 0.68f;
    [SerializeField, Min(1f)] private float blendSpeed = 12f;

    private PlayerMotor _motor;
    private Vector3 _standingScale;
    private bool _initialized;

    private void Awake()
    {
        _motor = GetComponent<PlayerMotor>();

        // El Animator del jugador vive en el root y ya trae agachado real.
        // Comprobarlo aqui evita escalar el modelo cuando no hay un Animator
        // hijo separado que podamos usar como referencia.
        Animator rootAnimator = GetComponent<Animator>();
        if (rootAnimator != null && HasCrouchParameter(rootAnimator))
        {
            enabled = false;
            return;
        }

        if (visualRoot == null)
        {
            // Prioriza el Animator que realmente tiene un controller (el mismo
            // criterio que PlayerAnimationController); si no, usa el primero.
            Animator[] animators = GetComponentsInChildren<Animator>(true);
            Animator fallback = null;
            Animator selected = null;
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] == null) continue;

                // Nunca escalamos el root del jugador: ahi vive el CharacterController.
                if (animators[i].transform == transform) continue;

                if (fallback == null) fallback = animators[i];
                if (animators[i].runtimeAnimatorController != null)
                {
                    selected = animators[i];
                    visualRoot = animators[i].transform;
                    break;
                }
            }

            if (visualRoot == null && fallback != null)
            {
                selected = fallback;
                visualRoot = fallback.transform;
            }

            // UAL1 ya trae Crouch_Idle_Loop y Crouch_Fwd_Loop. Si el Animator
            // tiene el parametro de agachado, no comprimimos el modelo.
            if (selected != null && HasCrouchParameter(selected))
            {
                enabled = false;
                return;
            }
        }

        if (visualRoot == transform)
            visualRoot = null;

        if (visualRoot != null)
        {
            _standingScale = visualRoot.localScale;
            _initialized = true;
        }
    }

    private static bool HasCrouchParameter(Animator animator)
    {
        if (animator == null) return false;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i] != null && parameters[i].name == "IsCrouched") return true;
        }
        return false;
    }

    private void LateUpdate()
    {
        if (!_initialized || _motor == null) return;

        float targetY = _standingScale.y * (_motor.IsCrouched ? crouchScaleY : 1f);
        Vector3 scale = visualRoot.localScale;
        scale.x = _standingScale.x;
        scale.y = Mathf.Lerp(scale.y, targetY, Mathf.Clamp01(blendSpeed * Time.deltaTime));
        scale.z = _standingScale.z;
        visualRoot.localScale = scale;
    }

    private void OnDisable()
    {
        if (_initialized && visualRoot != null)
            visualRoot.localScale = _standingScale;
    }
}
