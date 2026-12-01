using UnityEngine;

// Keeps a fixed-size layout (e.g. "Layout (1920x1080)") fully on screen on
// any aspect ratio: shrinks it when its parent is smaller, never enlarges it.
// Wide Game views used to cut the top of the Inventory off.

[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class FitLayoutToScreen : MonoBehaviour
{
    public Vector2 designSize = new Vector2(1920f, 1080f);

    private void LateUpdate()
    {
        RectTransform parent = transform.parent as RectTransform;
        if (parent == null) return;

        Vector2 size = parent.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;

        float k = Mathf.Min(1f, Mathf.Min(size.x / designSize.x, size.y / designSize.y));
        if (Mathf.Abs(transform.localScale.x - k) > 0.0001f)
            transform.localScale = new Vector3(k, k, 1f);
    }
}
