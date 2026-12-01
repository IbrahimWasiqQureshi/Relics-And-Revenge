using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
// InventoryTabUI  =  one category tab (Weapons / Armor / Items / Relics).
// Click it, or press Q / E on the inventory screen.
// =====================================================================

public class InventoryTabUI : MonoBehaviour, IPointerClickHandler
{
    public enum TabKind { Items, Map }

    [Tooltip("Items = shows the satchel filtered by Category. Map = shows the level map.")]
    [SerializeField] private TabKind kind = TabKind.Items;
    [SerializeField] private ItemCategory category;
    [SerializeField] private string label = "Weapons";

    [Header("Parts")]
    [SerializeField] private Image background;
    [SerializeField] private Image underline;
    [SerializeField] private TMP_Text labelText;

    [Header("Colours")]
    public Color backgroundNormal = new Color(0f, 0f, 0f, 0f);
    public Color backgroundActive = new Color(0.17f, 0.15f, 0.12f, 1f);
    public Color underlineNormal = new Color(0.28f, 0.25f, 0.21f, 1f);
    public Color underlineActive = new Color(0.80f, 0.64f, 0.37f, 1f);
    public Color textNormal = new Color(0.62f, 0.58f, 0.52f, 1f);
    public Color textActive = new Color(0.90f, 0.76f, 0.50f, 1f);

    public ItemCategory Category { get { return category; } }
    public bool IsMap { get { return kind == TabKind.Map; } }
    public string Label { get { return label; } }
    public InventoryScreen Owner { get; set; }
    public int Index { get; set; }

    public void SetActive(bool active)
    {
        if (background != null) background.color = active ? backgroundActive : backgroundNormal;

        if (underline != null)
        {
            underline.color = active ? underlineActive : underlineNormal;
            RectTransform r = underline.rectTransform;
            r.sizeDelta = new Vector2(r.sizeDelta.x, active ? 2f : 1f);
        }

        if (labelText != null) labelText.color = active ? textActive : textNormal;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Owner != null)
            Owner.SelectTab(Index);
    }

    private void OnValidate()
    {
        if (labelText != null)
            labelText.text = label;
    }
}
