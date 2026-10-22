using UnityEngine;

/// <summary>
/// Monta el prototipo de combate al entrar en Play Mode, sin modificar la escena
/// guardada. Es idempotente: si los componentes ya existen, no los duplica.
///
/// Se ejecuta UNICAMENTE en escenas marcadas con <see cref="CyberShooter.Combat.CombatSandbox"/>.
/// Asi la escena persistente del mundo abierto (00_Bootstrap) no recibe una arena
/// de pruebas ni componentes de combate que no le corresponden.
///
/// Si la escena no tiene suelo (ahora mismo el mapa anterior se borro), crea una
/// pequena arena de pruebas en runtime para que se pueda probar el movimiento,
/// el apuntado y la cobertura. Tambien coloca un enemigo de prueba con EnemyAI
/// para comprobar que el escudo, la vida y las armas funcionan en combate real.
/// </summary>
public static class CombatBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Setup()
    {
        // Guarda explicita: el prototipo de combate solo existe en el sandbox.
        if (Object.FindAnyObjectByType<CyberShooter.Combat.CombatSandbox>() == null)
            return;

        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) player = GameObject.Find("prota");
        if (player == null) player = GameObject.Find("Player12");
        if (player == null)
        {
            Debug.LogWarning("[CombatBootstrap] No se encontro al jugador (tag Player / prota / Player12).");
            return;
        }

        if (player.GetComponent<PlayerCombatController>() != null)
            return;

        PlayerShooting legacy = player.GetComponent<PlayerShooting>();
        if (legacy != null) legacy.enabled = false;

        EnsureComponent<PlayerAimController>(player);
        EnsureComponent<PlayerCrouchVisual>(player);
        EnsureComponent<PlasmaShield>(player);
        EnsureComponent<WeaponManager>(player);
        EnsureComponent<GrenadeSystem>(player);
        EnsureComponent<CoverController>(player);
        EnsureComponent<PlayerCombatController>(player);
        EnsureComponent<CombatHUD>(player);

        EnsureTestArena(player.transform);

        Debug.Log("[CombatBootstrap] Sistema de combate montado: 2 armas, granadas, escudo pasivo, cobertura y apuntado.");
    }

    private static T EnsureComponent<T>(GameObject target) where T : Component
    {
        T existing = target.GetComponent<T>();
        if (existing != null) return existing;
        return target.AddComponent<T>();
    }

    private static void EnsureTestArena(Transform player)
    {
        Vector3 playerPosition = player.position;
        Transform playerRoot = player.root;

        bool hasGround = false;
        Vector3 origin = playerPosition + Vector3.up * 0.6f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 25f, ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null) continue;
            if (hits[i].collider.transform.root == playerRoot) continue;
            hasGround = true;
            break;
        }

        if (hasGround) return;

        GameObject root = new GameObject("CombatTestArena");
        root.transform.position = new Vector3(playerPosition.x, 0f, playerPosition.z);

        Material floorMat = MakeMaterial(new Color(0.16f, 0.18f, 0.21f), 0.15f, 0.35f);
        Material wallMat = MakeMaterial(new Color(0.27f, 0.30f, 0.35f), 0.1f, 0.3f);
        Material targetMat = MakeMaterial(new Color(0.65f, 0.10f, 0.08f), 0.2f, 0.45f);
        Material enemyMat = MakeMaterial(new Color(0.85f, 0.35f, 0.08f), 0.15f, 0.4f);

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "CombatTestFloor";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0f, -0.25f, 0f);
        floor.transform.localScale = new Vector3(36f, 0.5f, 36f);
        SetMaterial(floor, floorMat);

        // Dos paredes bajas para probar agacharse/cubrirse. Son solo de prueba:
        // no se guardan en la escena y desaparecen al salir del Play Mode.
        CreateWall(root.transform, "CoverWall_A", new Vector3(4f, 0.6f, 4f),
                   new Vector3(3.5f, 1.2f, 0.35f), wallMat);
        CreateWall(root.transform, "CoverWall_B", new Vector3(-4f, 0.6f, -4f),
                   new Vector3(0.35f, 1.2f, 3.5f), wallMat);

        // Dianas SIN IA: sirven para comprobar el dano de las armas y las granadas.
        CreateTrainingTarget(root.transform, "TrainingTarget_A", new Vector3(0f, 1f, 9f), targetMat);
        CreateTrainingTarget(root.transform, "TrainingTarget_B", new Vector3(9f, 1f, 0f), targetMat);

        // Enemigo real para probar el escudo: persigue, dispara y recibe dano.
        CreateTestEnemy(root.transform, new Vector3(-5f, 0f, 10f), enemyMat);

        Debug.Log("[CombatBootstrap] Arena de pruebas creada (suelo, paredes, dianas y 1 enemigo con IA).");
    }

    private static void CreateTrainingTarget(Transform parent, string name, Vector3 localPosition, Material material)
    {
        GameObject target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        target.name = name;
        target.transform.SetParent(parent, false);
        target.transform.localPosition = localPosition;
        target.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
        SetMaterial(target, material);

        target.tag = "Enemy"; // etiqueta reutilizada para que las armas encuentren la diana
        EnemyHealth health = target.AddComponent<EnemyHealth>();
        health.SetMaxHealth(120);
    }

    private static void CreateTestEnemy(Transform parent, Vector3 localPosition, Material material)
    {
        GameObject enemy = new GameObject("TestEnemy_AI");
        enemy.transform.SetParent(parent, false);
        enemy.transform.localPosition = localPosition;
        enemy.tag = "Enemy";

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) enemy.layer = enemyLayer;

        // CharacterController para que EnemyAI pueda perseguir y colocarse sin
        // necesitar NavMesh. La capsula visible es solo el cuerpo del enemigo.
        CharacterController controller = enemy.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.45f;
        controller.center = new Vector3(0f, 1f, 0f);
        controller.slopeLimit = 45f;
        controller.stepOffset = 0.3f;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        visual.transform.SetParent(enemy.transform, false);
        visual.transform.localPosition = new Vector3(0f, 1f, 0f);
        visual.transform.localScale = new Vector3(0.9f, 1f, 0.9f);
        if (enemyLayer >= 0) visual.layer = enemyLayer;
        SetMaterial(visual, material);

        // El CharacterController ya hace de collider; evitamos un segundo collider.
        Collider visualCollider = visual.GetComponent<Collider>();
        if (visualCollider != null)
        {
            visualCollider.enabled = false;
            Object.Destroy(visualCollider);
        }

        EnemyHealth health = enemy.AddComponent<EnemyHealth>();
        health.SetMaxHealth(150);

        EnemyAI ai = enemy.AddComponent<EnemyAI>();
        ai.moveSpeed = 2.5f;
        ai.rotationSpeed = 8f;
        ai.stopDistance = 7f;
        ai.detectionRange = 40f;
        ai.playerLayer = LayerMask.GetMask("Player");
        ai.obstacleLayer = LayerMask.GetMask("Default", "Ground");
        ai.attackRange = 18f;
        ai.aimHeight = 1f;
        ai.fireRate = 1.1f;
        ai.damagePerShot = 10;
        ai.aimSpreadDegrees = 2f;
        ai.tracerColor = new Color(1f, 0.55f, 0.1f);

        Debug.Log("[CombatBootstrap] Enemigo de prueba creado: persigue, dispara y tiene 150 de vida.");
    }

    private static void CreateWall(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = localPosition;
        wall.transform.localScale = scale;
        SetMaterial(wall, material);
    }

    private static void SetMaterial(GameObject obj, Material material)
    {
        if (material == null) return;
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
    }

    private static Material MakeMaterial(Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) return null;

        Material material = new Material(shader);
        material.name = "CombatTestArena_Runtime";
        material.hideFlags = HideFlags.HideAndDontSave;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        return material;
    }
}
