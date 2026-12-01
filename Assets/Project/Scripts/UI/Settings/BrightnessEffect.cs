using UnityEngine;

// Screen brightness (Settings > Graphics > Brightness). Added to the main
// camera automatically; does nothing at the default (50).
[RequireComponent(typeof(Camera))]
public class BrightnessEffect : MonoBehaviour
{
    private static Material mat;
    private static readonly int GammaId = Shader.PropertyToID("_Gamma");

    public static void Attach()
    {
        Camera cam = Camera.main;
        if (cam == null || cam.GetComponent<BrightnessEffect>() != null) return;
        cam.gameObject.AddComponent<BrightnessEffect>();
    }

    /// 0..1 setting -> gamma applied to the image (1 = unchanged).
    public static float GammaFor(float b)
    {
        return b < 0.5f ? Mathf.Lerp(1.7f, 1f, b / 0.5f) : Mathf.Lerp(1f, 0.55f, (b - 0.5f) / 0.5f);
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        float g = GammaFor(GameSettings.Brightness);
        if (Mathf.Abs(g - 1f) < 0.01f)
        {
            Graphics.Blit(src, dst);
            return;
        }
        if (mat == null)
        {
            mat = Resources.Load<Material>("Settings/Brightness");
            if (mat == null) { Graphics.Blit(src, dst); return; }
        }
        mat.SetFloat(GammaId, g);
        Graphics.Blit(src, dst, mat);
    }
}
