/// <summary>
/// Coloca en el Inspector los controles para ajustar visualmente la posicion,
/// rotacion y escala del modelo 3D de la moto dentro del VisualRoot.
/// Solo activo en Editor. Se puede quitar en build final.
/// </summary>
using UnityEngine;

#if UNITY_EDITOR
[ExecuteInEditMode]
#endif
public class MotorcycleModelAligner : MonoBehaviour
{
    [Header("Buscar automaticamente")]
    public bool autoFindModel = true;

    [Header("Target (Superbike_Model bajo VisualRoot)")]
    public Transform modelRoot;

    [Header("Ajuste de Posicion")]
    public Vector3 positionOffset = new Vector3(0f, -0.18f, 0f);

    [Header("Ajuste de Rotacion (Euler)")]
    public Vector3 rotationOffset = new Vector3(0f, 0f, 0f);

    [Header("Escala")]
    [Min(0.01f)]
    public float uniformScale = 2.2f;

    [Header("Aplicar en Edit Mode")]
    public bool applyInEditMode = true;

    private void OnValidate()
    {
        if (!applyInEditMode) return;
        Apply();
    }

    private void Awake()
    {
        if (autoFindModel && modelRoot == null)
        {
            Transform vr = transform.Find("VisualRoot/Superbike_Model");
            if (vr == null) vr = transform.Find("VisualRoot/SK_Motorcycle_Sport_01");
            if (vr != null) modelRoot = vr;
        }
    }

    public void Apply()
    {
        if (modelRoot == null && autoFindModel)
        {
            Transform vr = transform.Find("VisualRoot/Superbike_Model");
            if (vr == null) vr = transform.Find("VisualRoot/SK_Motorcycle_Sport_01");
            if (vr != null) modelRoot = vr;
        }

        if (modelRoot == null) return;

        modelRoot.localPosition = positionOffset;
        modelRoot.localRotation = Quaternion.Euler(rotationOffset);
        modelRoot.localScale = new Vector3(uniformScale, uniformScale, uniformScale);
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (!Application.isPlaying && applyInEditMode)
            Apply();
    }
#endif
}
