using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD del sistema de combate nuevo: las dos armas, municion por tipo, granadas
/// y estado de postura. Se crea por codigo para no depender de prefabs y ocupa
/// la esquina inferior derecha (el HUD viejo de vida sigue a la izquierda).
/// </summary>
public class CombatHUD : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private WeaponManager weapons;
    [SerializeField] private GrenadeSystem grenades;
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private CoverController cover;
    [SerializeField] private PlayerAimController aim;

    [Header("Colores")]
    [SerializeField] private Color activeColor = new Color(0.35f, 0.95f, 1f);
    [SerializeField] private Color inactiveColor = new Color(0.62f, 0.65f, 0.7f);
    [SerializeField] private Color warningColor = new Color(1f, 0.55f, 0.2f);

    private Text _text;
    private readonly StringBuilder _builder = new StringBuilder(512);

    private void Start()
    {
        ResolveReferences();
        CreateHud();

        // El contador de municion antiguo mostraria el AmmoManager viejo, que ya
        // no controla las armas nuevas. Lo ocultamos para no duplicar informacion.
        GameObject oldAmmo = GameObject.Find("AmmoText");
        if (oldAmmo != null) oldAmmo.SetActive(false);
    }

    private void ResolveReferences()
    {
        if (weapons == null) weapons = GetComponent<WeaponManager>();
        if (grenades == null) grenades = GetComponent<GrenadeSystem>();
        if (motor == null) motor = GetComponent<PlayerMotor>();
        if (cover == null) cover = GetComponent<CoverController>();
        if (aim == null) aim = GetComponent<PlayerAimController>();
    }

    private void CreateHud()
    {
        if (_text != null) return;

        GameObject canvasObj = new GameObject("CombatHUDCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        canvas.pixelPerfect = false;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GameObject textObj = new GameObject("CombatWeaponText");
        textObj.transform.SetParent(canvas.transform, false);

        _text = textObj.AddComponent<Text>();
        _text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        _text.fontSize = 23;
        _text.fontStyle = FontStyle.Bold;
        _text.color = Color.white;
        _text.alignment = TextAnchor.LowerRight;
        _text.horizontalOverflow = HorizontalWrapMode.Overflow;
        _text.verticalOverflow = VerticalWrapMode.Overflow;
        _text.raycastTarget = false;

        RectTransform rect = _text.rectTransform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-36f, 34f);
        rect.sizeDelta = new Vector2(820f, 190f);
    }

    private void Update()
    {
        if (_text == null) return;
        ResolveReferences();

        if (weapons == null)
        {
            _text.text = "SISTEMA DE COMBATE: sin WeaponManager";
            return;
        }

        _builder.Length = 0;

        WeaponRuntime[] list = weapons.Weapons;
        if (list != null)
        {
            for (int i = 0; i < list.Length; i++)
            {
                WeaponRuntime weapon = list[i];
                if (weapon == null) continue;

                bool active = i == weapons.CurrentIndex;
                string color = ColorToHex(active ? activeColor : inactiveColor);
                string marker = active ? "> " : "  ";

                _builder.Append("<color=#").Append(color).Append('>');
                _builder.Append(marker).Append('[').Append(i + 1).Append("] ");
                _builder.Append(weapon.Stats.displayName);
                _builder.Append("  ").Append(weapon.Magazine).Append(" / ").Append(weapon.Reserve);
                _builder.Append("  [").Append(AmmoLabel(weapon.Stats.ammoType)).Append(']');

                if (weapon.IsReloading)
                    _builder.Append("  RECARGANDO...");
                else if (weapon.Magazine <= 0)
                    _builder.Append("  SIN BALAS (R)");

                _builder.Append("</color>\n");
            }
        }

        int grenadeCount = grenades != null ? grenades.CurrentGrenades : 0;
        int grenadeMax = grenades != null ? grenades.MaxGrenades : 0;

        // El escudo se muestra en la barra de UIManager, debajo de la vida; este
        // panel de combate no lo duplica.
        _builder.Append("GRANADAS: ").Append(grenadeCount).Append(" / ").Append(grenadeMax);
        _builder.Append('\n');

        string stance = "";
        if (cover != null && cover.IsInCover) stance = "EN COBERTURA";
        else if (motor != null && motor.IsCrouched) stance = "AGACHADO";
        if (aim != null && aim.IsAiming) stance = string.IsNullOrEmpty(stance) ? "APUNTANDO" : stance + " + APUNTANDO";
        if (!string.IsNullOrEmpty(stance))
            _builder.Append("<color=#").Append(ColorToHex(warningColor)).Append('>').Append(stance).Append("</color>\n");

        _builder.Append("<color=#8F98A6>CLIC IZQ disparar  CLIC DER apuntar  R recargar  G granada  1/2 cambiar arma</color>\n");
        _builder.Append("<color=#8F98A6>E cobertura  C agacharse  Ctrl barrida  Q dash</color>");

        _text.text = _builder.ToString();
    }

    private static string AmmoLabel(AmmoType type)
    {
        switch (type)
        {
            case AmmoType.HeavyPistol: return "PESADA";
            case AmmoType.Rifle: return "FUSIL";
            case AmmoType.Grenade: return "GRANADA";
            default: return type.ToString().ToUpperInvariant();
        }
    }

    private static string ColorToHex(Color color)
    {
        return ColorUtility.ToHtmlStringRGB(color);
    }
}
