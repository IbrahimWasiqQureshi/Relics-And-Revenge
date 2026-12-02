using UnityEngine;

// =====================================================================
// ShieldImpactFX  =  steel hitting the shield face
//   flash   : a tiny white-hot pop right at the contact (very short)
//   sparks  : thin hot streaks thrown off the face, deflected along the
//             blade's direction, falling with gravity, white -> orange
//   embers  : a few slower glowing bits that drop and die
//   light   : a short warm light on the shield and the player
// Sized to the real shield (scale 1 = sword hit, ~0.7 = arrow).
// =====================================================================
public static class ShieldImpactFX
{
    private static Material glow;
    private static Material solid;     // alpha blended: shows on bright sky / walls too

    /// point: on the shield face, normal: out of the face (towards the attacker),
    /// along: blade / projectile direction (used to deflect the sparks).
    public static void Spawn(Vector3 point, Vector3 normal, Vector3 along, float scale)
    {
        if (glow == null)
        {
            BossVFXAssets a = Resources.Load<BossVFXAssets>("BossVFXAssets");
            glow = a != null ? a.glow : null;
            if (glow == null) return;
        }
        if (solid == null) solid = Resources.Load<Material>("VFX/Spark Alpha");
        if (solid == null) solid = glow;
        if (normal.sqrMagnitude < 0.001f) normal = Vector3.forward;
        normal.Normalize();
        // deflection: mostly out of the face, skidding along the blade's travel
        Vector3 skid = Vector3.ProjectOnPlane(along, normal);
        Vector3 spray = (normal * 0.75f + (skid.sqrMagnitude > 0.001f ? skid.normalized * 0.65f : Vector3.zero) + Vector3.up * 0.15f).normalized;

        GameObject root = new GameObject("Shield Impact");
        root.transform.position = point + normal * 0.01f;

        // ---- white-hot pop
        ParticleSystem pop = NewPs(root.transform, "Flash", 0.1f);
        var pm = pop.main;
        pm.startLifetime = 0.1f;
        pm.startSpeed = 0f;
        pm.startSize = new ParticleSystem.MinMaxCurve(0.5f * scale, 0.65f * scale);
        pm.startColor = new Color(1f, 0.93f, 0.78f, 1f);
        var pshape = pop.shape; pshape.enabled = false;
        Burst(pop, 1);

        // ---- sparks: short, thin, fast, stretched
        ParticleSystem sp = NewPs(root.transform, "Sparks", 0.05f);
        var main = sp.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f * scale, 9f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f * scale, 0.075f * scale);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.85f), new Color(1f, 0.78f, 0.35f));
        main.gravityModifier = 1.6f;
        sp.transform.rotation = Quaternion.LookRotation(spray);
        var shape = sp.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.015f * scale;
        var col = sp.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.15f), 0.45f), new GradientColorKey(new Color(0.9f, 0.3f, 0.05f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var drag = sp.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 2.5f;
        drag.multiplyDragByParticleSize = false;
        var r = sp.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 3f;
        r.sharedMaterial = solid;
        Burst(sp, Mathf.RoundToInt(Random.Range(32, 46) * Mathf.Clamp(scale, 0.5f, 1.5f)));

        // the same sparks again as glow (bright core on dark backgrounds)
        ParticleSystem spg = Object.Instantiate(sp, root.transform);
        spg.name = "Sparks Glow";
        spg.GetComponent<ParticleSystemRenderer>().sharedMaterial = glow;
        var gm = spg.main; gm.startSize = new ParticleSystem.MinMaxCurve(0.07f * scale, 0.12f * scale);
        spg.Play();

        // ---- embers: slower, drop off the shield
        ParticleSystem em = NewPs(root.transform, "Embers", 0.05f);
        var emm = em.main;
        emm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        emm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * scale, 2.2f * scale);
        emm.startSize = new ParticleSystem.MinMaxCurve(0.05f * scale, 0.085f * scale);
        emm.startColor = new Color(1f, 0.6f, 0.2f);
        emm.gravityModifier = 0.9f;
        em.transform.rotation = Quaternion.LookRotation(spray);
        var es = em.shape; es.shapeType = ParticleSystemShapeType.Cone; es.angle = 55f; es.radius = 0.02f * scale;
        em.GetComponent<ParticleSystemRenderer>().sharedMaterial = solid;
        Burst(em, Random.Range(8, 14));

        // ---- light
        GameObject lg = new GameObject("Light");
        lg.transform.SetParent(root.transform, false);
        lg.transform.position = point + normal * 0.15f;
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.78f, 0.45f);
        l.range = 3f * scale;
        l.intensity = 5f;
        l.shadows = LightShadows.None;
        lg.AddComponent<ShieldImpactLight>();

        Object.Destroy(root, 1.2f);
    }

    private static ParticleSystem NewPs(Transform parent, string name, float duration)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = duration;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = glow;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return ps;
    }

    private static void Burst(ParticleSystem ps, int n)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)n) });
        ps.Play();
    }
}

/// The impact light: bright for a moment, gone in ~0.12 s.
public class ShieldImpactLight : MonoBehaviour
{
    private Light l;
    private float t, start;

    private void Start() { l = GetComponent<Light>(); start = l.intensity; }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = t / 0.12f;
        if (k >= 1f) { Destroy(gameObject); return; }
        l.intensity = start * (1f - k) * (1f - k);
    }
}
