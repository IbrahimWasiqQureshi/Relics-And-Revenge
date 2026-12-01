using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
// PauseMenuButton  =  one button of the pause menu
//
// Pick what it does in "Action":
//   Resume    - close the menu
//   OpenPage  - show a page (Inventory, Quests, Settings...)
//   Back      - back to the button list
//   MainMenu  - load the main menu scene (set on the Pause Menu)
//   QuitGame  - quit
//   Custom    - only runs "On Pressed" (hook anything)
// "On Pressed" runs for every action, so you can add extra things too.
//
// Looks: normal = dark with a thin border; highlighted (mouse over or
// selected with keyboard / gamepad) = gold border, lighter fill and a
// small diamond in front of the label - like the design.
// To add a button: duplicate one, change Label and Action.
// =====================================================================

[RequireComponent(typeof(Button))]
public class PauseMenuButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    public enum ButtonAction { Resume, OpenPage, Back, MainMenu, QuitGame, Custom }

    [Header("What it does")]
    [SerializeField] private string label = "Resume";
    [SerializeField] private ButtonAction action = ButtonAction.Resume;

    [Tooltip("Page to open (only for Open Page).")]
    [SerializeField] private PauseMenuPage page;

    [SerializeField] private UnityEvent onPressed;

    [Header("Look")]
    [SerializeField] private Image border;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private GameObject selectedMarker;

    [Tooltip("Space between the diamond marker and the label (pixels).")]
    [SerializeField] private float markerGap = 22f;

    [SerializeField] private Color borderNormal = new Color(0.33f, 0.30f, 0.25f, 1f);
    [SerializeField] private Color borderSelected = new Color(0.74f, 0.59f, 0.33f, 1f);
    [SerializeField] private Color fillNormal = new Color(0.085f, 0.078f, 0.068f, 1f);
    [SerializeField] private Color fillSelected = new Color(0.165f, 0.148f, 0.118f, 1f);
    [SerializeField] private Color textNormal = new Color(0.84f, 0.80f, 0.72f, 1f);
    [SerializeField] private Color textSelected = new Color(0.92f, 0.82f, 0.60f, 1f);

    public ButtonAction Action { get { return action; } }
    public PauseMenuPage Page { get { return page; } }

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(Press);

        // the visuals are handled here, not by the Button's own colour tint
        button.transition = Selectable.Transition.None;

        SetHighlighted(false);
    }

    private void OnValidate()
    {
        if (labelText != null)
            labelText.text = label;

        gameObject.name = "Button - " + label;
    }

    private void OnEnable()
    {
        SetHighlighted(EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
    }

    public void Press()
    {
        if (onPressed != null)
            onPressed.Invoke();

        if (action != ButtonAction.Custom && PauseMenu.Instance != null)
            PauseMenu.Instance.HandleButton(this);
    }

    // mouse over = select, so mouse and keyboard / gamepad share one highlight
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnSelect(BaseEventData eventData)
    {
        SetHighlighted(true);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        SetHighlighted(false);
    }

    public void SetHighlighted(bool on)
    {
        if (border != null) border.color = on ? borderSelected : borderNormal;
        if (fill != null) fill.color = on ? fillSelected : fillNormal;
        if (labelText != null) labelText.color = on ? textSelected : textNormal;

        if (selectedMarker != null)
        {
            selectedMarker.SetActive(on);

            // sits just left of the label, whatever its length
            RectTransform marker = selectedMarker.transform as RectTransform;

            if (on && marker != null && labelText != null)
            {
                float half = labelText.GetPreferredValues(labelText.text).x * 0.5f;
                marker.anchoredPosition = new Vector2(-(half + markerGap), marker.anchoredPosition.y);
            }
        }
    }
}
