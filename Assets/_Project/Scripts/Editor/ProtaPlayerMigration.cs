#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sustituye el modelo visual UAL1 por Prota conservando el Animator, el
/// controlador de animacion, el CharacterController y todos los scripts del
/// jugador. Prota usa el mismo esqueleto humanoid, pero viene escalado en
/// centimetros; el ancla WeaponMount normaliza esa escala para las armas.
///
/// Se ejecuta una vez por sesion de editor si SampleScene aun tiene el modelo
/// antiguo. Tambien esta disponible en CyberShooter > Migrar jugador a Prota.
/// </summary>
// [InitializeOnLoad] // Desactivado para permitir UAL1_Standard
public static class ProtaPlayerMigration
{
    private const string ModelPath = "Assets/AnimacionesLib/Prota.fbx";
    private const string ControllerPath = "Assets/_Project/Animators/PlayerAnimator_UAL1.controller";
    private const string RiflePath = "Assets/Prefabs/Rifle/Rifle.prefab";
    private const string VisualName = "Prota_Model";
    private const string SessionKey = "CyberShooter.ProtaPlayerMigration.v1";

    // Prota se importa mirando hacia -Z. El jugador y la camara TPS usan +Z
    // como adelante, asi que el modelo visual se gira 180 grados.
    private static readonly Vector3 VisualEuler = new Vector3(0f, 180f, 0f);

    // Correccion del anclaje del arma para que el canon mire al frente con la
    // orientacion de la muñeca de Prota. Se calculo sobre la pose de apuntado.
    private static readonly Vector3 WeaponMountEuler = new Vector3(22.5f, 285.3f, 205.2f);
    private const string LogPath = @"C:\Users\maico\AppData\Local\Temp\opencode\prota_migration.log";

    static ProtaPlayerMigration()
    {
        EditorApplication.delayCall += AutoRun;
    }

    private static void AutoRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "SampleScene") return;

        GameObject player = FindPlayer();
        if (player == null) return;

        if (IsMigrated(player))
        {
            SessionState.SetBool(SessionKey, true);
            return;
        }

        if (Run())
            SessionState.SetBool(SessionKey, true);
    }

    public static bool IsMigrated(GameObject player)
    {
        if (player == null) return false;
        if (player.transform.Find(VisualName) == null) return false;

        Animator animator = player.GetComponent<Animator>();
        return animator != null
            && animator.avatar != null
            && animator.avatar.name == "ProtaAvatar";
    }

    [MenuItem("CyberShooter/Migrar jugador a Prota")]
    public static void RunFromMenu()
    {
        Run();
    }

    public static bool Run()
    {
        Log("=== INICIO MIGRACION PROTA ===");

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Log("Cancelado: Unity esta en Play Mode.");
            return false;
        }

        GameObject player = FindPlayer();
        if (player == null)
        {
            Log("Cancelado: no se encontro prota ni Player12 en la escena.");
            return false;
        }

        if (IsMigrated(player))
        {
            Log("El jugador ya usa Prota. No se hace nada.");
            return true;
        }

        if (!ConfigureModel())
        {
            Log("Cancelado: no se pudo configurar Prota.fbx.");
            return false;
        }

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<Avatar>()
            .FirstOrDefault();
        if (avatar == null || !avatar.isValid)
        {
            Log("Cancelado: no hay un Avatar humanoid valido para Prota.");
            return false;
        }

        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null)
        {
            Log("Cancelado: no se encontro " + ControllerPath);
            return false;
        }

        GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelPrefab == null)
        {
            Log("Cancelado: no se pudo cargar " + ModelPath);
            return false;
        }

        Vector3 playerPosition = player.transform.position;
        Quaternion playerRotation = player.transform.rotation;

        if (PrefabUtility.IsPartOfPrefabInstance(player))
        {
            PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction);
            player.transform.position = playerPosition;
            player.transform.rotation = playerRotation;
            Log("Jugador desempaquetado del prefab antiguo.");
        }

        player.name = "prota";
        player.tag = "Player";
        player.layer = 9;

        // Se elimina solo el contenido visual/hijos del jugador. Los componentes
        // del root (PlayerMotor, PlayerHealth, PlayerAnimationController, etc.)
        // se conservan intactos.
        for (int i = player.transform.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(player.transform.GetChild(i).gameObject);

        GameObject visual = UnityEngine.Object.Instantiate(modelPrefab);
        visual.name = VisualName;
        visual.transform.SetParent(player.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.Euler(VisualEuler);
        visual.transform.localScale = Vector3.one;

        RemoveEmbeddedScenery(visual);
        RemoveModelAnimators(visual);
        AssignLayers(visual.transform, 9);
        ConfigureRenderers(visual);

        Animator animator = player.GetComponent<Animator>();
        if (animator == null) animator = player.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (player.GetComponent<PlayerAnimationController>() == null)
            player.AddComponent<PlayerAnimationController>();

        Transform hand = WeaponVisualFactory.FindRightHand(player);
        Transform weaponMount = WeaponVisualFactory.GetOrCreateWeaponMount(hand);
        if (weaponMount != null)
        {
            weaponMount.gameObject.layer = 9;
            weaponMount.localRotation = Quaternion.Euler(WeaponMountEuler);

            GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePath);
            if (riflePrefab != null)
            {
                GameObject rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab);
                rifle.name = "Rifle";
                rifle.transform.SetParent(weaponMount, false);
                rifle.transform.localPosition = new Vector3(0f, 0.06f, 0.01f);
                rifle.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
                rifle.transform.localScale = Vector3.one;
                AssignLayers(rifle.transform, 9);
                Log("Rifle anclado a " + GetPath(hand) + "/WeaponMount");
            }
            else
            {
                Log("AVISO: no se encontro el prefab del rifle.");
            }
        }
        else
        {
            Log("AVISO: no se encontro hand_r en Prota.");
        }

        GameObject muzzle = new GameObject("MuzzlePoint");
        muzzle.layer = 9;
        muzzle.transform.SetParent(player.transform, false);
        muzzle.transform.localPosition = new Vector3(0f, 1.1f, 0.6f);

        UpdateLegacyReferences(player, muzzle);
        UpdateCameraTarget(player);

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Log("Jugador migrado a Prota. Avatar=" + avatar.name +
            " Controller=" + controller.name +
            " Hand=" + (hand != null ? GetPath(hand) : "<null>"));
        Log("=== MIGRACION PROTA COMPLETA ===");
        return true;
    }

    private static GameObject FindPlayer()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("prota");
        if (player == null) player = GameObject.Find("Player12");
        return player;
    }

    private static bool ConfigureModel()
    {
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            Log("No se pudo obtener el ModelImporter de " + ModelPath);
            return false;
        }

        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }

        if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
            Log("Prota.fbx reimportado como Humanoid con Avatar propio.");
        }

        return true;
    }

    private static void RemoveEmbeddedScenery(GameObject visual)
    {
        Camera[] cameras = visual.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == null) continue;
            if (cameras[i].gameObject == visual) UnityEngine.Object.DestroyImmediate(cameras[i]);
            else UnityEngine.Object.DestroyImmediate(cameras[i].gameObject);
        }

        Light[] lights = visual.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] == null) continue;
            if (lights[i].gameObject == visual) UnityEngine.Object.DestroyImmediate(lights[i]);
            else UnityEngine.Object.DestroyImmediate(lights[i].gameObject);
        }

        AudioListener[] listeners = visual.GetComponentsInChildren<AudioListener>(true);
        for (int i = 0; i < listeners.Length; i++)
        {
            if (listeners[i] != null) UnityEngine.Object.DestroyImmediate(listeners[i]);
        }
    }

    private static void RemoveModelAnimators(GameObject visual)
    {
        Animator[] animators = visual.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i] != null) UnityEngine.Object.DestroyImmediate(animators[i]);
        }
    }

    private static void ConfigureRenderers(GameObject visual)
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null) continue;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;

            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned != null) skinned.updateWhenOffscreen = true;
        }
    }

    private static void AssignLayers(Transform root, int layer)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            all[i].gameObject.layer = layer;
    }

    private static void UpdateLegacyReferences(GameObject player, GameObject muzzle)
    {
        PlayerShooting shooting = player.GetComponent<PlayerShooting>();
        if (shooting != null)
        {
            SerializedObject shootingObject = new SerializedObject(shooting);
            SerializedProperty muzzleProperty = shootingObject.FindProperty("muzzlePoint");
            if (muzzleProperty != null)
            {
                Transform rifleMuzzle = player.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(t => t.name == "MuzzlePoint" && t.parent != player.transform);
                muzzleProperty.objectReferenceValue = rifleMuzzle != null ? rifleMuzzle : muzzle.transform;
                shootingObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        PlayerMotor motor = player.GetComponent<PlayerMotor>();
        if (motor != null)
        {
            SerializedObject motorObject = new SerializedObject(motor);
            SerializedProperty cameraProperty = motorObject.FindProperty("cameraTransform");
            if (cameraProperty != null && cameraProperty.objectReferenceValue == null && Camera.main != null)
            {
                cameraProperty.objectReferenceValue = Camera.main.transform;
                motorObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void UpdateCameraTarget(GameObject player)
    {
        ThirdPersonCameraController cameraController =
            UnityEngine.Object.FindAnyObjectByType<ThirdPersonCameraController>();
        if (cameraController != null)
        {
            cameraController.target = player.transform;
            EditorUtility.SetDirty(cameraController);
        }
    }

    private static string GetPath(Transform transform)
    {
        if (transform == null) return "<null>";
        string path = transform.name;
        Transform current = transform.parent;
        while (current != null)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }
        return path;
    }

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.AppendAllText(LogPath,
                "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine);
        }
        catch
        {
            // El log es auxiliar; no debe romper la migracion.
        }

        Debug.Log("[ProtaPlayerMigration] " + message);
    }
}
#endif
