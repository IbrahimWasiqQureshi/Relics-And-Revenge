using UnityEngine;

// =====================================================================
// BossArena  =  starts, seals and resets the Lord Commander fight
//
//  - walk into the arena (circle around this object) -> the fight starts:
//    the boss roars, a fog gate seals the entrance, his health bar shows
//  - you die in the fight -> "YOU DIED", then you're put back at the
//    arena entrance and the fight starts over: boss at full health,
//    phase 1. Your healing flasks stay at the number you died with.
//  - you win -> fog lifts, "GREAT ENEMY FELLED"
// The boss health bar (souls style, bottom of the screen) is drawn here.
// =====================================================================

public class BossArena : MonoBehaviour
{
    public enum FightState { Waiting, Fighting, Won }

    [Header("Fight")]
    public LordCommanderBoss boss;
    [Tooltip("Where you stand again after dying in this fight.")]
    public Transform playerRespawn;
    [Tooltip("Entering this circle (around this object) starts the fight.")]
    public float radius = 11f;
    public float startDelay = 0.4f;

    [Header("Fog gate (seals the entrance during the fight)")]
    public Transform fogGate;
    public Vector3 fogSize = new Vector3(0.6f, 6f, 9f);

    public FightState State { get { return state; } }

    private FightState state = FightState.Waiting;
    private Transform player;
    private PlayerHealth playerHealth;
    private bool deathHandled;
    private float insideSince = -1f;

    private BoxCollider fogCollider;
    private ParticleSystem fogFx;

    // HUD
    private float shownHealth = 1f, lagHealth = 1f, lagHoldUntil;
    private float hudAlpha;
    private float felledAt = -99f;
    // built in code (not saved with the scene, or Unity hands back a blank default style)
    [System.NonSerialized] private GUIStyle nameStyle;
    [System.NonSerialized] private GUIStyle bannerStyle;
    private Texture2D bannerTex;

    // ===============================================================

    private void Start()
    {
        BuildFogGate();
        SetFog(false);
        if (boss != null) boss.OnDefeated += Won;
    }

    private void OnDestroy()
    {
        if (boss != null) boss.OnDefeated -= Won;
        if (CheckpointManager.RespawnOverride == (System.Func<GameObject, bool>)RespawnInArena)
            CheckpointManager.RespawnOverride = null;
    }

    private void Update()
    {
        if (boss == null || state == FightState.Won) return;

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
            playerHealth = p.GetComponent<PlayerHealth>();
        }

        if (state == FightState.Waiting)
        {
            if (boss.IsDead) { Won(); return; }

            bool inside = IsInside(player.position) && playerHealth != null && !playerHealth.IsDead() && !DeathScreen.IsShowing;
            if (!inside) { insideSince = -1f; return; }
            if (insideSince < 0f) insideSince = Time.time;
            if (Time.time - insideSince >= startDelay) StartFight();
            return;
        }

        if (boss.IsDead) { Won(); return; }

        // fighting: the player died -> come back here, boss resets
        if (playerHealth != null && playerHealth.IsDead() && !deathHandled)
        {
            deathHandled = true;
            CheckpointManager.KeepFlasksOnRespawn = true;
            CheckpointManager.RespawnOverride = RespawnInArena;
        }
    }

    private bool IsInside(Vector3 p)
    {
        Vector3 d = p - transform.position;
        float y = d.y;
        d.y = 0f;
        return d.magnitude <= radius && Mathf.Abs(y) < 4f;
    }

    private void StartFight()
    {
        state = FightState.Fighting;
        deathHandled = false;
        shownHealth = lagHealth = 1f;
        SetFog(true);
        boss.Wake();
    }

    /// Called by CheckpointManager while the screen is black after "YOU DIED".
    private bool RespawnInArena(GameObject p)
    {
        CheckpointManager.RespawnOverride = null;

        Transform at = playerRespawn != null ? playerRespawn : transform;
        CharacterController cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        p.transform.SetPositionAndRotation(at.position, Quaternion.Euler(0f, at.eulerAngles.y, 0f));
        if (cc != null) cc.enabled = true;

        boss.ResetBoss();
        state = FightState.Waiting;
        deathHandled = false;
        insideSince = -1f;
        return true;
    }

    private void Won()
    {
        if (state == FightState.Won) return;
        state = FightState.Won;
        felledAt = Time.time;
        Invoke("LiftFog", 2.5f);
    }

    private void LiftFog() { SetFog(false); }

    // ===============================================================
    // FOG GATE
    // ===============================================================

    private void BuildFogGate()
    {
        if (fogGate == null) return;

        fogCollider = fogGate.GetComponent<BoxCollider>();
        if (fogCollider == null) fogCollider = fogGate.gameObject.AddComponent<BoxCollider>();
        fogCollider.size = fogSize;
        fogCollider.center = new Vector3(0f, fogSize.y * 0.5f, 0f);

        GameObject go = new GameObject("Fog");
        go.transform.SetParent(fogGate, false);
        go.transform.localPosition = new Vector3(0f, fogSize.y * 0.5f, 0f);
        fogFx = go.AddComponent<ParticleSystem>();
        fogFx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = fogFx.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
        main.startColor = new Color(0.95f, 0.9f, 0.78f, 0.13f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 300;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = fogFx.emission;
        em.rateOverTime = 70f;
        var shape = fogFx.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(fogSize.x, fogSize.y * 0.9f, fogSize.z);
        var vel = fogFx.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        var col = fogFx.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var r = fogFx.GetComponent<ParticleSystemRenderer>();
        if (BossVFX.Assets != null) r.sharedMaterial = BossVFX.Assets.dust;
    }

    private void SetFog(bool on)
    {
        if (fogCollider != null) fogCollider.enabled = on;
        if (fogFx == null) return;
        if (on) { if (!fogFx.isPlaying) fogFx.Play(); }
        else fogFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // ===============================================================
    // BOSS HEALTH BAR (bottom of the screen) + "GREAT ENEMY FELLED"
    // ===============================================================

    private void OnGUI()
    {
        if (boss == null) return;
        if (PauseMenu.IsPaused) return;

        float s = Screen.height / 1080f;
        GameUIStyle ui = GameUIStyle.Get();

        bool showBar = state == FightState.Fighting && boss.Engaged && !boss.IsDead;
        hudAlpha = Mathf.MoveTowards(hudAlpha, showBar ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);

        if (hudAlpha > 0.001f)
        {
            float target = boss.Health01;
            shownHealth = target; // the red part drops at once
            if (lagHealth < target) lagHealth = target;
            if (lagHealth > target)
            {
                if (lagHoldUntil < Time.time - 1f) lagHoldUntil = Time.time + 0.7f;
                if (Time.time > lagHoldUntil) lagHealth = Mathf.MoveTowards(lagHealth, target, Time.deltaTime * 0.35f);
            }
            else lagHoldUntil = 0f;

            float w = Screen.width * 0.56f, h = 15f * s;
            float x = (Screen.width - w) * 0.5f, y = Screen.height - 120f * s;

            if (nameStyle == null)
            {
                nameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter };
                if (ui.titleFont != null) nameStyle.font = ui.titleFont;
            }
            // name centred above the bar
            nameStyle.fontSize = Mathf.RoundToInt(42f * s);
            nameStyle.normal.textColor = new Color(0f, 0f, 0f, 0.6f * hudAlpha);
            GUI.Label(new Rect(x + 2f * s, y - 62f * s + 2f * s, w, 58f * s), boss.displayName, nameStyle);
            nameStyle.normal.textColor = new Color(ui.text.r, ui.text.g, ui.text.b, hudAlpha);
            GUI.Label(new Rect(x, y - 62f * s, w, 58f * s), boss.displayName, nameStyle);

            Texture2D white = Texture2D.whiteTexture;
            GUI.color = new Color(0f, 0f, 0f, 0.7f * hudAlpha);
            GUI.DrawTexture(new Rect(x - 2f * s, y - 2f * s, w + 4f * s, h + 4f * s), white);
            GUI.color = new Color(0.2f, 0.16f, 0.1f, hudAlpha);
            GUI.DrawTexture(new Rect(x, y, w, h), white);
            GUI.color = new Color(0.86f, 0.72f, 0.36f, hudAlpha);                // recent damage (yellow)
            GUI.DrawTexture(new Rect(x, y, w * lagHealth, h), white);
            GUI.color = new Color(0.58f, 0.07f, 0.05f, hudAlpha);                // health (deep red)
            GUI.DrawTexture(new Rect(x, y, w * shownHealth, h), white);
            GUI.color = new Color(1f, 0.45f, 0.35f, 0.35f * hudAlpha);           // thin highlight
            GUI.DrawTexture(new Rect(x, y, w * shownHealth, Mathf.Max(1f, 2f * s)), white);
            // phase lines at 33% and 66%
            GUI.color = new Color(ui.text.r, ui.text.g, ui.text.b, 0.9f * hudAlpha);
            float lw = Mathf.Max(2f, 3f * s);
            GUI.DrawTexture(new Rect(x + w * 0.33f - lw * 0.5f, y - 3f * s, lw, h + 6f * s), white);
            GUI.DrawTexture(new Rect(x + w * 0.66f - lw * 0.5f, y - 3f * s, lw, h + 6f * s), white);

            GUI.color = new Color(ui.accent.r, ui.accent.g, ui.accent.b, 0.55f * hudAlpha);
            GUI.DrawTexture(new Rect(x - 2f * s, y + h + 2f * s, w + 4f * s, 1f), white);
            GUI.color = Color.white;
        }

        // GREAT ENEMY FELLED
        float age = Time.time - felledAt;
        if (age > 1.2f && age < 7f)
        {
            float a = Mathf.Clamp01((age - 1.2f) / 0.8f) * Mathf.Clamp01((7f - age) / 1.2f);
            if (bannerTex == null) bannerTex = BandTexture();
            float bandH = 220f * s;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect(0, Screen.height * 0.5f - bandH * 0.5f, Screen.width, bandH), bannerTex);

            if (bannerStyle == null)
            {
                bannerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                if (ui.titleFont != null) bannerStyle.font = ui.titleFont;
            }
            bannerStyle.fontSize = Mathf.RoundToInt(86f * s * (1f + 0.04f * Mathf.Clamp01((age - 1.2f) / 5f)));
            bannerStyle.normal.textColor = new Color(0.86f, 0.72f, 0.42f, a);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height * 0.5f - 100f * s, Screen.width, 200f * s), "GREAT ENEMY FELLED", bannerStyle);
        }
        GUI.color = Color.white;
    }

    private static Texture2D BandTexture()
    {
        const int h = 128;
        Texture2D t = new Texture2D(1, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < h; i++)
        {
            float v = i / (h - 1f);
            float e = Mathf.Clamp01(Mathf.Min(v, 1f - v) / 0.3f);
            e = e * e * (3f - 2f * e);
            t.SetPixel(0, i, new Color(0f, 0f, 0f, 0.7f * e));
        }
        t.Apply();
        return t;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
        Vector3 c = transform.position;
        for (int i = 0; i < 48; i++)
        {
            float a0 = i / 48f * Mathf.PI * 2f, a1 = (i + 1) / 48f * Mathf.PI * 2f;
            Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius);
        }
        if (playerRespawn != null) { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(playerRespawn.position, 0.5f); }
        if (fogGate != null)
        {
            Gizmos.color = new Color(0.9f, 0.85f, 0.7f, 0.6f);
            Gizmos.matrix = fogGate.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, fogSize.y * 0.5f, 0f), fogSize);
        }
    }
}
