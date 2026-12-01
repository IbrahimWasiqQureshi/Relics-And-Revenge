using System.Collections;
using UnityEngine;

// =====================================================================
// PuzzleBrick  =  one brick of the Trial of Mind wall
//
// - has a symbol on its face and a big matching symbol on the wall: both glow together
// - can be pushed IN, popped OUT (when you make a mistake) or reset
// - the symbol is dark (a faint carving) until the puzzle makes it glow
//
// The BrickSymbolPuzzle script drives it. Local +Z is the front of the wall.
// =====================================================================

public class PuzzleBrick : MonoBehaviour
{
    [Header("Glowing parts")]
    [SerializeField] private Renderer symbol;
    [SerializeField] private Renderer wallGlyph;
    [Tooltip("More symbols that glow together with this brick (for example its symbol on the Memory Wall).")]
    [SerializeField] private Renderer[] extraGlyphs;
    [SerializeField] private Light glowLight;

    [Header("Brick position (local Z, the wall front is +Z)")]
    [SerializeField] private float neutralZ = 0.10f;
    [SerializeField] private float pushedZ = -0.15f;
    [SerializeField] private float poppedZ = 0.35f;

    [Header("Look")]
    [Tooltip("How visible the symbol is when it is 'dark' (a faint carving).")]
    [SerializeField] private float darkLevel = 0.07f;
    [SerializeField] private float lightIntensity = 2.2f;

    private static readonly int TintId = Shader.PropertyToID("_TintColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock block;
    private float level;
    private float targetLevel;
    private Color color = new Color(1f, 0.78f, 0.35f);
    private Color targetColor = new Color(1f, 0.78f, 0.35f);
    private Coroutine mover;

    public Vector3 InteractPoint { get { return transform.position; } }

    private void Awake()
    {
        block = new MaterialPropertyBlock();

        level = darkLevel;
        targetLevel = darkLevel;

        Apply();
    }

    private void Update()
    {
        if (Mathf.Approximately(level, targetLevel) && color == targetColor)
            return;

        level = Mathf.MoveTowards(level, targetLevel, Time.deltaTime * 5f);
        color = Color.Lerp(color, targetColor, Time.deltaTime * 10f);

        if (Mathf.Abs(level - targetLevel) < 0.001f)
            level = targetLevel;

        Apply();
    }

    /// level 0..1 (1 = fully glowing). Back to dark: SetDark().
    public void SetGlow(float value, Color tint)
    {
        targetLevel = Mathf.Max(darkLevel, value);
        targetColor = tint;
    }

    public void SetDark()
    {
        targetLevel = darkLevel;
    }

    /// shows the glow instantly (no fade), used for sharp flashes
    public void SnapGlow(float value, Color tint)
    {
        level = targetLevel = Mathf.Max(darkLevel, value);
        color = targetColor = tint;

        Apply();
    }

    public void PushIn()
    {
        MoveTo(pushedZ, 0.25f);
    }

    public void PopOut()
    {
        MoveTo(poppedZ, 0.15f);
    }

    public void ResetPosition()
    {
        MoveTo(neutralZ, 0.35f);
    }

    private void MoveTo(float z, float seconds)
    {
        if (mover != null)
            StopCoroutine(mover);

        mover = StartCoroutine(Move(z, seconds));
    }

    private IEnumerator Move(float z, float seconds)
    {
        Vector3 from = transform.localPosition;
        Vector3 to = new Vector3(from.x, from.y, z);

        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, seconds);

            transform.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));

            yield return null;
        }

        transform.localPosition = to;

        mover = null;
    }

    private void Apply()
    {
        if (block == null)
            block = new MaterialPropertyBlock();

        Tint(symbol);
        Tint(wallGlyph);

        if (extraGlyphs != null)
        {
            foreach (Renderer extra in extraGlyphs)
                Tint(extra);
        }

        if (glowLight != null)
        {
            glowLight.color = color;
            glowLight.intensity = Mathf.Max(0f, level - darkLevel) / (1f - darkLevel) * lightIntensity;
            glowLight.enabled = glowLight.intensity > 0.01f;
        }
    }

    private void Tint(Renderer r)
    {
        if (r == null)
            return;

        r.GetPropertyBlock(block);

        Color c = new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, 0.5f * level * 1.6f);

        block.SetColor(TintId, c);
        block.SetColor(ColorId, c);

        r.SetPropertyBlock(block);
    }
}
