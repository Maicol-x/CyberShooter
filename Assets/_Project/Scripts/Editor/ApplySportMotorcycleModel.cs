#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class ApplySportMotorcycleModel
{
    private const string FbxPath = "Assets/_Project/Art/Vehicles/SK_Motorcycle_Sport_01.fbx";
    private const string PrefabPath = "Assets/_Project/Prefabs/Vehicles/PF_Motorcycle_Prototype.prefab";
    private const string SessionKey = "SuperbikeModelApplied_v3";

    static ApplySportMotorcycleModel()
    {
        EditorApplication.delayCall += () =>
        {
            if (!SessionState.GetBool(SessionKey, false))
            {
                SessionState.SetBool(SessionKey, true);
                ApplyModelToMotorcycle();
            }
        };
    }

    [MenuItem("CyberShooter/Aplicar Modelo Superbike a Moto (Forzar)")]
    public static void ForceApply()
    {
        SessionState.SetBool(SessionKey, false);
        ApplyModelToMotorcycle();
    }

    public static void ApplyModelToMotorcycle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ApplySportMotorcycle] Cancelado: Unity esta en Play Mode.");
            return;
        }

        GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbxPrefab == null)
        {
            Debug.LogError("[ApplySportMotorcycle] No se encontro el FBX en " + FbxPath);
            return;
        }

        // 1. Actualizar el Prefab Asset
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (prefabRoot != null)
        {
            try
            {
                ApplyToInstance(prefabRoot, fbxPrefab);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                Debug.Log("[ApplySportMotorcycle] Prefab guardado: " + PrefabPath);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[ApplySportMotorcycle] Error en prefab: " + ex.Message);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        // 2. Actualizar instancias en la escena activa
        MotorcycleVehicleController[] sceneMotos = Object.FindObjectsByType<MotorcycleVehicleController>(FindObjectsSortMode.None);
        foreach (var moto in sceneMotos)
        {
            ApplyToInstance(moto.gameObject, fbxPrefab);
            EditorSceneManager.MarkSceneDirty(moto.gameObject.scene);
            Debug.Log("[ApplySportMotorcycle] Aplicado en escena: " + moto.name);
        }
    }

    private static void ApplyToInstance(GameObject motoRoot, GameObject fbxPrefab)
    {
        Transform visualRoot = motoRoot.transform.Find("VisualRoot");
        if (visualRoot == null)
        {
            Debug.LogError("[ApplySportMotorcycle] No se encontro VisualRoot en " + motoRoot.name);
            return;
        }

        // -- Ocultar todas las mallas primitivas viejas bajo VisualRoot --
        foreach (MeshRenderer mr in visualRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.enabled = false;
        }

        // -- Quitar instancia previa si la hay --
        Transform existing = visualRoot.Find("Superbike_Model");
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        // -- Instanciar modelo nuevo --
        GameObject newVisual = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab, visualRoot);
        newVisual.name = "Superbike_Model";

        // Escala: en Blender el modelo mide ~0.80m eje a eje.
        // El prefab tiene los puntos de suspension a Z=+0.88 y Z=-0.88 (1.76m total) -> x2.2.
        // La posicion Y se ajusta para que la moto quede al nivel del suelo.
        newVisual.transform.localScale    = new Vector3(2.2f, 2.2f, 2.2f);
        newVisual.transform.localPosition = new Vector3(0f, -0.40f, 0f);
        newVisual.transform.localRotation = Quaternion.identity;

        Debug.Log("[ApplySportMotorcycle] Superbike_Model instanciado bajo " + visualRoot.name);
    }
}
#endif
