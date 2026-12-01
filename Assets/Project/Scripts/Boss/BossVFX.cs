using UnityEngine;

// =====================================================================
// BossVFX  =  the Lord Commander's effects, made from code
//
// Materials come from Resources/BossVFXAssets (made by
// Tools > Relics > Build Lord Commander Boss). Everything here is a
// one-shot burst that cleans itself up, or a looping emitter the boss
// switches on / off (blade fire, aura).
// =====================================================================

public static class BossVFX
{
    private static BossVFXAssets assets;

    public static BossVFXAssets Assets
    {
        get
        {
            if (assets == null) assets = Resources.Load<BossVFXAssets>("BossVFXAssets");
            return assets;
        }
    }

    // ---------------------------------------------------------------
    // ONE-SHOTS
    // ---------------------------------------------------------------

    /// Ground slam: ring of light running outwards, dust, sparks, a flash.
    public static void Shockwave(Vector3 pos, float radius, Color color)
    {
        GameObject root = new GameObject("Boss Shockwave");
        root.transform.position = pos + Vector3.up * 0.15f;

        // ring
        ParticleSystem ring = NewSystem("Ring", root.transform, Glow(), true);
        var main = ring.main;
        main.startLifetime = 0.45f;
        main.startSpeed = radius / 0.45f;
        main.startSize = 0.9f;
        main.startColor = color;
        var shape = ring.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.4f;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        Burst(ring, 90);
        FadeOut(ring);

        // dust
        ParticleSystem dust = NewSystem("Dust", root.transform, Dust(), false);
        main = dust.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.4f, radius * 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startColor = new Color(0.42f, 0.36f, 0.30f, 0.55f);
        main.gravityModifier = -0.05f;
        shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.6f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var limit = dust.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.6f;
        limit.dampen = 0.12f;
        Burst(dust, 36);
        FadeOut(dust);

        Sparks(pos + Vector3.up * 0.3f, color, 40, 7f);
        Flash(pos + Vector3.up * 1f, color, 6f, radius * 2.2f, 0.35f);

        Object.Destroy(root, 2.5f);
    }

    /// Small burst of hot sparks (stagger, sword clash).
    public static void Sparks(Vector3 pos, Color color, int count, float speed)
    {
        GameObject go = new GameObject("Boss Sparks");
        go.transform.position = pos;
        ParticleSystem ps = NewSystem("Sparks", go.transform, Glow(), true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = color;
        main.gravityModifier = 1.2f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 1f;
        Burst(ps, count);
        FadeOut(ps);
        Object.Destroy(go, 1.5f);
    }

    /// Rising embers (death, phase change).
    public static void Embers(Vector3 pos, Color color, int count, float radius, float life)
    {
        GameObject go = new GameObject("Boss Embers");
        go.transform.position = pos;
        ParticleSystem ps = NewSystem("Embers", go.transform, Glow(), true);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        main.startColor = color;
        main.gravityModifier = -0.15f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.6f;
        Burst(ps, count);
        FadeOut(ps);
        Object.Destroy(go, life + 0.5f);
    }

    /// A short point-light flash.
    public static void Flash(Vector3 pos, Color color, float intensity, float range, float time)
    {
        GameObject go = new GameObject("Boss Flash");
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        go.AddComponent<BossLightFade>().time = time;
    }

    // ---------------------------------------------------------------
    // LOOPING (switched on/off by the boss)
    // ---------------------------------------------------------------

    /// Flames along the blade (from hilt a to tip b, both local to 'parent').
    public static ParticleSystem BladeFire(Transform parent, Vector3 localA, Vector3 localB)
    {
        GameObject go = new GameObject("Blade Fire");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (localA + localB) * 0.5f;
        Vector3 axis = localB - localA;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, axis.normalized);

        ParticleSystem ps = NewSystem("Fire", go.transform, Glow(), true);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var em = ps.emission;
        em.rateOverTime = 150f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        float len = axis.magnitude;
        // the blade's local scale may not be 1 - size the box in world units
        float s = Mathf.Max(0.0001f, parent.lossyScale.x);
        shape.scale = new Vector3(0.06f / s, 0.06f / s, len);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        FadeOut(ps);
        return ps;
    }

    /// Dark aura rising around the body.
    public static ParticleSystem Aura(Transform parent, Vector3 localPos, float radius)
    {
        GameObject go = new GameObject("Boss Aura");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        // dark smoke (alpha blended) so it reads on bright floors
        ParticleSystem ps = NewSystem("Aura", go.transform, Dust(), false);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.12f;
        main.maxParticles = 300;
        var em = ps.emission;
        em.rateOverTime = 45f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.5f;
        FadeOut(ps);
        return ps;
    }

    public static void SetColor(ParticleSystem ps, Color c)
    {
        if (ps == null) return;
        var main = ps.main;
        main.startColor = c;
    }

    // ---------------------------------------------------------------

    private static Material Glow() { return Assets != null ? Assets.glow : null; }
    private static Material Dust() { return Assets != null ? Assets.dust : null; }

    private static ParticleSystem NewSystem(string name, Transform parent, Material mat, bool additive)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        return ps;
    }

    private static void Burst(ParticleSystem ps, int count)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ps.Play();
    }

    private static void FadeOut(ParticleSystem ps)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
    }
}

/// Fades a light out, then removes it.
public class BossLightFade : MonoBehaviour
{
    public float time = 0.3f;
    private Light l;
    private float start, t;

    private void Start()
    {
        l = GetComponent<Light>();
        start = l != null ? l.intensity : 0f;
    }

    private void Update()
    {
        t += Time.deltaTime;
        if (l != null) l.intensity = Mathf.Lerp(start, 0f, t / time);
        if (t >= time) Destroy(gameObject);
    }
}
