using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
// PauseMenuPage  =  one screen inside the pause menu panel
// (the button list, Inventory, Quests, Settings ...).
//
// Put the page's content inside this object. "First Selected" is what
// keyboard / gamepad focus lands on when the page opens.
// Pages are shown / hidden by PauseMenu.ShowPage().
// =====================================================================

public class PauseMenuPage : MonoBehaviour
{
    [Tooltip("Button / control that gets keyboard & gamepad focus when this page opens.")]
    [SerializeField] private Selectable firstSelected;

    [Tooltip("Covers the whole screen (hides the small pause panel), like the Inventory.")]
    [SerializeField] private bool fullScreen = false;

    public bool FullScreen { get { return fullScreen; } }

    public Selectable FirstSelected
    {
        get { return firstSelected; }
        set { firstSelected = value; }
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }

    public void SelectFirst()
    {
        if (firstSelected == null || EventSystem.current == null)
            return;

        // clear first, so re-selecting the same button still fires its highlight
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
    }
}
