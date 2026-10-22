#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Migra el jugador de SampleScene al modelo UAL1_Standard y crea un
/// AnimatorController con las animaciones que usa el motor jugable.
///
/// Se ejecuta una vez al compilar (solo si SampleScene esta abierta) y tambien
/// se puede repetir desde el menu CyberShooter > Migrar jugador a UAL1.
/// </summary>
[InitializeOnLoad]
public static class UAL1PlayerMigration
{
    private const string ModelPath = "Assets/AnimacionesLib/UAL1_Standard.fbx";
    private const string ControllerPath = "Assets/_Project/Animators/PlayerAnimator_UAL1.controller";
    private const string MainMaterialPath = "Assets/_Project/Models/UAL1_Main.mat";
    private const string JointMaterialPath = "Assets/_Project/Models/UAL1_Joints.mat";
    private const string RiflePath = "Assets/Prefabs/Rifle/Rifle.prefab";
    private const string LogPath = @"C:\Users\maico\AppData\Local\Temp\opencode\ual_migration.log";
    private const string SessionKey = "CyberShooter.UAL1PlayerMigration.v1";

    static UAL1PlayerMigration()
    {
        EditorApplication.delayCall += AutoRun;
    }

    private static void AutoRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SessionState.GetBool(SessionKey, false)) return;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "SampleScene") return;

        GameObject player = GameObject.Find("prota");
        if (player == null) player = GameObject.Find("Player12");
        if (player == null) return;

        // Prota es el jugador definitivo. Esta migracion antigua no debe
        // revertir el modelo cuando se recarga el dominio.
        if (ProtaPlayerMigration.IsMigrated(player))
        {
            SessionState.SetBool(SessionKey, true);
            return;
        }

        // Si la escena ya esta migrada, no volvemos a destruir y recrear el
        // modelo/rifle en cada apertura de Unity. La migracion manual sigue
        // disponible en el menu CyberShooter.
        Animator existingAnimator = player.GetComponent<Animator>();
        if (player.transform.Find("UAL1_Standard") != null
            && existingAnimator != null
            && existingAnimator.runtimeAnimatorController != null
            && existingAnimator.runtimeAnimatorController.name == "PlayerAnimator_UAL1")
        {
            SessionState.SetBool(SessionKey, true);
            return;
        }

        SessionState.SetBool(SessionKey, true);

        try
        {
            Run();
        }
        catch (Exception exception)
        {
            Log("ERROR: " + exception);
            Debug.LogException(exception);
        }
    }

    [MenuItem("CyberShooter/Migrar jugador a UAL1 (obsoleto)")]
    public static void Run()
    {
        Log("=== INICIO MIGRACION UAL1 ===");

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Log("Cancelado: Unity esta en Play Mode.");
            return;
        }

        GameObject currentPlayer = GameObject.Find("prota");
        if (currentPlayer == null) currentPlayer = GameObject.Find("Player12");
        if (currentPlayer != null && ProtaPlayerMigration.IsMigrated(currentPlayer))
        {
            Log("Cancelado: el jugador ya usa Prota. Usa CyberShooter > Migrar jugador a Prota.");
            return;
        }

        if (!ConfigureModel())
        {
            Log("Cancelado: no se pudo configurar el modelo.");
            return;
        }

        List<AnimationClip> clips = LoadClips();
        Avatar avatar = LoadAvatar();
        if (clips.Count == 0 || avatar == null)
        {
            Log("Cancelado: no se encontraron clips o Avatar. clips=" + clips.Count +
                " avatar=" + (avatar != null));
            return;
        }

        LogClips(clips);

        AnimationClip idleClip = FindClip(clips, "Pistol_Idle_Loop", "Idle_Loop");
        if (idleClip == null)
        {
            Log("Cancelado: falta el clip de Idle.");
            return;
        }

        Material mainMaterial = CreateOrUpdateMaterial(
            MainMaterialPath,
            "UAL1_Main",
            new Color(0.82f, 0.38f, 0.055f, 1f),
            0.25f,
            0.42f);
        Material jointMaterial = CreateOrUpdateMaterial(
            JointMaterialPath,
            "UAL1_Joints",
            new Color(0.33f, 0.10f, 0.62f, 1f),
            0.55f,
            0.55f);

        AnimatorController controller = BuildController(clips);
        if (controller == null)
        {
            Log("Cancelado: no se pudo crear el AnimatorController.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject player = GameObject.Find("prota");
        if (player == null) player = GameObject.Find("Player12");
        if (player == null)
        {
            Log("Cancelado: no se encontro prota ni Player12 en la escena.");
            return;
        }

        MigrateScenePlayer(player, avatar, controller, mainMaterial, jointMaterial);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Log("=== MIGRACION COMPLETA ===");
    }

    private static bool ConfigureModel()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
        {
            Log("No existe el modelo: " + ModelPath);
            return false;
        }

        AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            Log("No se pudo obtener el ModelImporter.");
            return false;
        }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.importAnimation = true;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.animationCompression = ModelImporterAnimationCompression.Optimal;

        ModelImporterClipAnimation[] sourceClips = importer.defaultClipAnimations;
        if (sourceClips == null || sourceClips.Length == 0)
        {
            importer.SaveAndReimport();
            importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            sourceClips = importer != null ? importer.defaultClipAnimations : null;
        }

        if (sourceClips == null || sourceClips.Length == 0)
        {
            Log("El FBX no devolvio clips en defaultClipAnimations.");
            return false;
        }

        for (int i = 0; i < sourceClips.Length; i++)
        {
            ModelImporterClipAnimation clip = sourceClips[i];
            clip.name = CleanClipName(clip.name);
            clip.loopTime = ShouldLoop(clip.name);
        }

        importer.clipAnimations = sourceClips;
        importer.SaveAndReimport();

        Log("Modelo configurado. Clips de origen: " + sourceClips.Length);
        return true;
    }

    private static string CleanClipName(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        int separator = name.LastIndexOf('|');
        return separator >= 0 ? name.Substring(separator + 1) : name;
    }

    private static bool ShouldLoop(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.EndsWith("_Loop", StringComparison.Ordinal)
            || name.StartsWith("Pistol_Aim_", StringComparison.Ordinal)
            || name == "Pistol_Shoot";
    }

    private static List<AnimationClip> LoadClips()
    {
        return AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
            .ToList();
    }

    private static Avatar LoadAvatar()
    {
        return AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<Avatar>()
            .FirstOrDefault();
    }

    private static void LogClips(List<AnimationClip> clips)
    {
        Log("Clips importados: " + clips.Count);
        for (int i = 0; i < clips.Count; i++)
            Log("  " + clips[i].name + " (" + clips[i].length.ToString("0.00") + "s)");
    }

    private static AnimationClip FindClip(List<AnimationClip> clips, params string[] suffixes)
    {
        for (int i = 0; i < suffixes.Length; i++)
        {
            string suffix = suffixes[i];
            AnimationClip exact = clips.FirstOrDefault(c => c.name == suffix);
            if (exact != null) return exact;

            AnimationClip ending = clips.FirstOrDefault(
                c => c.name.EndsWith("|" + suffix, StringComparison.Ordinal)
                  || c.name.EndsWith(suffix, StringComparison.Ordinal));
            if (ending != null) return ending;
        }

        return null;
    }

    private static Material CreateOrUpdateMaterial(string path, string name, Color color,
                                                   float metallic, float smoothness)
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static AnimatorController BuildController(List<AnimationClip> clips)
    {
        EnsureFolder(Path.GetDirectoryName(ControllerPath).Replace('\\', '/'));

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        if (controller == null) return null;

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsCrouched", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsSliding", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDashing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsShooting", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsReloading", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("AimPitch", AnimatorControllerParameterType.Float);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Barrida", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Land", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        stateMachine.name = "Base Layer";

        AnimationClip idleClip = FindClip(clips, "Pistol_Idle_Loop", "Idle_Loop");
        AnimationClip walkClip = FindClip(clips, "Walk_Loop");
        AnimationClip jogClip = FindClip(clips, "Jog_Fwd_Loop");
        AnimationClip sprintClip = FindClip(clips, "Sprint_Loop", "Jog_Fwd_Loop");
        AnimationClip crouchIdleClip = FindClip(clips, "Crouch_Idle_Loop");
        AnimationClip crouchWalkClip = FindClip(clips, "Crouch_Fwd_Loop");
        AnimationClip aimDownClip = FindClip(clips, "Pistol_Aim_Down");
        AnimationClip aimNeutralClip = FindClip(clips, "Pistol_Aim_Neutral", "Pistol_Aim_Down", "Pistol_Aim_Up");
        AnimationClip aimUpClip = FindClip(clips, "Pistol_Aim_Up");
        AnimationClip shootClip = FindClip(clips, "Pistol_Shoot");
        AnimationClip reloadClip = FindClip(clips, "Pistol_Reload");
        AnimationClip jumpStartClip = FindClip(clips, "Jump_Start");
        AnimationClip jumpLoopClip = FindClip(clips, "Jump_Loop");
        AnimationClip jumpLandClip = FindClip(clips, "Jump_Land");
        AnimationClip dashClip = FindClip(clips, "Roll", "Jog_Fwd_Loop");
        AnimationClip throwClip = FindClip(clips, "Punch_Cross", "Interact");
        AnimationClip hitClip = FindClip(clips, "Hit_Chest", "Hit_Head");
        AnimationClip deathClip = FindClip(clips, "Death01");

        if (walkClip == null) walkClip = idleClip;
        if (jogClip == null) jogClip = walkClip;
        if (sprintClip == null) sprintClip = jogClip;
        if (crouchIdleClip == null) crouchIdleClip = idleClip;
        if (crouchWalkClip == null) crouchWalkClip = walkClip;
        if (aimNeutralClip == null) aimNeutralClip = idleClip;
        if (aimDownClip == null) aimDownClip = aimNeutralClip;
        if (aimUpClip == null) aimUpClip = aimNeutralClip;
        if (shootClip == null) shootClip = aimNeutralClip;
        if (reloadClip == null) reloadClip = aimNeutralClip;
        if (jumpStartClip == null) jumpStartClip = jogClip;
        if (jumpLoopClip == null) jumpLoopClip = jumpStartClip;
        if (jumpLandClip == null) jumpLandClip = jumpLoopClip;
        if (dashClip == null) dashClip = sprintClip;
        if (throwClip == null) throwClip = shootClip;
        if (hitClip == null) hitClip = idleClip;
        if (deathClip == null) deathClip = hitClip;

        AnimatorState idle = AddState(stateMachine, "Idle", idleClip, 40, 40);
        AnimatorState walk = AddState(stateMachine, "Walk", walkClip, 260, 120);
        AnimatorState sprint = AddState(stateMachine, "Sprint", sprintClip, 500, 40);
        AnimatorState crouchIdle = AddState(stateMachine, "CrouchIdle", crouchIdleClip, 260, 300);
        AnimatorState crouchWalk = AddState(stateMachine, "CrouchWalk", crouchWalkClip, 500, 300);
        AnimatorState aim = AddState(stateMachine, "Aim", BuildAimTree(controller, aimDownClip, aimNeutralClip, aimUpClip), 740, 120);
        AnimatorState shoot = AddState(stateMachine, "Shoot", shootClip, 980, 40);
        AnimatorState reload = AddState(stateMachine, "Reload", reloadClip, 980, 220);
        AnimatorState jumpStart = AddState(stateMachine, "JumpStart", jumpStartClip, 1220, 40, 1.5f);
        AnimatorState jumpLoop = AddState(stateMachine, "JumpLoop", jumpLoopClip, 1460, 40);
        AnimatorState jumpLand = AddState(stateMachine, "JumpLand", jumpLandClip, 1700, 40, 1.35f);
        AnimatorState dash = AddState(stateMachine, "Dash", dashClip, 1220, 220, 2f);
        AnimatorState slide = AddState(stateMachine, "Slide", crouchWalkClip, 1460, 220, 1.6f);
        AnimatorState hit = AddState(stateMachine, "Hit", hitClip, 1700, 220);
        AnimatorState throwState = AddState(stateMachine, "Throw", throwClip, 1940, 220, 1.35f);
        AnimatorState death = AddState(stateMachine, "Death", deathClip, 1940, 40);

        stateMachine.defaultState = idle;

        // Locomocion basica.
        AddTransition(idle, walk, 0.15f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        });

        AddTransition(idle, sprint, 0.15f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        });

        AddTransition(idle, crouchIdle, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched"));
        AddTransition(idle, aim, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming"));

        AddTransition(walk, idle, 0.15f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        });

        AddTransition(walk, sprint, 0.15f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        });

        AddTransition(walk, crouchWalk, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched"));
        AddTransition(walk, aim, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming"));

        AddTransition(sprint, idle, 0.15f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        });

        AddTransition(sprint, walk, 0.15f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
        });

        AddTransition(sprint, crouchWalk, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched"));
        AddTransition(sprint, aim, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming"));

        AddTransition(crouchIdle, crouchWalk, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        });

        AddTransition(crouchIdle, idle, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        });

        AddTransition(crouchIdle, walk, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
        });

        AddTransition(crouchIdle, sprint, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");
        });

        AddTransition(crouchIdle, aim, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming"));

        AddTransition(crouchWalk, crouchIdle, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        });

        AddTransition(crouchWalk, idle, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        });

        AddTransition(crouchWalk, walk, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
        });

        AddTransition(crouchWalk, sprint, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");
        });

        AddTransition(crouchWalk, aim, 0.12f, false, 0.9f,
            t => t.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming"));

        // Salida del apuntado.
        AddTransition(aim, idle, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
        });

        AddTransition(aim, walk, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
        });

        AddTransition(aim, sprint, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
        });

        AddTransition(aim, crouchIdle, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        });

        AddTransition(aim, crouchWalk, 0.12f, false, 0.9f, t =>
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsAiming");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        });

        // Disparo y recarga. La prioridad de las transiciones AnyState es el
        // orden en que se crean: muerte, golpes, salto, dash, barrida, granada,
        // recarga y disparo.
        AnimatorStateTransition toDeath = stateMachine.AddAnyStateTransition(death);
        ConfigureAnyState(toDeath, 0.1f);
        toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Death");

        AddTriggerAnyState(stateMachine, hit, "Hit", 0.1f);
        AddTriggerAnyState(stateMachine, jumpStart, "Jump", 0.08f);
        AddTriggerAnyState(stateMachine, dash, "Dash", 0.1f);
        AddTriggerAnyState(stateMachine, slide, "Barrida", 0.1f);
        AddTriggerAnyState(stateMachine, throwState, "Throw", 0.1f);

        AnimatorStateTransition toReload = stateMachine.AddAnyStateTransition(reload);
        ConfigureAnyState(toReload, 0.08f);
        toReload.AddCondition(AnimatorConditionMode.If, 0f, "IsReloading");
        toReload.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

        AnimatorStateTransition toShoot = stateMachine.AddAnyStateTransition(shoot);
        ConfigureAnyState(toShoot, 0.08f);
        toShoot.AddCondition(AnimatorConditionMode.If, 0f, "IsShooting");
        toShoot.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsReloading");
        toShoot.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

        // El disparo semiautomatico debe verse completo aunque se suelte el clic
        // enseguida; el automatico se queda en el estado mientras IsShooting siga
        // activo y cicla el clip.
        AddReturnTransitions(shoot, idle, walk, sprint, crouchIdle, crouchWalk, aim,
            true, 0.9f, "IsShooting", false);
        AddReturnTransitions(reload, idle, walk, sprint, crouchIdle, crouchWalk, aim,
            false, 0.9f, "IsReloading", false);

        // Salto en tres fases: despegue, ciclo en el aire y aterrizaje.
        AnimatorStateTransition jumpToLoop = jumpStart.AddTransition(jumpLoop);
        jumpToLoop.hasExitTime = true;
        jumpToLoop.exitTime = 0.5f;
        jumpToLoop.duration = 0.08f;

        AnimatorStateTransition loopToLand = jumpLoop.AddTransition(jumpLand);
        loopToLand.hasExitTime = false;
        loopToLand.duration = 0.08f;
        loopToLand.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

        AddReturnTransitions(jumpLand, idle, walk, sprint, crouchIdle, crouchWalk, aim,
            true, 0.8f, null, false);

        // Acciones de un solo uso.
        foreach (AnimatorState action in new[] { dash, slide, throwState, hit })
        {
            AddReturnTransitions(action, idle, walk, sprint, crouchIdle, crouchWalk, aim,
                true, 0.85f, null, false);
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Log("AnimatorController creado: " + ControllerPath);
        return controller;
    }

    private static BlendTree BuildAimTree(AnimatorController controller,
                                           AnimationClip down, AnimationClip neutral, AnimationClip up)
    {
        BlendTree tree = new BlendTree();
        tree.name = "AimPitchBlend";
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "AimPitch";
        tree.useAutomaticThresholds = false;
        tree.AddChild(down, -1f);
        tree.AddChild(neutral, 0f);
        tree.AddChild(up, 1f);
        AssetDatabase.AddObjectToAsset(tree, controller);
        return tree;
    }

    private static AnimatorState AddState(AnimatorStateMachine stateMachine, string name,
                                          Motion motion, float x, float y, float speed = 1f)
    {
        AnimatorState state = stateMachine.AddState(name, new Vector3(x, y, 0f));
        state.motion = motion;
        state.speed = speed;
        state.writeDefaultValues = true;
        return state;
    }

    private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to,
                                                          float duration = 0.12f,
                                                          bool hasExitTime = false,
                                                          float exitTime = 0.9f,
                                                          Action<AnimatorStateTransition> configure = null)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = hasExitTime;
        transition.exitTime = exitTime;
        transition.duration = duration;
        transition.hasFixedDuration = true;
        transition.canTransitionToSelf = false;
        configure?.Invoke(transition);
        return transition;
    }

    private static void ConfigureAnyState(AnimatorStateTransition transition, float duration)
    {
        transition.hasExitTime = false;
        transition.duration = duration;
        transition.hasFixedDuration = true;
        transition.canTransitionToSelf = false;
    }

    private static void AddTriggerAnyState(AnimatorStateMachine stateMachine, AnimatorState destination,
                                           string trigger, float duration)
    {
        AnimatorStateTransition transition = stateMachine.AddAnyStateTransition(destination);
        ConfigureAnyState(transition, duration);
        transition.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
    }

    private static void AddReturnTransitions(AnimatorState from, AnimatorState idle, AnimatorState walk,
                                             AnimatorState sprint, AnimatorState crouchIdle,
                                             AnimatorState crouchWalk, AnimatorState aim,
                                             bool hasExitTime, float exitTime,
                                             string guardParameter = null, bool guardValue = false)
    {
        AnimatorStateTransition transition = AddReturn(from, aim, hasExitTime, exitTime);
        AddGuard(transition, guardParameter, guardValue);
        transition.AddCondition(AnimatorConditionMode.If, 0f, "IsAiming");

        transition = AddReturn(from, crouchIdle, hasExitTime, exitTime);
        AddGuard(transition, guardParameter, guardValue);
        transition.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched");
        transition.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        transition = AddReturn(from, crouchWalk, hasExitTime, exitTime);
        AddGuard(transition, guardParameter, guardValue);
        transition.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouched");
        transition.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

        transition = AddReturn(from, sprint, hasExitTime, exitTime);
        AddGuard(transition, guardParameter, guardValue);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
        transition.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        transition.AddCondition(AnimatorConditionMode.If, 0f, "IsSprinting");

        transition = AddReturn(from, walk, hasExitTime, exitTime);
        AddGuard(transition, guardParameter, guardValue);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
        transition.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSprinting");

        transition = AddReturn(from, idle, hasExitTime, exitTime);
        AddGuard(transition, guardParameter, guardValue);
        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouched");
        transition.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
    }

    private static void AddGuard(AnimatorStateTransition transition, string parameter, bool value)
    {
        if (string.IsNullOrEmpty(parameter)) return;
        transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
            0f, parameter);
    }

    private static AnimatorStateTransition AddReturn(AnimatorState from, AnimatorState to,
                                                      bool hasExitTime, float exitTime)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = hasExitTime;
        transition.exitTime = exitTime;
        transition.duration = 0.1f;
        transition.hasFixedDuration = true;
        transition.canTransitionToSelf = false;
        return transition;
    }

    private static void MigrateScenePlayer(GameObject player, Avatar avatar,
                                            RuntimeAnimatorController controller,
                                            Material mainMaterial, Material jointMaterial)
    {
        // Guardamos la posicion antes de desempaquetar: al deshacer la instancia,
        // Unity puede devolver el root a la posicion por defecto del FBX viejo.
        Vector3 playerPosition = player.transform.position;
        Quaternion playerRotation = player.transform.rotation;

        // El jugador actual es una instancia del FBX viejo. Lo desempaquetamos
        // para que borrar Ch44 no rompa la escena.
        if (PrefabUtility.IsPartOfPrefabInstance(player))
        {
            PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction);
            player.transform.position = playerPosition;
            player.transform.rotation = playerRotation;
            Log("Player12 desempaquetado del prefab viejo.");
        }

        player.name = "prota";
        player.tag = "Player";
        player.layer = 9;

        for (int i = player.transform.childCount - 1; i >= 0; i--)
            UnityEngine.Object.DestroyImmediate(player.transform.GetChild(i).gameObject);

        GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, player.transform);
        visual.name = "UAL1_Standard";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // El Animator vive en el root; el modelo solo aporta el esqueleto y la malla.
        Animator[] modelAnimators = visual.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < modelAnimators.Length; i++)
            UnityEngine.Object.DestroyImmediate(modelAnimators[i]);

        AssignLayers(visual.transform, 9);
        AssignMaterials(visual, mainMaterial, jointMaterial);

        Animator animator = player.GetComponent<Animator>();
        if (animator == null) animator = player.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (player.GetComponent<PlayerAnimationController>() == null)
            player.AddComponent<PlayerAnimationController>();

        Transform hand = WeaponVisualFactory.FindRightHand(player);
        if (hand == null)
        {
            Transform[] all = player.GetComponentsInChildren<Transform>(true);
            hand = all.FirstOrDefault(t => t.name.ToLowerInvariant().Contains("hand_r"));
        }

        GameObject rifle = null;
        GameObject riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiflePath);
        if (riflePrefab != null && hand != null)
        {
            rifle = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, hand);
            rifle.name = "Rifle";
            rifle.transform.localPosition = new Vector3(0f, 0.055f, 0.01f);
            rifle.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            rifle.transform.localScale = Vector3.one;
            AssignLayers(rifle.transform, 9);
            Log("Rifle anclado a " + GetPath(hand));
        }
        else
        {
            Log("AVISO: no se encontro la mano derecha para anclar el rifle. hand=" + (hand != null));
        }

        GameObject muzzle = new GameObject("MuzzlePoint");
        muzzle.layer = 9;
        muzzle.transform.SetParent(player.transform, false);
        muzzle.transform.localPosition = new Vector3(0f, 1.1f, 0.6f);

        PlayerShooting shooting = player.GetComponent<PlayerShooting>();
        if (shooting != null)
        {
            SerializedObject shootingObject = new SerializedObject(shooting);
            SerializedProperty muzzleProperty = shootingObject.FindProperty("muzzlePoint");
            if (muzzleProperty != null)
            {
                Transform rifleMuzzle = rifle != null ? FindChildRecursive(rifle.transform, "MuzzlePoint") : null;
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

        ThirdPersonCameraController cameraController =
            UnityEngine.Object.FindAnyObjectByType<ThirdPersonCameraController>();
        if (cameraController != null)
        {
            cameraController.target = player.transform;
            EditorUtility.SetDirty(cameraController);
        }

        PlayerCrouchVisual crouchVisual = player.GetComponent<PlayerCrouchVisual>();
        if (crouchVisual != null)
            UnityEngine.Object.DestroyImmediate(crouchVisual);

        Log("Jugador migrado. Animator=" + (animator.avatar != null ? animator.avatar.name : "SIN AVATAR") +
            " Controller=" + (animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "SIN CONTROLLER"));
    }

    private static void AssignLayers(Transform root, int layer)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            all[i].gameObject.layer = layer;
    }

    private static void AssignMaterials(GameObject visual, Material main, Material joints)
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            Material[] materials = renderer.sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
            {
                string materialName = materials[m] != null ? materials[m].name.ToLowerInvariant() : string.Empty;
                materials[m] = materialName.Contains("joint") ? joints : main;
            }
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;

            SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
            if (skinned != null) skinned.updateWhenOffscreen = true;
        }
    }

    private static Transform FindChildRecursive(Transform parent, string name)
    {
        if (parent == null) return null;
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindChildRecursive(parent.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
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

    private static void EnsureFolder(string folder)
    {
        if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        string name = Path.GetFileName(folder);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.AppendAllText(LogPath, "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine);
        }
        catch
        {
            // El log es auxiliar; no debe romper la migracion.
        }
        Debug.Log("[UAL1PlayerMigration] " + message);
    }
}
#endif
