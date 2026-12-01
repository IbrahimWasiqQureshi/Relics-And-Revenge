using UnityEngine;

// Simple boss health bar at the top of the screen (drawn with OnGUI, no UI setup needed).
// Used by the "you vs the AI boss" test scene. Drag a BossHealthRL into the Boss Health field.
public class BossFightHud : MonoBehaviour
{
    [SerializeField] private BossHealthRL bossHealth;
    [SerializeField] private string title = "Boss 1  (trained AI brain)";

    private bool seenBoss;

    private void OnGUI()
    {
        float width = 420f;
        float x = (Screen.width - width) * 0.5f;

        if (bossHealth == null)
        {
            if (seenBoss)
                GUI.Box(new Rect(x, 20f, width, 30f), "BOSS DEFEATED");

            return;
        }

        seenBoss = true;

        int max = Mathf.Max(1, bossHealth.MaxHealth);

        float fraction = Mathf.Clamp01((float)bossHealth.CurrentHealth / max);

        GUI.Box(new Rect(x, 20f, width, 40f), title + "    " + bossHealth.CurrentHealth + " / " + bossHealth.MaxHealth);

        Color oldColor = GUI.color;

        GUI.color = Color.red;

        GUI.DrawTexture(new Rect(x + 6f, 48f, (width - 12f) * fraction, 8f), Texture2D.whiteTexture);

        GUI.color = oldColor;
    }
}
