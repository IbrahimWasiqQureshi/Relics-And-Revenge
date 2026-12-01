using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// =====================================================================
// Tools > Relics > Build Lord Commander Boss
//
// 1. effect materials + Resources/BossVFXAssets
// 2. the "Lord Commander" animator (idle, locomotion blend tree, roar,
//    taunt, stagger, death and 9 attacks)
// 3. in the open scene: turns "Boss 1" into the Lord Commander (removes
//    the old BossController / BossHealth / health canvas) and builds the
//    arena (fight trigger, respawn point, fog gate)
// Safe to run again.
// =====================================================================

public static class LordCommanderSetup
{
    const string Anim = "Assets/Characters and Animations/Boss 1/animations/";
    const string Knight = "Assets/Characters and Animations/Gate Knight/Animations/";
    const string Paladin = "Assets/Characters and Animations/Player/Animations/Paladin WProp J Nordstrom@";
    const string ControllerPath = "Assets/Characters and Animations/Boss 1/animations/Lord Commander.controller";

    [MenuItem("Tools/Relics/Build Lord Commander Boss")]
    public static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        var log = new System.Text.StringBuilder();
        BuildVfxAssets(log);
        AnimatorController ctrl = BuildController(log);
        SetupScene(ctrl, log);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // ---------------------------------------------------------------

    static void BuildVfxAssets(System.Text.StringBuilder log)
    {
        const string dir = "Assets/Project/VFX/Boss";
        if (!AssetDatabase.IsValidFolder("Assets/Project/VFX")) AssetDatabase.CreateFolder("Assets/Project", "VFX");
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Project/VFX", "Boss");

        Texture2D particle = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        Material glow = MakeMat(dir + "/Boss Glow.mat", "Legacy Shaders/Particles/Additive", particle);
        Material dust = MakeMat(dir + "/Boss Dust.mat", "Legacy Shaders/Particles/Alpha Blended", particle);

        const string path = "Assets/Project/Resources/BossVFXAssets.asset";
        BossVFXAssets a = AssetDatabase.LoadAssetAtPath<BossVFXAssets>(path);
        if (a == null) { a = ScriptableObject.CreateInstance<BossVFXAssets>(); AssetDatabase.CreateAsset(a, path); }
        a.glow = glow;
        a.dust = dust;
        EditorUtility.SetDirty(a);
        log.AppendLine("VFX assets ok");
    }

    static Material MakeMat(string path, string shader, Texture2D tex)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = Shader.Find(shader);
        m.mainTexture = tex;
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", shader.Contains("Additive") ? new Color(0.62f, 0.62f, 0.62f, 0.62f) : new Color(0.5f, 0.5f, 0.5f, 0.5f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------

    static AnimationClip Clip(string fbx, string name)
    {
        AnimationClip first = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(fbx))
        {
            AnimationClip c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__preview")) continue;
            if (first == null) first = c;
            if (name == null || c.name == name) return c;
        }
        if (first == null) Debug.LogWarning("Lord Commander: clip not found in " + fbx);
        return first;
    }

static AnimatorController BuildController(System.Text.StringBuilder log)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("MoveY", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Action", AnimatorControllerParameterType.Int);
        ctrl.AddParameter("DoAction", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Roar", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Taunt", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Flinch", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Stagger", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        sm.anyStatePosition = new Vector3(520, -320, 0);
        sm.entryPosition = new Vector3(40, -80, 0);

        AnimatorState idle = Add(sm, "Throne Idle", Clip(Anim + "Standing Idle Looking Ver. 2.fbx", null), new Vector2(250, -200));
        sm.defaultState = idle;

        // locomotion: 2D directional (MoveX side, MoveY forward: 1 walk, 2 run, -1 back)
        BlendTree tree;
        AnimatorState loco = ctrl.CreateBlendTreeInController("Locomotion", out tree, 0);
        tree.blendType = BlendTreeType.FreeformDirectional2D;
        tree.blendParameter = "MoveX";
        tree.blendParameterY = "MoveY";
        tree.AddChild(Clip(Knight + "Knight@Great Sword Idle.fbx", null), new Vector2(0f, 0f));
        tree.AddChild(Clip(Anim + "Skin_3@Standing Walk Forward.fbx", null), new Vector2(0f, 1f));
        tree.AddChild(Clip(Anim + "Skin_3@Run With Sword.fbx", null), new Vector2(0f, 2f));
        tree.AddChild(Clip(Anim + "Skin_3@Standing Walk Back.fbx", null), new Vector2(0f, -1f));
        tree.AddChild(Clip(Paladin + "Jog Strafe Left.fbx", null), new Vector2(-1f, 0f));
        tree.AddChild(Clip(Paladin + "Jog Strafe Right.fbx", null), new Vector2(1f, 0f));
        Move(sm, loco, new Vector2(250, 40));

        // reactions (Any State -> reaction -> back to Locomotion)
        AnimatorState roar = Add(sm, "Roar", Clip(Anim + "Skin_3@Standing Taunt Battlecry.fbx", null), new Vector2(560, -200));
        AnimatorState taunt = Add(sm, "Taunt", Clip(Anim + "Standing Taunt Chest Thump.fbx", null), new Vector2(560, -140));
        AnimatorState hit = Add(sm, "Hit", Clip(Anim + "Skin_3@Great Sword Impact.fbx", null), new Vector2(560, -80));
        AnimatorState stagger = Add(sm, "Stagger", Clip(Anim + "Standing React Large Gut.fbx", null), new Vector2(560, -20));
        AnimatorState death = Add(sm, "Death", Clip(Anim + "Skin_3@Two Handed Sword Death.fbx", null), new Vector2(560, 60));

        FromIdle(idle, roar, "Roar");
        FromAny(sm, roar, "Roar", 0.25f);
        FromAny(sm, taunt, "Taunt", 0.25f);
        FromAny(sm, hit, "Hit", 0.08f);
        FromAny(sm, stagger, "Stagger", 0.08f);
        AnimatorStateTransition d = sm.AddAnyStateTransition(death);
        d.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        d.duration = 0.15f;
        d.canTransitionToSelf = false;

        foreach (AnimatorState s in new[] { roar, taunt, hit, stagger }) BackToLoco(s, loco, 0.92f);

        // attacks: Any State (DoAction + Action == id) -> attack -> Locomotion
        string[,] attacks = {
            { "Slash", Anim + "Skin_3@Great Sword Slash.fbx" },
            { "ComboA", Anim + "Skin_3@Standing Melee Combo Attack Ver. 2.fbx" },
            { "ComboB", Anim + "Standing Melee Combo Attack Ver. 3.fbx" },
            { "Overhead", Knight + "Knight@Standing Melee Attack Downward.fbx" },
            { "LeapSlam", Anim + "Skin_3@Standing Melee Run Jump Attack.fbx" },
            { "Spin", Knight + "Knight@Standing Melee Attack 360 High.fbx" },
            { "Sweep", Knight + "Knight@Standing Melee Attack 360 Low.fbx" },
            { "ComboC", Knight + "Knight@Standing Melee Combo Attack Ver. 1.fbx" },
            { "Backstep", Anim + "Skin_3@Jump.fbx" } };
        for (int i = 0; i < attacks.GetLength(0); i++)
        {
            string name = attacks[i, 0];
            AnimatorState a = Add(sm, name, Clip(attacks[i, 1], null), new Vector2(880, -260 + i * 60));
            AnimatorStateTransition t = sm.AddAnyStateTransition(a);
            t.AddCondition(AnimatorConditionMode.If, 0f, "DoAction");
            t.AddCondition(AnimatorConditionMode.Equals, LordCommanderBoss.ActionId(name), "Action");
            t.duration = 0.12f;
            t.hasExitTime = false;
            t.canTransitionToSelf = false;
            BackToLoco(a, loco, 0.94f);
        }

        // layer 2: torso flinch (spine + head only, so his sword arm keeps swinging)
        AvatarMask mask = UpperBodyMask();
        ctrl.AddLayer("Flinch");
        AnimatorControllerLayer[] layers = ctrl.layers;
        layers[1].avatarMask = mask;
        layers[1].defaultWeight = 0f;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        ctrl.layers = layers;
        AnimatorStateMachine fsm = ctrl.layers[1].stateMachine;
        AnimatorState empty = fsm.AddState("Empty", new Vector3(250, 0, 0));
        empty.writeDefaultValues = false;
        fsm.defaultState = empty;
        AnimatorState flinch = fsm.AddState("Flinch", new Vector3(250, 100, 0));
        flinch.motion = Clip(Anim + "Skin_3@Sword And Shield Impact.fbx", null);
        flinch.writeDefaultValues = false;
        AnimatorStateTransition ft = fsm.AddAnyStateTransition(flinch);
        ft.AddCondition(AnimatorConditionMode.If, 0f, "Flinch");
        ft.duration = 0.05f;
        ft.canTransitionToSelf = true;
        AnimatorStateTransition fb = flinch.AddTransition(empty);
        fb.hasExitTime = true;
        fb.exitTime = 0.8f;
        fb.duration = 0.2f;

        EditorUtility.SetDirty(ctrl);
        log.AppendLine("Animator: " + ControllerPath + " (" + sm.states.Length + " states, transitions + flinch layer)");
        return ctrl;
    }

    static void FromIdle(AnimatorState from, AnimatorState to, string trigger)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        t.hasExitTime = false;
        t.duration = 0.25f;
    }

    static void FromAny(AnimatorStateMachine sm, AnimatorState to, string trigger, float duration)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        t.duration = duration;
        t.hasExitTime = false;
        t.canTransitionToSelf = false;
    }

    static void BackToLoco(AnimatorState from, AnimatorState loco, float exitTime)
    {
        AnimatorStateTransition t = from.AddTransition(loco);
        t.hasExitTime = true;
        t.exitTime = exitTime;
        t.duration = 0.2f;
    }

    static AvatarMask UpperBodyMask()
    {
        const string path = "Assets/Characters and Animations/Boss 1/animations/Lord Commander Flinch Mask.mask";
        AvatarMask m = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        if (m == null) { m = new AvatarMask(); AssetDatabase.CreateAsset(m, path); }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
        m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
        m.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
        EditorUtility.SetDirty(m);
        return m;
    }

    static AnimatorState Add(AnimatorStateMachine sm, string name, Motion m, Vector2 pos)
    {
        AnimatorState s = sm.AddState(name, new Vector3(pos.x, pos.y, 0f));
        s.motion = m;
        s.writeDefaultValues = true;
        return s;
    }

    static void Move(AnimatorStateMachine sm, AnimatorState state, Vector2 pos)
    {
        ChildAnimatorState[] states = sm.states;
        for (int i = 0; i < states.Length; i++)
            if (states[i].state == state) states[i].position = new Vector3(pos.x, pos.y, 0f);
        sm.states = states;
    }

    // ---------------------------------------------------------------

    static void SetupScene(AnimatorController ctrl, System.Text.StringBuilder log)
    {
        GameObject boss = GameObject.Find("Boss 1");
        if (boss == null) { log.AppendLine("No 'Boss 1' in this scene - scene part skipped."); return; }

        // old scripts off the boss
        foreach (string n in new[] { "BossController", "BossHealth", "QuestEventOnDeath" })
        {
            Component c = boss.GetComponent(n);
            if (c != null) Object.DestroyImmediate(c);
        }
        Transform oldCanvas = boss.transform.Find("BossHealthCanvas");
        if (oldCanvas != null) Object.DestroyImmediate(oldCanvas.gameObject);

        // sword
        Transform sword = null;
        foreach (Transform t in boss.GetComponentsInChildren<Transform>(true))
            if (t.name == "Sword_Skin_3") sword = t;
        Vector3 hilt = Vector3.zero, tip = Vector3.up;
        if (sword != null)
        {
            Component oldWeapon = sword.GetComponent("BossWeaponCollider");
            BoxCollider box = sword.GetComponent<BoxCollider>();
            Vector3 boxCenter = box != null ? box.center : Vector3.zero;
            Vector3 size = box != null ? box.size : Vector3.one;
            if (oldWeapon != null) Object.DestroyImmediate(oldWeapon);
            if (box != null) box.enabled = false;
            Transform oldTrail = sword.Find("sword trail (1)");
            if (oldTrail != null) oldTrail.gameObject.SetActive(false);

            // blade = longest axis of the old collider box
            Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            float half = Vector3.Scale(size, axis).magnitude * 0.5f;
            Vector3 e1 = boxCenter + axis * half, e2 = boxCenter - axis * half;
            Vector3 handLocal = sword.InverseTransformPoint(sword.parent.position);
            bool e1IsHilt = (e1 - handLocal).sqrMagnitude < (e2 - handLocal).sqrMagnitude;
            hilt = e1IsHilt ? e1 : e2;
            tip = e1IsHilt ? e2 : e1;
        }

        // lock-on point
        LockOnTarget lockOn = boss.GetComponent<LockOnTarget>();
        if (lockOn == null) lockOn = boss.AddComponent<LockOnTarget>();
        lockOn.isBoss = true;
        if (boss.GetComponent<BossLockOnDot>() == null) boss.AddComponent<BossLockOnDot>();
        // the lock point rides on the chest bone, so the dot / camera follow the body
        // (lunges, staggers, the death fall) instead of floating at a fixed height
        Transform lp = null;
        foreach (Transform t in boss.GetComponentsInChildren<Transform>(true))
            if (t.name == "Lock Point") lp = t;
        if (lp == null) lp = new GameObject("Lock Point").transform;
        Animator bodyAnim = boss.GetComponent<Animator>();
        Transform chest = bodyAnim != null && bodyAnim.isHuman ? bodyAnim.GetBoneTransform(HumanBodyBones.Chest) : null;
        if (chest == null && bodyAnim != null && bodyAnim.isHuman) chest = bodyAnim.GetBoneTransform(HumanBodyBones.Spine);
        if (chest != null)
        {
            lp.SetParent(chest, false);
            lp.localPosition = Vector3.zero;
        }
        else
        {
            lp.SetParent(boss.transform, false);
            lp.localPosition = new Vector3(0f, 1.3f, 0f);
        }
        lockOn.targetPoint = lp;

        LordCommanderBoss lc = boss.GetComponent<LordCommanderBoss>();
        if (lc == null) lc = boss.AddComponent<LordCommanderBoss>();
        lc.sword = sword;
        lc.bladeHilt = hilt;
        lc.bladeTip = tip;
        lc.attacks = LordCommanderBoss.DefaultAttacks();
        EditorUtility.SetDirty(lc);

        Animator an = boss.GetComponent<Animator>();
        an.runtimeAnimatorController = ctrl;
        an.applyRootMotion = true;
        an.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // hurtbox: covers the whole body (the old capsule was thin and sat too low)
        CapsuleCollider body = boss.GetComponent<CapsuleCollider>();
        if (body != null) { body.radius = 0.48f; body.height = 2.0f; body.center = new Vector3(0f, 1.0f, 0f); }

        NavMeshAgent agent = boss.GetComponent<NavMeshAgent>();
        agent.radius = 0.5f;
        agent.stoppingDistance = 2.2f;

        // arena
        Vector3 center = new Vector3(199.5f, boss.transform.position.y, -151.5f);
        GameObject arena = GameObject.Find("Boss Arena - Lord Commander");
        if (arena == null) arena = new GameObject("Boss Arena - Lord Commander");
        arena.transform.position = Ground(center);
        BossArena ba = arena.GetComponent<BossArena>();
        if (ba == null) ba = arena.AddComponent<BossArena>();
        ba.boss = lc;
        ba.radius = 11f;

        Transform spawn = arena.transform.Find("Player Respawn");
        if (spawn == null) { spawn = new GameObject("Player Respawn").transform; spawn.SetParent(arena.transform, false); }
        spawn.position = Ground(new Vector3(190.5f, center.y, -151.5f));
        spawn.rotation = Quaternion.Euler(0f, 90f, 0f);
        ba.playerRespawn = spawn;

        Transform fog = arena.transform.Find("Fog Gate");
        if (fog == null) { fog = new GameObject("Fog Gate").transform; fog.SetParent(arena.transform, false); }
        fog.position = Ground(new Vector3(187.4f, center.y, -151.5f));
        fog.rotation = Quaternion.identity;
        ba.fogGate = fog;
        ba.fogSize = new Vector3(0.6f, 6f, 9f);
        EditorUtility.SetDirty(ba);

        EditorSceneManager.MarkSceneDirty(boss.scene);
        log.AppendLine("Scene: Boss 1 -> Lord Commander (blade " + hilt + " -> " + tip + "), arena at " + arena.transform.position);
    }

    static Vector3 Ground(Vector3 p)
    {
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 10f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
        NavMeshHit nh;
        if (NavMesh.SamplePosition(p, out nh, 3f, NavMesh.AllAreas)) return nh.position;
        return p;
    }
}
