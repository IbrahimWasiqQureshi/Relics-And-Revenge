using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class LockOnManager : MonoBehaviour
{
    [Header("Player")]
    public Transform player;
    public Animator playerAnimator;
    public Camera playerCamera;

    [Header("Lock-On Settings")]
    public float detectionRange = 15f;
    public float maxLockDistance = 20f;

    [Header("Target Selection")]
    [Range(1f, 30f)]
    public float aimAngle = 10f;
    public LayerMask aimLayers = ~0;
    public KeyCode lockOnKey = KeyCode.Tab;

    [Header("Target Dot")]
    public GameObject targetDotPrefab;

    [Header("Target Outline")]
    [Tooltip("Old white / red outline (no longer used: replaced by the souls-style lock-on dot).")]
    [HideInInspector] public bool useOutline = false;

    [Header("Lock-On Dot (souls style)")]
    [Tooltip("Soft white dot on the enemy you're aiming at; turns red when locked on.")]
    public bool showDot = true;
    public float dotCoreSize = 16f;      // px at 1080p
    public float dotGlowSize = 58f;      // soft blurred ring around it
    public Color dotSelectedColor = new Color(1f, 1f, 1f, 0.95f);
    public Color dotLockedColor = new Color(1f, 0.16f, 0.12f, 1f);

    private Dictionary<LockOnTarget, LockOnOutline> outlines =
        new Dictionary<LockOnTarget, LockOnOutline>();

    private List<LockOnTarget> outlineScratch =
        new List<LockOnTarget>();

    [Range(0f, 0.5f)]
    public float screenEdgePadding = 0.05f;

    [Header("Current Target")]
    public LockOnTarget currentTarget;

    [Header("Debug")]
    public List<LockOnTarget> availableTargets =
        new List<LockOnTarget>();

    private List<LockOnTarget> visibleTargets =
        new List<LockOnTarget>();

    private Dictionary<LockOnTarget, GameObject> targetDots =
        new Dictionary<LockOnTarget, GameObject>();

    public bool IsLockedOn { get; private set; }

    private int selectedTargetIndex = -1;


    // =========================================================
    // UPDATE
    // =========================================================

    private void Update()
    {
        // Follow whichever player is actually active (Player / Player 2 swap at runtime).
        if (player == null || !player.gameObject.activeInHierarchy)
            ResolveActivePlayer();

        if (player == null || playerCamera == null)
            return;

        // FIRST:
        // Clean up dots belonging to destroyed enemies.
        CleanupDestroyedTargets();

        FindVisibleTargets();

        UpdateTargetDots();

        HandleTargetSelection();

        HandleLockOn();

        CheckCurrentTarget();

        // old outline system removed: the lock-on dot (OnGUI below) replaces it
    }

    /// <summary>Finds the active object tagged Player and switches lock-on to it.</summary>
    private void ResolveActivePlayer()
    {
        GameObject active = GameObject.FindGameObjectWithTag("Player"); // only returns active objects
        if (active == null || active.transform == player)
            return;

        if (IsLockedOn)
            Unlock();

        player = active.transform;
        Animator anim = active.GetComponent<Animator>();
        if (anim != null)
            playerAnimator = anim;
    }



    // =========================================================
    // FIND VISIBLE TARGETS
    // =========================================================

    private void FindVisibleTargets()
    {
        visibleTargets.Clear();

        LockOnTarget[] allTargets =
            FindObjectsOfType<LockOnTarget>();

        foreach (LockOnTarget target in allTargets)
        {
            if (target == null)
                continue;

            if (!target.gameObject.activeInHierarchy)
                continue;

            if (target.IsDead)
                continue;

            if (target.transform == player)
                continue;

            float distance =
                Vector3.Distance(
                    player.position,
                    target.transform.position
                );

            if (distance > detectionRange)
                continue;

            // some enemies (archers) can only be locked in close fighting
            if (target.maxLockRange > 0f && distance > target.maxLockRange)
                continue;

            if (!IsTargetOnScreen(target))
                continue;

            visibleTargets.Add(target);
        }

        availableTargets.Clear();

        foreach (LockOnTarget target in visibleTargets)
        {
            if (target != null)
            {
                availableTargets.Add(target);
            }
        }

        if (visibleTargets.Count == 0)
        {
            selectedTargetIndex = -1;

            if (!IsLockedOn)
            {
                currentTarget = null;
            }

            return;
        }

        if (selectedTargetIndex >= visibleTargets.Count)
        {
            selectedTargetIndex = 0;
        }
    }


    // =========================================================
    // CAMERA CHECK
    // =========================================================

    private bool IsTargetOnScreen(
        LockOnTarget target)
    {
        Transform targetPoint =
            target.targetPoint;

        if (targetPoint == null)
            targetPoint = target.transform;

        Vector3 screenPosition =
            playerCamera.WorldToViewportPoint(
                targetPoint.position
            );

        if (screenPosition.z <= 0f)
            return false;

        if (screenPosition.x < screenEdgePadding ||
            screenPosition.x > 1f - screenEdgePadding)
        {
            return false;
        }

        if (screenPosition.y < screenEdgePadding ||
            screenPosition.y > 1f - screenEdgePadding)
        {
            return false;
        }

        return true;
    }


    // =========================================================
    // TARGET DOTS
    // =========================================================

    private void UpdateTargetDots()
    {
        if (targetDotPrefab == null)
            return;


        foreach (LockOnTarget target in visibleTargets)
        {
            if (target == null)
                continue;


            if (!targetDots.ContainsKey(target))
            {
                CreateTargetDot(target);
            }


            if (targetDots.ContainsKey(target))
            {
                GameObject dot =
                    targetDots[target];


                if (dot != null)
                {
                    dot.SetActive(true);

                    UpdateDotPosition(
                        target,
                        dot
                    );

                    UpdateDotAppearance(
                        target,
                        dot
                    );
                }
            }
        }


        List<LockOnTarget> allDotTargets =
            new List<LockOnTarget>(
                targetDots.Keys
            );


        foreach (LockOnTarget target in allDotTargets)
        {
            // Target was destroyed.
            if (target == null)
                continue;


            if (!visibleTargets.Contains(target))
            {
                if (targetDots[target] != null)
                {
                    targetDots[target].SetActive(false);
                }
            }
        }
    }


    // =========================================================
    // CREATE TARGET DOT
    // =========================================================

    private void CreateTargetDot(
        LockOnTarget target)
    {
        Transform targetPoint =
            target.targetPoint;

        if (targetPoint == null)
            targetPoint = target.transform;


        GameObject dot =
            Instantiate(
                targetDotPrefab,
                targetPoint.position,
                Quaternion.identity
            );


        dot.name =
            "TargetDot_" +
            target.name;


        targetDots.Add(
            target,
            dot
        );
    }


    // =========================================================
    // UPDATE DOT POSITION
    // =========================================================

    private void UpdateDotPosition(
        LockOnTarget target,
        GameObject dot)
    {
        if (target == null ||
            dot == null)
            return;


        Transform targetPoint =
            target.targetPoint;

        if (targetPoint == null)
            targetPoint = target.transform;


        dot.transform.position =
            targetPoint.position;


        Vector3 direction =
            dot.transform.position -
            playerCamera.transform.position;


        if (direction != Vector3.zero)
        {
            dot.transform.rotation =
                Quaternion.LookRotation(
                    direction
                );
        }
    }


    // =========================================================
    // UPDATE DOT APPEARANCE
    // =========================================================

    private void UpdateDotAppearance(
        LockOnTarget target,
        GameObject dot)
    {
        Image image =
            dot.GetComponentInChildren<Image>();

        if (image == null)
            return;


        if (target == currentTarget)
        {
            image.transform.localScale =
                Vector3.one * 1.4f;
        }
        else
        {
            image.transform.localScale =
                Vector3.one;
        }
    }


    // =========================================================
    // KEYBOARD TARGET SELECTION
    // =========================================================

    private void HandleTargetSelection()
    {
        if (IsLockedOn)
            return;

        currentTarget = GetAimedTarget();
    }

    private LockOnTarget GetAimedTarget()
    {
        Transform cam = playerCamera.transform;

        LockOnTarget best = null;
        float bestAngle = aimAngle;

        foreach (LockOnTarget target in visibleTargets)
        {
            if (target == null)
                continue;

            Transform point = target.targetPoint != null
                ? target.targetPoint
                : target.transform;

            float angle = Vector3.Angle(
                cam.forward,
                point.position - cam.position
            );

            if (angle > bestAngle)
                continue;

            if (!HasClearView(target, point.position))
                continue;

            best = target;
            bestAngle = angle;
        }

        return best;
    }

    private bool HasClearView(LockOnTarget target, Vector3 targetPosition)
    {
        Vector3 origin = playerCamera.transform.position;
        Vector3 toTarget = targetPosition - origin;

        float ignoreDistance =
            Vector3.Distance(origin, player.position) + 1f;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            toTarget.normalized,
            toTarget.magnitude,
            aimLayers,
            QueryTriggerInteraction.Ignore
        );

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.distance < ignoreDistance)
                continue;

            if (hit.transform.IsChildOf(player.root))
                continue;

            LockOnTarget hitTarget = hit.collider.GetComponentInParent<LockOnTarget>();

            return hitTarget == target;
        }

        return true;
    }


    // =========================================================
    // LOCK / UNLOCK
    // =========================================================

    private void HandleLockOn()
    {
        if (!GameInput.Down(lockOnKey, Act.LockOn))
            return;


        if (IsLockedOn)
        {
            Unlock();

            return;
        }


        if (currentTarget != null)
        {
            LockOn(currentTarget);
        }
        
    }


    // =========================================================
    // LOCK ON
    // =========================================================

    public void LockOn(
        LockOnTarget target)
    {
        if (target == null)
            return;


        currentTarget = target;

        IsLockedOn = true;


        if (playerAnimator != null)
        {
            playerAnimator.SetBool(
                "IsLockedOn",
                true
            );
        }
    }


    // =========================================================
    // UNLOCK
    // =========================================================

    // Called when an enemy dies: lets go of the lock if that enemy was the target
    public void ReleaseIfTarget(LockOnTarget target)
    {
        if (target == null)
            return;

        if (currentTarget == target)
            Unlock();
    }


    public void Unlock()
    {
        IsLockedOn = false;

        currentTarget = null;

        selectedTargetIndex = -1;


        if (playerAnimator != null)
        {
            playerAnimator.SetBool(
                "IsLockedOn",
                false
            );

            playerAnimator.SetFloat(
                "MoveX",
                0f
            );

            playerAnimator.SetFloat(
                "MoveY",
                0f
            );
        }
    }


    // =========================================================
    // LOCK-ON MOVEMENT
    // =========================================================




    // =========================================================
    // CHECK CURRENT TARGET
    // =========================================================

    private void CheckCurrentTarget()
    {
        if (!IsLockedOn)
            return;


        // =====================================================
        // CURRENT TARGET WAS DESTROYED
        // =====================================================

        if (currentTarget == null)
        {
            RemoveDeadTarget();

            return;
        }


        // =====================================================
        // TARGET DISABLED
        // =====================================================

        if (!currentTarget.gameObject.activeInHierarchy)
        {
            RemoveDeadTarget();

            return;
        }


        // =====================================================
        // DISTANCE
        // =====================================================

        float distance =
            Vector3.Distance(
                player.position,
                currentTarget.transform.position
            );


        if (distance > maxLockDistance ||
            (currentTarget.maxLockRange > 0f && distance > currentTarget.maxLockRange + 2f))
        {
            Unlock();

            return;
        }
    }

private void UpdateOutlines()
    {
        if (!useOutline)
            return;

        // Which enemy gets the outline?
        // - The enemy you selected with Q/E or locked onto.
        // - If nothing is selected yet, the enemy that Tab would lock onto.
        LockOnTarget highlighted = currentTarget;

        

        // Make sure every visible enemy has an outline component.
        foreach (LockOnTarget target in visibleTargets)
        {
            if (target == null || outlines.ContainsKey(target))
                continue;

            LockOnOutline outline = target.GetComponent<LockOnOutline>();

            if (outline == null)
                outline = target.gameObject.AddComponent<LockOnOutline>();

            outlines.Add(target, outline);
        }

        // Update every enemy we know about (this also clears the outline
        // of enemies that are no longer selected or no longer visible).
        outlineScratch.Clear();
        outlineScratch.AddRange(outlines.Keys);

        foreach (LockOnTarget target in outlineScratch)
        {
            LockOnOutline outline = outlines[target];

            if (target == null || outline == null)
            {
                outlines.Remove(target);
                continue;
            }

            // bosses never get the outline: when locked on they get the glowing dot (BossLockOnDot)
            if (target == highlighted && !target.isBoss)
            {
                outline.SetState(
                    IsLockedOn
                        ? LockOnOutline.State.Locked
                        : LockOnOutline.State.Selected
                );
            }
            else
            {
                outline.SetState(LockOnOutline.State.None);
            }
        }
    }



    // =========================================================
    // CLEANUP DESTROYED TARGETS
    // =========================================================
    //
    // THIS IS THE IMPORTANT FIX.
    //
    // When Unity destroys a Knight, the LockOnTarget reference
    // becomes null. Therefore we cannot do:
    //
    // targetDots[currentTarget]
    //
    // because currentTarget is already null.
    //
    // Instead we search the entire dictionary.
    // =========================================================

    private void CleanupDestroyedTargets()
    {
        List<LockOnTarget> deadTargets =
            new List<LockOnTarget>();


        foreach (KeyValuePair<
            LockOnTarget,
            GameObject> pair
            in targetDots)
        {
            LockOnTarget target =
                pair.Key;

            GameObject dot =
                pair.Value;


            // =================================================
            // TARGET WAS DESTROYED
            // =================================================

            if (target == null)
            {
                if (dot != null)
                {
                    Destroy(dot);
                }

                deadTargets.Add(target);

                continue;
            }


            // =================================================
            // TARGET GAMEOBJECT WAS DISABLED
            // =================================================

            if (!target.gameObject.activeInHierarchy)
            {
                if (dot != null)
                {
                    Destroy(dot);
                }

                deadTargets.Add(target);
            }
        }


        // =====================================================
        // REMOVE DEAD DICTIONARY ENTRIES
        // =====================================================

        foreach (LockOnTarget deadTarget in deadTargets)
        {
            targetDots.Remove(deadTarget);
        }


        // =====================================================
        // IF CURRENT TARGET DIED
        // =====================================================

        if (currentTarget == null)
        {
            if (IsLockedOn)
            {
                IsLockedOn = false;

                selectedTargetIndex = -1;


                if (playerAnimator != null)
                {
                    playerAnimator.SetBool(
                        "IsLockedOn",
                        false
                    );

                    playerAnimator.SetFloat(
                        "MoveX",
                        0f
                    );

                    playerAnimator.SetFloat(
                        "MoveY",
                        0f
                    );
                }
            }

            currentTarget = null;
        }
    }


    // =========================================================
    // REMOVE DEAD TARGET
    // =========================================================

    private void RemoveDeadTarget()
    {
        // =====================================================
        // DESTROY ALL INVALID DOTS
        // =====================================================

        CleanupDestroyedTargets();


        // =====================================================
        // CLEAR LOCK
        // =====================================================

        IsLockedOn = false;

        currentTarget = null;

        selectedTargetIndex = -1;


        // =====================================================
        // RESET ANIMATOR
        // =====================================================

        if (playerAnimator != null)
        {
            playerAnimator.SetBool(
                "IsLockedOn",
                false
            );

            playerAnimator.SetFloat(
                "MoveX",
                0f
            );

            playerAnimator.SetFloat(
                "MoveY",
                0f
            );
        }
    }


    // =========================================================
    // DEBUG
    // =========================================================

    private void OnDrawGizmosSelected()
    {
        if (player == null)
            return;


        Gizmos.DrawWireSphere(
            player.position,
            detectionRange
        );


        Gizmos.DrawWireSphere(
            player.position,
            maxLockDistance
        );
    }

    // =========================================================
    // SOULS-STYLE LOCK-ON DOT
    // =========================================================
    // White soft dot on the enemy you're aiming at (Tab / R3 would lock it),
    // red once you're locked on. Sits on the chest and follows the body.

    private static Texture2D dotTex;
    private LockOnTarget dotTarget;
    private float dotAlpha;
    private float dotRed;          // 0 white .. 1 red
    private float dotPop;          // little 'pop' when locking on

    /// Where the dot sits / the camera aims: the target point, else the chest, else the body centre.
    public static Vector3 AimPoint(LockOnTarget t)
    {
        if (t.targetPoint != null) return t.targetPoint.position;
        Animator an = t.GetComponentInChildren<Animator>();
        if (an != null && an.isHuman)
        {
            Transform chest = an.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = an.GetBoneTransform(HumanBodyBones.Spine);
            if (chest != null) return chest.position;
        }
        Collider c = t.GetComponent<Collider>();
        if (c != null) return c.bounds.center;
        return t.transform.position + Vector3.up * 1.2f;
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        LockOnTarget want = (currentTarget != null && !currentTarget.IsDead) ? currentTarget : null;
        if (want != null) dotTarget = want;
        dotAlpha = Mathf.MoveTowards(dotAlpha, want != null ? 1f : 0f, dt * 8f);
        bool wasRed = dotRed > 0.5f;
        dotRed = Mathf.MoveTowards(dotRed, IsLockedOn ? 1f : 0f, dt * 7f);
        if (!wasRed && dotRed > 0.5f) dotPop = 1f;
        dotPop = Mathf.MoveTowards(dotPop, 0f, dt * 4f);
        if (dotAlpha <= 0f) dotTarget = null;
        UpdateDotUI();
    }

    // drawn with a small overlay canvas (above the HUD), not OnGUI
    private RectTransform dotRoot;
    private UnityEngine.UI.Image dotGlowImg, dotCoreImg;

    private void EnsureDotUI()
    {
        if (dotRoot != null) return;
        if (dotTex == null) dotTex = MakeDotTexture();
        Sprite sprite = Sprite.Create(dotTex, new Rect(0, 0, dotTex.width, dotTex.height), new Vector2(0.5f, 0.5f));

        var canvasGo = new GameObject("LockOn Dot Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        var rootGo = new GameObject("Dot", typeof(RectTransform));
        dotRoot = (RectTransform)rootGo.transform;
        dotRoot.SetParent(canvasGo.transform, false);
        dotRoot.anchorMin = dotRoot.anchorMax = Vector2.zero;
        dotGlowImg = MakeDotImage("Glow", sprite);
        dotCoreImg = MakeDotImage("Core", sprite);
        rootGo.SetActive(false);
    }

    private UnityEngine.UI.Image MakeDotImage(string name, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(dotRoot, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private void UpdateDotUI()
    {
        if (!showDot) { if (dotRoot != null) dotRoot.gameObject.SetActive(false); return; }
        EnsureDotUI();
        bool show = dotTarget != null && dotAlpha > 0.01f && playerCamera != null && !PauseMenu.IsPaused;
        Vector3 sp = Vector3.zero;
        if (show)
        {
            sp = playerCamera.WorldToScreenPoint(AimPoint(dotTarget));
            if (sp.z <= 0f) show = false;
        }
        if (dotRoot.gameObject.activeSelf != show) dotRoot.gameObject.SetActive(show);
        if (!show) return;

        Canvas canvas = dotRoot.GetComponentInParent<Canvas>();
        float k = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        dotRoot.anchoredPosition = new Vector2(sp.x, sp.y) / k;

        float pulse = IsLockedOn ? 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 4.5f) : 1f;
        float pop = 1f + 0.45f * dotPop;
        Color col = Color.Lerp(dotSelectedColor, dotLockedColor, dotRed);

        float g = dotGlowSize * pulse * pop;
        dotGlowImg.rectTransform.sizeDelta = new Vector2(g, g);
        Color glow = col; glow.a *= 0.45f * dotAlpha;
        dotGlowImg.color = glow;

        float d = dotCoreSize * pulse * pop;
        dotCoreImg.rectTransform.sizeDelta = new Vector2(d, d);
        Color core = Color.Lerp(col, Color.white, 0.35f); core.a = col.a * dotAlpha;
        dotCoreImg.color = core;
    }

    private void OnDestroy()
    {
        if (dotRoot != null) Destroy(dotRoot.root.gameObject);
    }

    // round dot: bright centre that blurs out towards the edge
    private static Texture2D MakeDotTexture()
    {
        const int n = 96;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Exp(-d * d * 5.5f);                 // gaussian blur falloff
                a = Mathf.Clamp01((a - 0.004f) * 1.25f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }
}
