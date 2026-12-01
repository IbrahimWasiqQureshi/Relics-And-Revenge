using UnityEngine;

// On the pause menu's "Page - Settings": when the page opens, the full
// Settings screen opens on top; closing it goes back to the pause menu.
public class SettingsPageBridge : MonoBehaviour
{
    private void OnEnable()
    {
        if (!Application.isPlaying || SettingsScreen.IsOpen) return;
        SettingsScreen.Open(() =>
        {
            if (PauseMenu.Instance != null && PauseMenu.IsPaused) PauseMenu.Instance.Back();
        });
    }
}
