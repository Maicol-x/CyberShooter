using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using CyberShooter.World;

/// <summary>
/// Enemy health system with visual damage feedback.
/// </summary>
public class EnemyHealth : MonoBehaviour
{
    [Header("Health Settings")]
    public int maxHealth = 30;
    private int currentHealth;

    [Header("Events")]
    public UnityEvent OnDeath;

    [Header("Visual Feedback")]
    [SerializeField] private float flashDuration = 0.1f;
    [SerializeField] private Color flashColor = Color.red;

    private Renderer[] _renderers;
    private MaterialPropertyBlock _propertyBlock;
    private Color[] _originalColors;
    private bool _isFlashing = false;

    // Referencia al manager de encuentros para notificar muerte
    private EncounterManager _encounterManager;
    private string _poiId;
    private string _encounterId;

    private void Awake()
    {
        currentHealth = maxHealth;
        _renderers = GetComponentsInChildren<Renderer>();
        _propertyBlock = new MaterialPropertyBlock();
        CacheOriginalColors();
        _encounterManager = EncounterManager.Instance;
    }

    private void CacheOriginalColors()
    {
        _originalColors = new Color[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++)
        {
            _renderers[i].GetPropertyBlock(_propertyBlock);
            _originalColors[i] = _renderers[i].sharedMaterial.HasProperty("_BaseColor") 
                ? _renderers[i].sharedMaterial.GetColor("_BaseColor") 
                : Color.white;
        }
    }

    /// <summary>
    /// Configura el ID del POI y encuentro para notificar muerte.
    /// Lo llama el spawner o el EncounterManager al spawnear.
    /// </summary>
    public void SetEncounterContext(string poiId, string encounterId)
    {
        _poiId = poiId;
        _encounterId = encounterId;
    }

    public void SetMaxHealth(int value)
    {
        maxHealth = Mathf.Max(1, value);
        currentHealth = maxHealth;
    }

    public void TakeDamage(int amount)
    {
        if (currentHealth <= 0) return;

        currentHealth -= amount;
        StartCoroutine(FlashRedRoutine());

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private IEnumerator FlashRedRoutine()
    {
        if (_isFlashing) yield break;
        _isFlashing = true;

        SetAllRenderersColor(flashColor);
        yield return new WaitForSeconds(flashDuration);

        RestoreOriginalColors();
        _isFlashing = false;
    }

    private void SetAllRenderersColor(Color color)
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor("_BaseColor", color);
                _renderers[i].SetPropertyBlock(_propertyBlock);
            }
        }
    }

    private void RestoreOriginalColors()
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor("_BaseColor", _originalColors[i]);
                _renderers[i].SetPropertyBlock(_propertyBlock);
            }
        }
    }

    private void Die()
    {
        // Notificar a EncounterManager antes de destruir
        if (!string.IsNullOrEmpty(_poiId) && !string.IsNullOrEmpty(_encounterId))
        {
            EncounterManager em = EncounterManager.Instance;
            if (em != null)
            {
                em.RegisterEnemyDeath(_poiId, _encounterId);
            }
        }

        Debug.Log("[EnemyHealth] Enemy destroyed!");
        OnDeath?.Invoke();
        Destroy(gameObject);
    }

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
}