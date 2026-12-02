#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ApplyUAL1Player
{
    private const string ModelPath = "Assets/AnimacionesLib/UAL1_Standard.fbx";
    private const string ControllerPath = "Assets/_Project/Animators/PlayerAnimator_UAL1.controller";
    private const string MainMaterialPath = "Assets/_Project/Models/UAL1_Main.mat";
    private const string JointMaterialPath = "Assets/_Project/Models/UAL1_Joints.mat";

    [MenuItem("CyberShooter/Aplicar Modelo UAL1_Standard")]
    public static void ApplyModel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ApplyUAL1Player] Cancelado: Unity esta en Play Mode.");
            return;
        }

        // 1. Configurar UAL1_Standard.fbx como Humanoid si hace falta
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer != null && importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.importAnimation = true;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }

        // 2. Obtener Avatar y Controller
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault(a => a.isValid);
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);

        // 3. Buscar Player en la escena activa
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("PF_Player");
        if (player == null) player = GameObject.Find("prota");
        if (player == null)
        {
            Debug.LogError("[ApplyUAL1Player] No se encontro al Player en la escena.");
            return;
        }

        // Desempaquetar si es instancia de prefab para permitir modificaciones
        if (PrefabUtility.IsPartOfPrefabInstance(player))
        {
            PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        // 4. Remover modelo visual anterior (ej. Prota_Model)
        Transform oldVisual = player.transform.Find("Prota_Model");
        if (oldVisual != null)
        {
            Object.DestroyImmediate(oldVisual.gameObject);
        }
        Transform oldUal = player.transform.Find("UAL1_Standard");
        if (oldUal != null)
        {
            Object.DestroyImmediate(oldUal.gameObject);
        }

        // 5. Instanciar UAL1_Standard
        GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (fbxPrefab == null)
        {
            Debug.LogError("[ApplyUAL1Player] No se encontro: " + ModelPath);
            return;
        }

        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab, player.transform);
        visual.name = "UAL1_Standard";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // Quitar animators internos del modelo importado
        Animator[] childAnimators = visual.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < childAnimators.Length; i++)
        {
            Object.DestroyImmediate(childAnimators[i]);
        }

        // Asignar Layer (Buildings = 9 o layer del Player)
        int layer = player.layer;
        foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
        }

        // 6. Asignar Animator en el root
        Animator animator = player.GetComponent<Animator>();
        if (animator == null) animator = player.AddComponent<Animator>();
        if (avatar != null) animator.avatar = avatar;
        if (controller != null) animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // Guardar escena
        EditorSceneManager.MarkSceneDirty(player.scene);
        EditorSceneManager.SaveScene(player.scene);
        AssetDatabase.SaveAssets();

        Debug.Log("<color=green>[ApplyUAL1Player] Modelo UAL1_Standard asignado exitosamente al Player!</color>");
    }
}
#endif
