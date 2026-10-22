using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Granada fisica basica: se lanza con una fuerza, rebota, parpadea y explota
/// tras la mecha. El dano se aplica en radio a los EnemyHealth.
/// </summary>
public class GrenadeProjectile : MonoBehaviour
{
    private Rigidbody _rigidbody;
    private Renderer _renderer;
    private Material _material;
    private Transform _ownerRoot;
    private float _fuse;
    private float _explosionRadius;
    private int _explosionDamage;
    private float _explodeTime;
    private bool _begun;
    private bool _exploded;

    public static GrenadeProjectile Spawn(Vector3 position, Vector3 direction, float force,
                                          float fuse, float radius, int damage, Transform ownerRoot)
    {
        GameObject grenade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        grenade.name = "Grenade";
        grenade.transform.position = position;
        grenade.transform.localScale = Vector3.one * 0.22f;

        Renderer renderer = grenade.GetComponent<Renderer>();
        Material material = MakeGrenadeMaterial();
        if (renderer != null) renderer.sharedMaterial = material;

        Rigidbody body = grenade.AddComponent<Rigidbody>();
        body.mass = 0.45f;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.1f;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        Vector3 launch = direction.normalized * force + Vector3.up * 2f;
        body.linearVelocity = launch;
        body.angularVelocity = Random.insideUnitSphere * 7f;

        GrenadeProjectile projectile = grenade.AddComponent<GrenadeProjectile>();
        projectile._rigidbody = body;
        projectile._renderer = renderer;
        projectile._material = material;
        projectile._ownerRoot = ownerRoot;
        projectile._fuse = Mathf.Max(0.2f, fuse);
        projectile._explosionRadius = Mathf.Max(0.5f, radius);
        projectile._explosionDamage = Mathf.Max(1, damage);
        projectile.Begin();

        return projectile;
    }

    private void Begin()
    {
        _begun = true;
        _explodeTime = Time.time + _fuse;
        if (_rigidbody == null) _rigidbody = GetComponent<Rigidbody>();
        if (_renderer == null) _renderer = GetComponent<Renderer>();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!_begun || _exploded || collision.collider == null) return;

        // Si choca con el jugador que la lanzó, ignoramos ese primer contacto.
        if (_ownerRoot != null && collision.collider.transform.root == _ownerRoot) return;

        // Una granada que ya impacto en el suelo/pared no debe seguir rodando
        // hasta el final de la mecha: se deja un margen corto y explota cerca.
        _explodeTime = Mathf.Min(_explodeTime, Time.time + 0.35f);
    }

    private void Update()
    {
        if (!_begun || _exploded) return;

        // Parpadeo cada vez mas rapido al acercarse la explosion.
        float remaining = Mathf.Max(0f, _explodeTime - Time.time);
        float blink = Mathf.PingPong(Time.time * Mathf.Lerp(14f, 2f, remaining / Mathf.Max(0.01f, _fuse)), 1f);
        if (_material != null && _material.HasProperty("_EmissionColor"))
        {
            _material.EnableKeyword("_EMISSION");
            _material.SetColor("_EmissionColor", Color.Lerp(Color.black, new Color(0.1f, 1f, 0.15f), blink));
        }

        if (Time.time >= _explodeTime)
            Explode();
    }

    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        Vector3 center = transform.position;
        Collider[] hits = Physics.OverlapSphere(center, _explosionRadius, ~0, QueryTriggerInteraction.Ignore);
        HashSet<EnemyHealth> damaged = new HashSet<EnemyHealth>();

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit == null) continue;
            if (_ownerRoot != null && hit.transform.root == _ownerRoot) continue;

            EnemyHealth enemy = hit.GetComponentInParent<EnemyHealth>();
            if (enemy == null) continue;
            if (!damaged.Add(enemy)) continue;

            enemy.TakeDamage(_explosionDamage);
        }

        // Respaldo por distancia: algunos enemigos usan CharacterController y
        // puede ocurrir que OverlapSphere no devuelva su collider en funcion de
        // la configuracion de fisica. Asi la explosion nunca queda sin dano si
        // hay un objetivo dentro del radio.
        EnemyHealth[] allEnemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude);
        for (int i = 0; i < allEnemies.Length; i++)
        {
            EnemyHealth enemy = allEnemies[i];
            if (enemy == null || damaged.Contains(enemy)) continue;

            Collider enemyCollider = enemy.GetComponent<Collider>();
            float distance = enemyCollider != null
                ? Vector3.Distance(center, enemyCollider.ClosestPoint(center))
                : Vector3.Distance(center, enemy.transform.position + Vector3.up * 0.9f);
            if (distance > _explosionRadius + 0.25f) continue;

            damaged.Add(enemy);
            enemy.TakeDamage(_explosionDamage);
        }

        Debug.Log("[Granada] Explosion: " + damaged.Count + " objetivo(s) reciben " +
                  _explosionDamage + " de dano.");

        GrenadeExplosionFX.Create(center, _explosionRadius);
        Destroy(gameObject);
    }

    private static Material MakeGrenadeMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material material = shader != null ? new Material(shader) : null;
        if (material != null)
        {
            material.name = "Grenade_Runtime";
            material.hideFlags = HideFlags.HideAndDontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.16f, 0.38f, 0.16f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(0.16f, 0.38f, 0.16f));
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.35f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.4f);
        }

        return material;
    }
}

/// <summary>Esfera expansiva luminosa para que la explosion se vea, aunque sea simple.</summary>
public class GrenadeExplosionFX : MonoBehaviour
{
    private float _radius;
    private float _time;
    private Renderer _renderer;
    private Light _light;

    public static void Create(Vector3 position, float radius)
    {
        GameObject fx = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        fx.name = "GrenadeExplosion";
        fx.transform.position = position;
        fx.transform.localScale = Vector3.one * 0.4f;

        Collider collider = fx.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = shader != null ? new Material(shader) : null;
        if (material != null)
        {
            material.name = "GrenadeExplosion_Runtime";
            material.hideFlags = HideFlags.HideAndDontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(1f, 0.35f, 0.05f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(1f, 0.35f, 0.05f));
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * 5f);
            }
            Renderer renderer = fx.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
        }

        Light light = fx.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.45f, 0.1f);
        light.range = radius * 2f;
        light.intensity = 7f;

        GrenadeExplosionFX effect = fx.AddComponent<GrenadeExplosionFX>();
        effect._radius = radius;
        effect._renderer = fx.GetComponent<Renderer>();
        effect._light = light;
    }

    private void Update()
    {
        _time += Time.deltaTime;
        float t = Mathf.Clamp01(_time / 0.35f);
        transform.localScale = Vector3.one * Mathf.Lerp(0.4f, _radius * 1.6f, t);

        if (_light != null)
            _light.intensity = Mathf.Lerp(7f, 0f, t);

        if (_time >= 0.35f)
            Destroy(gameObject);
    }
}
