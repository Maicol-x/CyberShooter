using UnityEngine;

/// <summary>
/// Construye los modelos basicos de las armas con primitivas. El rifle reutiliza
/// el prefab que ya estaba anclado a la mano (si existe); si no existe, se crea
/// uno equivalente. La pistola pesada se construye siempre por codigo.
/// </summary>
public static class WeaponVisualFactory
{
    private static Material _metal;
    private static Material _dark;
    private static Material _grip;
    private static Material _accent;

    private static readonly Vector3 DefaultHipPosition = new Vector3(0f, 0.055f, 0.01f);
    private static readonly Vector3 DefaultHipEuler = new Vector3(-90f, 0f, 0f);

    /// <summary>
    /// Giro extra aplicado a la malla de ambas armas respecto a la pose de la
    /// mano. Con 90 en Z las armas giran sobre su propio canon: la direccion de
    /// apuntado no cambia y la correccion sirve igual para pistola y rifle.
    /// </summary>
    public static readonly Vector3 WeaponModelRotationOffset = new Vector3(0f, 0f, 90f);

    public static Transform FindRightHand(GameObject player)
    {
        if (player == null) return null;

        Transform[] all = player.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            string name = all[i].name.ToLowerInvariant();
            if (name.Contains("righthand") || name.Contains("right_hand") || name == "hand_r" || name.Contains("right hand"))
                return all[i];
        }

        return null;
    }

    /// <summary>
    /// Crea debajo de la mano un anclaje con escala 1 para las armas. Algunos
    /// modelos, como Prota, exportan el esqueleto en centimetros (escala 100 en
    /// los huesos); sin este anclaje el arma heredaria esa escala y saldria
    /// gigante y desplazada.
    /// </summary>
    public static Transform GetOrCreateWeaponMount(Transform hand)
    {
        if (hand == null) return null;

        Transform mount = hand.Find("WeaponMount");
        if (mount == null)
        {
            GameObject mountObject = new GameObject("WeaponMount");
            mount = mountObject.transform;
            mount.SetParent(hand, false);
            mount.localRotation = Quaternion.identity;
        }

        // La rotacion del anclaje puede estar calibrada para el modelo actual
        // (Prota necesita una correccion distinta a UAL1). No se sobrescribe al
        // reconstruir las armas en runtime.
        mount.localPosition = Vector3.zero;

        Vector3 handScale = hand.lossyScale;
        mount.localScale = new Vector3(
            Mathf.Abs(handScale.x) > 0.0001f ? 1f / handScale.x : 1f,
            Mathf.Abs(handScale.y) > 0.0001f ? 1f / handScale.y : 1f,
            Mathf.Abs(handScale.z) > 0.0001f ? 1f / handScale.z : 1f);

        return mount;
    }

    public static WeaponVisual CreatePistol(Transform hand, Transform fallbackParent)
    {
        Transform parent = hand != null ? hand : fallbackParent;
        GameObject root = new GameObject("HeavyPistol_Model");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = DefaultHipPosition;
        root.transform.localRotation = Quaternion.Euler(DefaultHipEuler);

        AddPart(root.transform, "Slide", PrimitiveType.Cube, new Vector3(0f, 0.025f, 0.12f),
                new Vector3(0.075f, 0.075f, 0.26f), Vector3.zero, _metal ?? MetalMaterial());
        AddPart(root.transform, "Frame", PrimitiveType.Cube, new Vector3(0f, -0.025f, 0.09f),
                new Vector3(0.065f, 0.05f, 0.22f), Vector3.zero, _dark ?? DarkMaterial());
        AddPart(root.transform, "Grip", PrimitiveType.Cube, new Vector3(0f, -0.09f, 0.035f),
                new Vector3(0.06f, 0.14f, 0.065f), new Vector3(12f, 0f, 0f), _grip ?? GripMaterial());
        AddPart(root.transform, "Barrel", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0.29f),
                new Vector3(0.022f, 0.07f, 0.022f), new Vector3(90f, 0f, 0f), _metal ?? MetalMaterial());
        AddPart(root.transform, "Sight", PrimitiveType.Cube, new Vector3(0f, 0.075f, 0.12f),
                new Vector3(0.018f, 0.022f, 0.05f), Vector3.zero, _accent ?? AccentMaterial());
        AddPart(root.transform, "Trigger", PrimitiveType.Cube, new Vector3(0f, -0.045f, 0.13f),
                new Vector3(0.016f, 0.035f, 0.035f), new Vector3(12f, 0f, 0f), _dark ?? DarkMaterial());

        GameObject muzzleObj = new GameObject("MuzzlePoint");
        muzzleObj.transform.SetParent(root.transform, false);
        muzzleObj.transform.localPosition = new Vector3(0f, 0.03f, 0.37f);

        WeaponVisual visual = root.AddComponent<WeaponVisual>();
        visual.muzzle = muzzleObj.transform;
        visual.Configure(DefaultHipPosition, DefaultHipEuler,
            DefaultHipPosition + new Vector3(0.01f, 0.025f, -0.035f),
            new Vector3(-88f, 0f, 0f));
        visual.SetRotationOffset(WeaponModelRotationOffset);
        return visual;
    }

    /// <summary>
    /// Si el jugador ya tiene un rifle anclado a la mano (por ejemplo el creado
    /// por el setup anterior), se reutiliza y solo se le anade WeaponVisual.
    /// </summary>
    public static WeaponVisual CreateRifle(GameObject player, Transform hand, Transform fallbackParent)
    {
        Transform existing = FindChildRecursive(player.transform, "Rifle");
        if (existing != null && existing.GetComponent<WeaponVisual>() != null)
            return existing.GetComponent<WeaponVisual>();

        if (existing != null)
        {
            WeaponVisual visual = existing.gameObject.AddComponent<WeaponVisual>();
            Transform muzzle = FindChildRecursive(existing, "MuzzlePoint");
            visual.muzzle = muzzle;

            // El rifle de la escena no trae pose de apuntado configurada: al
            // capturar la pose actual tambien hay que definir a donde debe
            // moverse al apuntar, o el arma saltaria al origen de la mano.
            visual.CaptureCurrentPose();
            visual.Configure(
                visual.hipLocalPosition,
                visual.hipLocalEuler,
                visual.hipLocalPosition + new Vector3(0.005f, 0.02f, -0.04f),
                visual.hipLocalEuler + new Vector3(1f, 0f, 0f));
            visual.SetRotationOffset(WeaponModelRotationOffset);
            return visual;
        }

        Transform parent = hand != null ? hand : fallbackParent;
        GameObject root = new GameObject("Rifle_Model");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = DefaultHipPosition;
        root.transform.localRotation = Quaternion.Euler(DefaultHipEuler);

        AddPart(root.transform, "Receiver", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.12f),
                new Vector3(0.055f, 0.075f, 0.32f), Vector3.zero, _metal ?? MetalMaterial());
        AddPart(root.transform, "Stock", PrimitiveType.Cube, new Vector3(0f, 0.005f, -0.13f),
                new Vector3(0.045f, 0.06f, 0.20f), Vector3.zero, _dark ?? DarkMaterial());
        AddPart(root.transform, "Grip", PrimitiveType.Cube, new Vector3(0f, -0.075f, 0.03f),
                new Vector3(0.04f, 0.10f, 0.05f), new Vector3(15f, 0f, 0f), _grip ?? GripMaterial());
        AddPart(root.transform, "Magazine", PrimitiveType.Cube, new Vector3(0f, -0.085f, 0.13f),
                new Vector3(0.03f, 0.11f, 0.06f), new Vector3(-10f, 0f, 0f), _dark ?? DarkMaterial());
        AddPart(root.transform, "Handguard", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.30f),
                new Vector3(0.045f, 0.05f, 0.16f), Vector3.zero, _metal ?? MetalMaterial());
        AddPart(root.transform, "Barrel", PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0.44f),
                new Vector3(0.014f, 0.16f, 0.014f), new Vector3(90f, 0f, 0f), _metal ?? MetalMaterial());
        AddPart(root.transform, "Sight", PrimitiveType.Cube, new Vector3(0f, 0.075f, 0.10f),
                new Vector3(0.02f, 0.03f, 0.05f), Vector3.zero, _accent ?? AccentMaterial());

        GameObject muzzleObj = new GameObject("MuzzlePoint");
        muzzleObj.transform.SetParent(root.transform, false);
        muzzleObj.transform.localPosition = new Vector3(0f, 0.035f, 0.62f);

        WeaponVisual built = root.AddComponent<WeaponVisual>();
        built.muzzle = muzzleObj.transform;
        built.Configure(DefaultHipPosition, DefaultHipEuler,
            DefaultHipPosition + new Vector3(0.005f, 0.02f, -0.04f),
            new Vector3(-89f, 0f, 0f));
        built.SetRotationOffset(WeaponModelRotationOffset);
        return built;
    }

    private static void AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPosition,
                                Vector3 localScale, Vector3 localEuler, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.transform.localRotation = Quaternion.Euler(localEuler);

        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Object.Destroy(collider);
        }

        if (material != null)
        {
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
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

    private static Material MakeMaterial(string name, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogWarning("[WeaponVisualFactory] No se encontro un shader para el arma.");
            return null;
        }

        Material material = new Material(shader);
        material.name = name;
        material.hideFlags = HideFlags.HideAndDontSave;

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);

        return material;
    }

    private static Material MetalMaterial()
    {
        if (_metal == null) _metal = MakeMaterial("Combat_WeaponMetal", new Color(0.10f, 0.11f, 0.13f), 0.85f, 0.58f);
        return _metal;
    }

    private static Material DarkMaterial()
    {
        if (_dark == null) _dark = MakeMaterial("Combat_WeaponDark", new Color(0.035f, 0.04f, 0.05f), 0.55f, 0.35f);
        return _dark;
    }

    private static Material GripMaterial()
    {
        if (_grip == null) _grip = MakeMaterial("Combat_WeaponGrip", new Color(0.18f, 0.16f, 0.13f), 0.05f, 0.22f);
        return _grip;
    }

    private static Material AccentMaterial()
    {
        if (_accent == null)
        {
            _accent = MakeMaterial("Combat_WeaponAccent", new Color(0.05f, 0.75f, 0.85f), 0.1f, 0.8f);
            if (_accent != null && _accent.HasProperty("_EmissionColor"))
            {
                _accent.EnableKeyword("_EMISSION");
                _accent.SetColor("_EmissionColor", new Color(0.05f, 0.65f, 0.8f) * 1.4f);
            }
        }
        return _accent;
    }
}
