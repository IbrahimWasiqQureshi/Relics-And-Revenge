using UnityEngine;

// =====================================================================
// ImpactFX  =  the effect at the point a blade lands
//   streak : a thin bright slash across the impact (stretched glow)
//   sparks : hot metal sparks thrown along the swing
//   flash  : a short warm light
// =====================================================================

public static class ImpactFX
{
    private static Material glow;

    public static void Spawn(Vector3 point, Vector3 swingDir, Color color, float scale)
    {
        if (glow == null)
        {
            BossVFXAssets a = Resources.Load<BossVFXAssets>("BossVFXAssets");
            glow = a != null ? a.glow : null;
            if (glow == null) return;
        }
        if (swingDir.sqrMagnitude < 0.001f) swingDir = Vector3.forward;
        swingDir.Normalize();

        GameObject root = new GameObject("Hit Impact");
        root.transform.position = point;

        // slash streak: across the swing, facing the camera
        Camera cam = Camera.main;
        Vector3 toCam = cam != null ? (cam.transform.position - point).normalized : -swingDir;
        Vector3 across = Vector3.Cross(swingDir, Vector3.up);
        if (across.sqrMagnitude < 0.01f) across = Vector3.right;
        across = (across + Vector3.up * Random.Range(-0.6f, 0.6f)).normalized;
        Streak(root.transform, point, across, toCam, color, scale);
        Streak(root.transform, point, Vector3.Cross(toCam, across).normalized * 0.6f + across * 0.4f, toCam, new Color(1f, 0.95f, 0.85f), scale * 0.55f);

        // sparks thrown forward along the swing, falling
        ParticleSystem sp = NewPs(root.transform, "Sparks");
        var main = sp.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f * scale, 8f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(color, new Color(1f, 0.9f, 0.7f));
        main.gravityModifier = 1.4f;
        sp.transform.rotation = Quaternion.LookRotation(swingDir + Vector3.up * 0.25f);
        var shape = sp.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.04f;
        var r = sp.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.045f;
        r.lengthScale = 1.2f;
        Burst(sp, Mathf.RoundToInt(22 * scale));

        // tiny bright core puff
        ParticleSystem core = NewPs(root.transform, "Core");
        main = core.main;
        main.startLifetime = 0.09f;
        main.startSpeed = 0f;
        main.startSize = 0.55f * scale;
        main.startColor = new Color(1f, 0.85f, 0.65f, 0.9f);
        var sol = core.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.3f));
        Burst(core, 1);

        // short warm light
        Light l = root.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = 3.2f * scale;
        l.intensity = 3f * scale;
        l.shadows = LightShadows.None;
        root.AddComponent<BossLightFade>().time = 0.12f;
        Object.Destroy(root, 1f);
    }

    private static void Streak(Transform parent, Vector3 point, Vector3 along, Vector3 toCam, Color color, float scale)
    {
        GameObject go = new GameObject("Streak");
        go.transform.SetParent(parent, false);
        go.transform.position = point;
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = glow;
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        float len = 0.75f * scale;
        lr.SetPosition(0, point - along * len * 0.5f);
        lr.SetPosition(1, point + along * len * 0.5f);
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
        lr.widthMultiplier = 0.09f * scale;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.startColor = lr.endColor = color;
        go.AddComponent<StreakFade>();
    }

    private static ParticleSystem NewPs(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;      // keeps moving during hit stop
        var em = ps.emission;
        em.rateOverTime = 0f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = glow;
        return ps;
    }

    private static void Burst(ParticleSystem ps, int n)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)n) });
        ps.Play();
    }
}

/// Streak grows a little and fades out quickly (real time, so it shows through hit stop).
public class StreakFade : MonoBehaviour
{
    private LineRenderer lr;
    private float t, width;
    private Color c;

    private void Start()
    {
        lr = GetComponent<LineRenderer>();
        width = lr.widthMultiplier;
        c = lr.startColor;
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = t / 0.16f;
        if (k >= 1f) { Destroy(gameObject); return; }
        lr.widthMultiplier = width * (1f + 0.6f * k) * (1f - k * 0.5f);
        Color cc = c;
        cc.a = 1f - k * k;
        lr.startColor = lr.endColor = cc;
    }
}
