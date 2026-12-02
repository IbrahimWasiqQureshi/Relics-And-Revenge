using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

// Tools > Relics > Build Archer
//   1. builds the "Archer" animator controller from the archer clips
//   2. builds the Arrow projectile prefab (mesh + Ghost-of-Tsushima trail)
//   3. turns the selected character (or "Medieval character") into the archer enemy:
//      bow in the left hand, quiver on the back, nocked arrow in the right hand,
//      collider, NavMeshAgent, lock-on, detection indicator, loot, health bar
//   4. saves it as Assets/Project/Prefabs/Enemys/Archer.prefab
public static class ArcherSetup
{
    const string Root = "Assets/Characters and Animations/archer/";
    const string ClipDir = Root + "archer1/";
    const string ControllerPath = Root + "Archer.controller";
    const string ArrowPrefabPath = "Assets/Project/Prefabs/Enemys/Arrow.prefab";
    const string ArcherPrefabPath = "Assets/Project/Prefabs/Enemys/Archer.prefab";
    const string TrailMatPath = Root + "Arrow Trail.mat";

    // which end of the arrow mesh is the head (checked visually)
    public static bool ArrowTipAtMaxZ = true;
    public const float ArrowLength = 0.85f;
    public const float BowHeight = 1.35f;

    [MenuItem("Tools/Relics/Build Archer")]
    public static void BuildMenu()
    {
        GameObject target = Selection.activeGameObject;
        if (target == null || target.GetComponent<Animator>() == null) target = GameObject.Find("Medieval character");
        if (target == null) target = GameObject.Find("Archer");
        if (target == null) { Debug.LogError("[Archer] select the archer character first"); return; }
        Debug.Log(Build(target));
    }

    public static string Build(GameObject archer)
    {
        var log = new System.Text.StringBuilder();
        AnimatorController ctrl = BuildController(log);
        GameObject arrowPrefab = BuildArrowPrefab(log);
        SetupCharacter(archer, ctrl, arrowPrefab, log);
        return log.ToString();
    }

    // ------------------------------------------------------------------
    public static AnimationClip Clip(string name)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ClipDir + "Medieval character@" + name + ".fbx"))
        {
            AnimationClip c = o as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview")) return c;
        }
        Debug.LogError("[Archer] clip missing: " + name);
        return null;
    }

    static AnimatorController BuildController(System.Text.StringBuilder log)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        c.AddParameter("Move", AnimatorControllerParameterType.Float);
        c.AddParameter("Aim", AnimatorControllerParameterType.Bool);
        c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        c.AddParameter("Draw", AnimatorControllerParameterType.Trigger);
        c.AddParameter("Release", AnimatorControllerParameterType.Trigger);
        c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = c.layers[0].stateMachine;

        BlendTree tree;
        AnimatorState loco = c.CreateBlendTreeInController("Locomotion", out tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Move";
        tree.useAutomaticThresholds = false;
        tree.AddChild(Clip("Standing Aim Walk Back"), -1f);
        tree.AddChild(Clip("Standing Idle 02 Looking"), 0f);
        tree.AddChild(Clip("Standing Aim Walk Forward"), 1f);
        sm.defaultState = loco;
        loco.writeDefaultValues = true;

        AnimatorState draw = sm.AddState("Draw Arrow", new Vector3(300, 0, 0)); draw.motion = Clip("Standing Draw Arrow");
        AnimatorState aim = sm.AddState("Aim", new Vector3(550, 0, 0)); aim.motion = Clip("Standing Aim Overdraw");
        AnimatorState rel = sm.AddState("Release", new Vector3(550, 120, 0)); rel.motion = Clip("Standing Aim Recoil");
        AnimatorState hit = sm.AddState("Hit", new Vector3(300, 220, 0)); hit.motion = Clip("Standing React Large From Front");
        AnimatorState death = sm.AddState("Death", new Vector3(300, 320, 0)); death.motion = Clip("Standing Death Right 02");

        // locomotion -> draw
        var t = loco.AddTransition(draw); t.hasExitTime = false; t.duration = 0.15f; t.AddCondition(AnimatorConditionMode.If, 0, "Draw");
        // draw -> aim (once the arrow is on the string)
        t = draw.AddTransition(aim); t.hasExitTime = false; t.duration = 0.15f; t.AddCondition(AnimatorConditionMode.If, 0, "Aim");
        t = draw.AddTransition(rel); t.hasExitTime = false; t.duration = 0.08f; t.AddCondition(AnimatorConditionMode.If, 0, "Release");
        // aim -> release / cancel
        t = aim.AddTransition(rel); t.hasExitTime = false; t.duration = 0.05f; t.AddCondition(AnimatorConditionMode.If, 0, "Release");
        t = aim.AddTransition(loco); t.hasExitTime = false; t.duration = 0.25f; t.AddCondition(AnimatorConditionMode.IfNot, 0, "Aim");
        // release -> locomotion
        t = rel.AddTransition(loco); t.hasExitTime = true; t.exitTime = 0.85f; t.duration = 0.2f;
        // hit (from anywhere)
        var at = sm.AddAnyStateTransition(hit); at.hasExitTime = false; at.duration = 0.08f; at.canTransitionToSelf = true;
        at.AddCondition(AnimatorConditionMode.If, 0, "Hit"); at.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
        t = hit.AddTransition(loco); t.hasExitTime = true; t.exitTime = 0.8f; t.duration = 0.2f;
        // death
        at = sm.AddAnyStateTransition(death); at.hasExitTime = false; at.duration = 0.15f; at.canTransitionToSelf = false;
        at.AddCondition(AnimatorConditionMode.If, 0, "Dead");

        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        log.Append("controller ok; walk fwd avg speed " + Clip("Standing Aim Walk Forward").averageSpeed.magnitude.ToString("F2")
                   + " back " + Clip("Standing Aim Walk Back").averageSpeed.magnitude.ToString("F2") + "\n");
        return c;
    }

    // ------------------------------------------------------------------
    static Mesh ArrowMesh(out Material mat)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "bow and arrows/source/bowarrow1.fbx");
        foreach (MeshFilter mf in asset.GetComponentsInChildren<MeshFilter>(true))
            if (mf.name == "Cylinder") { mat = mf.GetComponent<MeshRenderer>().sharedMaterial; return mf.sharedMesh; }
        mat = null; return null;
    }

    /// An arrow model whose root sits at the arrow head, pointing along +Z.
    public static GameObject MakeArrowVisual(string name)
    {
        Material mat;
        Mesh mesh = ArrowMesh(out mat);
        var root = new GameObject(name);
        var vis = new GameObject("Mesh");
        vis.transform.SetParent(root.transform, false);
        vis.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = vis.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Bounds b = mesh.bounds;
        float s = ArrowLength / b.size.z;
        vis.transform.localScale = new Vector3(s * 1.5f, s * 1.5f, s);   // a bit thicker so it reads at distance
        if (ArrowTipAtMaxZ)
        {
            vis.transform.localRotation = Quaternion.identity;
            vis.transform.localPosition = new Vector3(-b.center.x * s * 1.5f, -b.center.y * s * 1.5f, -b.max.z * s);
        }
        else
        {
            vis.transform.localRotation = Quaternion.Euler(0, 180, 0);
            vis.transform.localPosition = new Vector3(b.center.x * s * 1.5f, -b.center.y * s * 1.5f, b.min.z * s);
        }
        return root;
    }

    static Material TrailMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(TrailMatPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
            AssetDatabase.CreateAsset(m, TrailMatPath);
        }
        m.shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        m.mainTexture = StreakTexture();
        m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.75f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // soft across the width, solid along the length (so the whole streak shows)
    static Texture2D StreakTexture()
    {
        const string path = Root + "Arrow Streak.png";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex != null) return tex;
        var t = new Texture2D(8, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++)
        {
            float v = Mathf.Abs(y / 63f - 0.5f) * 2f;          // 0 centre, 1 edge
            float a = Mathf.Pow(Mathf.Clamp01(1f - v), 1.8f);
            for (int x = 0; x < 8; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static GameObject BuildArrowPrefab(System.Text.StringBuilder log)
    {
        GameObject go = MakeArrowVisual("Arrow");
        var proj = go.AddComponent<ArrowProjectile>();
        proj.bloodPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Effects/BloodHitFX FIXED Variant.prefab");

        // Ghost of Tsushima style streak: long, thin, pale, fading out behind the arrow
        var trailGo = new GameObject("Trail");
        trailGo.transform.SetParent(go.transform, false);
        trailGo.transform.localPosition = new Vector3(0, 0, -ArrowLength * 0.55f);
        var tr = trailGo.AddComponent<TrailRenderer>();
        tr.sharedMaterial = TrailMaterial();
        tr.time = 0.6f;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = 1f;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.25f, 0.05f), new Keyframe(1f, 0.005f));
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.98f, 0.94f), 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.88f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.35f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.alignment = LineAlignment.View;
        tr.numCapVertices = 2;
        tr.emitting = false;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, ArrowPrefabPath);
        Object.DestroyImmediate(go);
        log.Append("arrow prefab ok\n");
        return prefab;
    }

    // ------------------------------------------------------------------
    /// Solid colliders on the bow and the bow arm, so the player can't walk through them.
    public static void AddBodyBlockers(GameObject a, GameObject bow)
    {
        Animator an = a.GetComponent<Animator>();
        int layer = a.layer;
        Kill(a.transform, "Blocker");

        // the bow: a thin capsule along its limbs (bow root space, measured from the mesh)
        var bb = new GameObject("Blocker");
        bb.layer = layer;
        bb.transform.SetParent(bow.transform, false);
        var bc = bb.AddComponent<CapsuleCollider>();
        bc.direction = 1;
        bc.center = new Vector3(0.25f, 0.644f, -1.613f);
        bc.height = 3.9f;
        bc.radius = 0.35f;

        // the left (bow) arm: upper arm + forearm
        AddLimb(an, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.08f, layer);
        AddLimb(an, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.07f, layer);
        AddLimb(an, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.08f, layer);
        AddLimb(an, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.07f, layer);
    }

    static void AddLimb(Animator an, HumanBodyBones from, HumanBodyBones to, float radius, int layer)
    {
        Transform a = an.GetBoneTransform(from), b = an.GetBoneTransform(to);
        if (a == null || b == null) return;
        var go = new GameObject("Blocker");
        go.layer = layer;
        go.transform.SetParent(a, false);
        Vector3 local = a.InverseTransformPoint(b.position);
        go.transform.localPosition = local * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, local.normalized);
        var c = go.AddComponent<CapsuleCollider>();
        float sc = a.lossyScale.x;
        c.direction = 1;
        c.radius = radius / sc;
        c.height = local.magnitude + radius * 2f / sc;
    }

    static T Ensure<T>(GameObject g) where T : Component
    {
        T c = g.GetComponent<T>();
        return c != null ? c : g.AddComponent<T>();
    }

    static void Kill(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name && t != parent) Object.DestroyImmediate(t.gameObject);
    }

    static Vector3 Palm(Animator an, bool left)
    {
        Transform hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Transform mid = an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        return mid != null ? Vector3.Lerp(hand.position, mid.position, 0.6f) : hand.position;
    }

    struct LocalPose { public Vector3 p; public Quaternion r; }
    static LocalPose ToLocal(Transform parent, Vector3 worldPos, Quaternion worldRot)
    {
        return new LocalPose { p = parent.InverseTransformPoint(worldPos), r = Quaternion.Inverse(parent.rotation) * worldRot };
    }

    static void SetupCharacter(GameObject a, AnimatorController ctrl, GameObject arrowPrefab, System.Text.StringBuilder log)
    {
        if (PrefabUtility.IsPartOfPrefabInstance(a)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(a), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        a.name = "Archer";
        Animator an = a.GetComponent<Animator>();
        an.runtimeAnimatorController = ctrl;
        an.applyRootMotion = false;
        an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        Transform L = an.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform R = an.GetBoneTransform(HumanBodyBones.RightHand);
        Transform spine = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest);
        Kill(a.transform, "Archer Bow"); Kill(a.transform, "Archer Quiver"); Kill(a.transform, "Nocked Arrow");
        Kill(a.transform, "Arrow Spawn"); Kill(a.transform, "Lock Point"); Kill(a.transform, "EnemyHealthCanvasArcher");

        // ---- poses: sample aim pose for the bow + nocked arrow, idle pose for the quiver
        Vector3 savedPos = a.transform.position; Quaternion savedRot = a.transform.rotation;
        LocalPose bowPose, nockPose, quiverPose;
        Vector3 spawnLocal;
        GameObject bowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "bow and arrows/source/bowarrow1.fbx");
        GameObject quiverAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "quiver-for-arrows/source/Quiver.fbx");
        float bowScale = BowHeight / 4.039f;
        Vector3 bowGripLocal = new Vector3(-0.03f, 0.644f, -1.613f);   // bow root space (measured)

        AnimationMode.StartAnimationMode();
        try
        {
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(a, Clip("Standing Aim Overdraw"), 0.2f);
            AnimationMode.EndSampling();

            Vector3 lp = Palm(an, true), rp = Palm(an, false);
            Vector3 shoot = (lp - rp).normalized;
            Vector3 up = Vector3.ProjectOnPlane(a.transform.up, shoot).normalized;
            up = Quaternion.AngleAxis(-12f, shoot) * up;                       // slight cant like a real archer
            // bow: +X (string side) toward the archer, Y along the limbs
            Vector3 bx = -shoot;
            Quaternion bowRot = Quaternion.LookRotation(Vector3.Cross(bx, up), up);
            Vector3 bowPos = lp - bowRot * (bowGripLocal * bowScale);
            bowPose = ToLocal(L, bowPos, bowRot);

            Vector3 tip = rp + shoot * (ArrowLength - 0.05f) + up * 0.045f + a.transform.right * 0.03f;   // rests on top of the bow hand
            nockPose = ToLocal(R, tip, Quaternion.LookRotation(shoot, up));
            spawnLocal = a.transform.InverseTransformPoint(lp + shoot * 0.3f);

            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(a, Clip("Standing Idle 02 Looking"), 0f);
            AnimationMode.EndSampling();
            Vector3 fwd = a.transform.forward, right = a.transform.right;
            Vector3 qUp = (Vector3.up * Mathf.Cos(22f * Mathf.Deg2Rad) + right * Mathf.Sin(22f * Mathf.Deg2Rad)).normalized;
            Vector3 qCenter = spine.position - fwd * 0.2f + right * 0.04f - Vector3.up * 0.08f;
            quiverPose = ToLocal(spine, qCenter, Quaternion.LookRotation(-fwd, qUp));
        }
        finally { AnimationMode.StopAnimationMode(); }
        a.transform.position = savedPos; a.transform.rotation = savedRot;

        // ---- bow
        var bow = (GameObject)Object.Instantiate(bowAsset);
        bow.name = "Archer Bow";
        Object.DestroyImmediate(bow.transform.Find("Cylinder").gameObject);
        bow.transform.SetParent(L, false);
        bow.transform.localScale = Vector3.one * bowScale / L.lossyScale.x;
        bow.transform.localRotation = bowPose.r;
        bow.transform.localPosition = bowPose.p;
        foreach (var r in bow.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.updateWhenOffscreen = true; }

        // ---- nocked arrow
        GameObject nock = MakeArrowVisual("Nocked Arrow");
        nock.transform.SetParent(R, false);
        nock.transform.localScale = Vector3.one / R.lossyScale.x;
        nock.transform.localPosition = nockPose.p;
        nock.transform.localRotation = nockPose.r;
        nock.SetActive(false);

        // ---- quiver (centre of its mesh on the back) + a few arrows in it
        var quiverHolder = new GameObject("Archer Quiver");
        quiverHolder.transform.SetParent(spine, false);
        quiverHolder.transform.localPosition = quiverPose.p;
        quiverHolder.transform.localRotation = quiverPose.r;
        quiverHolder.transform.localScale = Vector3.one / spine.lossyScale.x;
        var q = (GameObject)Object.Instantiate(quiverAsset);
        q.name = "Quiver Model";
        q.transform.SetParent(quiverHolder.transform, false);
        q.transform.localScale = Vector3.one * 0.9f;
        Bounds qb = q.GetComponentInChildren<Renderer>().bounds;
        q.transform.position += quiverHolder.transform.position - qb.center;
        float qh = 0.72f * 0.9f;
        for (int i = 0; i < 5; i++)
        {
            GameObject qa = MakeArrowVisual("Quiver Arrow");
            qa.transform.SetParent(quiverHolder.transform, false);
            float ox = (i - 2) * 0.018f, oz = (i % 2 == 0 ? 0.01f : -0.01f);
            qa.transform.localPosition = new Vector3(ox, -qh * 0.5f + 0.08f, oz);
            qa.transform.localRotation = Quaternion.Euler(90f + (i - 2) * 2f, 0, (i - 2) * 3f);   // head down
        }

        // ---- spawn point, lock point
        var spawn = new GameObject("Arrow Spawn").transform;
        spawn.SetParent(a.transform, false);
        spawn.localPosition = spawnLocal;
        var lockPt = new GameObject("Lock Point").transform;
        lockPt.SetParent(spine, false);
        lockPt.localPosition = Vector3.zero;

        AddBodyBlockers(a, bow);

        // ---- physics / nav
        a.tag = "Enemy";
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) a.layer = enemyLayer;
        var cap = Ensure<CapsuleCollider>(a);
        cap.radius = 0.38f; cap.height = 1.85f; cap.center = new Vector3(0, 0.92f, 0); cap.isTrigger = false;
        var rb = Ensure<Rigidbody>(a);
        rb.isKinematic = true; rb.useGravity = false;
        var agent = Ensure<NavMeshAgent>(a);
        agent.radius = 0.35f; agent.height = 1.85f; agent.angularSpeed = 0f; agent.acceleration = 10f;

        var lockOn = Ensure<LockOnTarget>(a);
        lockOn.targetPoint = lockPt;
        lockOn.maxLockRange = 10f;     // archers: lock-on only in close fighting
        var ind = Ensure<EnemyDetectionIndicator>(a);
        var so = new SerializedObject(ind);
        var pm = so.FindProperty("matchEnemyAIRange"); if (pm != null) pm.boolValue = false;
        var pr = so.FindProperty("alertRange"); if (pr != null) pr.floatValue = 30f;
        so.ApplyModifiedPropertiesWithoutUndo();
        if (a.GetComponent<EnemyLoot>() == null) a.AddComponent<EnemyLoot>();

        // ---- health bar (copy of the knight's)
        GameObject knight = GameObject.Find("Knight");
        Transform kbar = knight != null ? knight.transform.Find("EnemyHealthCanvasKnight") : null;
        if (kbar != null)
        {
            var bar = Object.Instantiate(kbar.gameObject, a.transform);
            bar.name = "EnemyHealthCanvasArcher";
            bar.transform.localPosition = new Vector3(0, 2.05f, 0);
            bar.transform.localRotation = Quaternion.identity;
            bar.transform.localScale = kbar.localScale;
        }
        else log.Append("WARNING: no Knight health bar found to copy\n");

        // ---- brain
        var ae = Ensure<ArcherEnemy>(a);
        ae.arrowPrefab = arrowPrefab.GetComponent<ArrowProjectile>();
        ae.bow = bow.transform;
        ae.nockedArrow = nock.transform;
        ae.arrowSpawn = spawn;
        ae.sightBlockers = LayerMask.GetMask("Default");
        float fwdSpeed = Clip("Standing Aim Walk Forward").averageSpeed.magnitude;
        float backSpeed = Clip("Standing Aim Walk Back").averageSpeed.magnitude;
        if (fwdSpeed > 0.3f) ae.walkSpeed = fwdSpeed;
        if (backSpeed > 0.3f) ae.backSpeed = backSpeed;

        EditorUtility.SetDirty(a);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(a.scene);

        System.IO.Directory.CreateDirectory("Assets/Project/Prefabs/Enemys");
        PrefabUtility.SaveAsPrefabAssetAndConnect(a, ArcherPrefabPath, InteractionMode.AutomatedAction);
        log.Append("archer ok at " + a.transform.position + " scale " + a.transform.lossyScale + " spawn " + spawnLocal.ToString("F2") + "\n");
    }
}
