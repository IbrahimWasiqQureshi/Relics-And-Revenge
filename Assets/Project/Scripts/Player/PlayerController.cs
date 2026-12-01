using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using StarterAssets;

public class PlayerController : MonoBehaviour
{
    // =========================================================
    // REFERENCES
    // =========================================================
    [SerializeField]
    private GameObject trail;



    [SerializeField]
    private Animator playerAnim;


    // =========================================================
    // EQUIP / UNEQUIP
    // =========================================================

    [SerializeField]
    private GameObject sword;

    [SerializeField]
    private GameObject swordOnShoulder;

    public bool isEquipping;
    public bool isEquipped;


    // =========================================================
    // BLOCK
    // =========================================================

    public bool isBlocking;


    // =========================================================
    // KICK
    // =========================================================

    public bool isKicking;


    // =========================================================
    // ATTACK
    // =========================================================

    public bool isAttacking;

    private float timeSinceAttack;

    public int currentAttack = 0;

    // Left mouse:  click = light attack (1 -> 2 -> 1 ...)
    //              hold  = heavy attack
    [Header("Attacks - Light (click)")]
    [Tooltip("Shortest time between two light attacks (seconds).")]
    [SerializeField] private float lightAttackInterval = 0.8f;
    [Tooltip("Wait longer than this and the combo starts again from Attack 1.")]
    [SerializeField] private float comboResetTime = 1.3f;
    [Tooltip("A click this early (before the next attack is allowed) is remembered and fires as soon as it can.")]
    [SerializeField] private float attackInputBuffer = 0.35f;
    [Tooltip("Light attack lasts about this long (safety: frees the player if the animation event is missed).")]
    [SerializeField] private float lightAttackDuration = 1.0f;

    [Header("Attacks - Heavy (hold)")]
    [Tooltip("Hold the left mouse button this long to do a heavy attack.")]
    [SerializeField] private float holdTimeForHeavy = 0.3f;
    [Tooltip("Animator trigger of the heavy attack.")]
    [SerializeField] private string heavyAttackTrigger = "HeavyAttack";
    [Tooltip("Heavy attack damage = sword damage x this (sword 20 x 1.75 = 35).")]
    [SerializeField] private float heavyDamageMultiplier = 1.75f;
    [Tooltip("Playback speed of the heavy animation (Animator float 'HeavyAttackSpeed').")]
    [SerializeField] private float heavyAnimationSpeed = 1.15f;
    [Tooltip("How long the heavy attack locks the player (seconds).")]
    [SerializeField] private float heavyAttackDuration = 1.45f;
    [Tooltip("After a light attack, a heavy can start after this many seconds.")]
    [SerializeField] private float heavyAfterLightDelay = 0.6f;

    [Header("Attacks - References")]
    [Tooltip("The sword's damage script (found automatically if empty).")]
    [SerializeField] private WeaponDamage swordDamage;

    public bool IsHeavyAttacking { get; private set; }

    private PlayerStamina stamina;
    private bool attackHeld;
    private float attackPressTime;
    private float queuedLightTime = -10f;
    private float nextAttackTime;
    private float attackEndTime;
    private bool wasKicking;

    [Header("Face the camera")]
    [Tooltip("Attacks and kicks turn the player to where the camera is looking (not when locked on).")]
    [SerializeField] private bool attackTowardsCamera = true;
    [Tooltip("How fast the player turns at the start of an attack (degrees/second).")]
    [SerializeField] private float attackTurnSpeed = 1080f;
    [Tooltip("How long after the attack starts the player keeps turning to the camera direction.")]
    [SerializeField] private float attackTurnWindow = 0.3f;

    private float faceCameraUntil = -10f;
    private ThirdPersonController movementController;
    private AttackEvent attackEvent;
    private float lastWeaponActionTime = -10f;

    [Header("Combat Movement")]
    [SerializeField]
    private float attackMoveMultiplier = 0.5f;

    public float AttackMoveMultiplier
    {
        get { return attackMoveMultiplier; }
    }


    // =========================================================
    // DODGE
    // =========================================================



    // Bloodborne-style dodge:
    //   Dodge key + W            -> forward dive
    //   Dodge key + A / D        -> left / right dive (diagonals work too)
    //   Dodge key + S / no input -> back jump
    // While NOT locked on, a direction input dives that way (camera
    // relative) and no input does the back jump.

    public enum DodgeType { None, Forward, Left, Right, BackJump }

    [System.Serializable]
    public class DodgeSettings
    {
        [Tooltip("How far the player travels (metres).")]
        public float distance = 4f;

        [Tooltip("How long the movement lasts (seconds). Control comes back after this.")]
        public float duration = 0.6f;

        [Tooltip("Playback speed of the animation. Higher = snappier.")]
        public float animationSpeed = 1.4f;

        [Tooltip("Shape of the movement. X = time (0-1), Y = distance covered (0-1).\nSteep at the start = explosive burst, flat at the end = soft landing.")]
        public AnimationCurve movementCurve;

        [Tooltip("Invincibility starts at this point of the dodge (0 = start, 1 = end).")]
        [Range(0f, 1f)] public float iFrameStart = 0.05f;

        [Tooltip("Invincibility ends at this point of the dodge (0 = start, 1 = end).")]
        [Range(0f, 1f)] public float iFrameEnd = 0.6f;

        public DodgeSettings(float distance, float duration, float animationSpeed, float iFrameStart, float iFrameEnd, AnimationCurve curve)
        {
            this.distance = distance;
            this.duration = duration;
            this.animationSpeed = animationSpeed;
            this.iFrameStart = iFrameStart;
            this.iFrameEnd = iFrameEnd;
            movementCurve = curve;
        }
    }

    [Header("Dodge - Input")]
    [SerializeField] private KeyCode dodgeKey = KeyCode.LeftAlt;

    [Tooltip("ON = you can only dodge while locked onto an enemy.")]
    [SerializeField] private bool dodgeOnlyWhenLockedOn = false;

    [Tooltip("Press dodge this many seconds before the current dodge ends and the next one chains automatically.")]
    [SerializeField] private float dodgeInputBuffer = 0.2f;

    [Tooltip("Short pause after a dodge before another one can start (seconds).")]
    [SerializeField] private float dodgeCooldown = 0.08f;

    [Header("Dodge - Dive (forward / left / right)")]
    [SerializeField] private DodgeSettings diveSettings = new DodgeSettings(4.2f, 0.6f, 1.4f, 0.05f, 0.6f, DefaultDiveCurve());

    [Tooltip("Distance multiplier for left/right dives (1 = same as forward).")]
    [SerializeField] private float sideDiveDistanceMultiplier = 0.95f;

    [Tooltip("How long the character takes to turn into the dive direction (seconds). 0 = instant snap.")]
    [SerializeField] private float diveTurnTime = 0.07f;

    [Header("Dodge - Back Jump")]
    [SerializeField] private DodgeSettings backJumpSettings = new DodgeSettings(2.8f, 0.55f, 1.3f, 0.0f, 0.45f, DefaultBackJumpCurve());

    [Header("Dodge - Debug (read only)")]
    [SerializeField] private DodgeType lastDodge = DodgeType.None;

    private LockOnManager lockOnManager;
    private StarterAssetsInputs starterInputs;
    public bool isDodging;

    private DodgeSettings activeDodge;
    private float dodgeStartTime;
    private float lastDodgeEndTime = -10f;
    private float bufferedDodgeTime = -10f;

    // True during the invincible part of a dodge. PlayerHealth checks this.
    public bool IsDodgeInvulnerable
    {
        get
        {
            if (!isDodging || activeDodge == null || activeDodge.duration <= 0f)
                return false;

            float t = (Time.time - dodgeStartTime) / activeDodge.duration;

            return t >= activeDodge.iFrameStart && t <= activeDodge.iFrameEnd;
        }
    }

    public DodgeType LastDodge { get { return lastDodge; } }

    private static AnimationCurve DefaultDiveCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2.6f),
            new Keyframe(0.35f, 0.72f, 1.1f, 1.1f),
            new Keyframe(1f, 1f, 0f, 0f));
    }

    private static AnimationCurve DefaultBackJumpCurve()
    {
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2.2f),
            new Keyframe(0.5f, 0.85f, 0.8f, 0.8f),
            new Keyframe(1f, 1f, 0f, 0f));
    }


    // =========================================================
    // UPDATE
    // =========================================================

    private void Update()
    {
        timeSinceAttack += Time.deltaTime;

        Attack();
        Equip();
        Block();
        Kick();
        Dodge();
    }

    private void LateUpdate()
    {
        FaceCameraDuringAttack();
        WeaponSafety();
    }

    // =========================================================
    // FACE THE CAMERA ON ATTACK
    // Attacks go where the camera looks: at the start of a swing the
    // player quickly turns to the camera's direction. (Blocking does the
    // same in ThirdPersonController.) Not used while locked on - then
    // the lock-on keeps you facing the target.
    // =========================================================

    private void StartFacingCamera()
    {
        if (attackTowardsCamera)
            faceCameraUntil = Time.time + attackTurnWindow;
    }

    private void FaceCameraDuringAttack()
    {
        if (Time.time > faceCameraUntil)
            return;

        if (lockOnManager == null)
            lockOnManager = FindFirstObjectByType<LockOnManager>();
        if (lockOnManager != null && lockOnManager.IsLockedOn)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        if (movementController == null)
            movementController = GetComponent<ThirdPersonController>();

        // The camera orbits around PlayerCameraRoot, a child of the player.
        // Turning the player would also turn that child (and the camera with
        // it), then the camera script snaps it back next frame = shaking.
        // So aim at the camera root's yaw (no shake noise) and keep the root
        // exactly where it was while the body turns.
        Transform cameraRoot = movementController != null && movementController.CinemachineCameraTarget != null
            ? movementController.CinemachineCameraTarget.transform
            : null;

        float targetYaw = cameraRoot != null ? cameraRoot.eulerAngles.y : cam.transform.eulerAngles.y;
        float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetYaw, attackTurnSpeed * Time.deltaTime);
        if (Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, yaw)) < 0.01f)
            return;

        Quaternion keepCameraRoot = cameraRoot != null ? cameraRoot.rotation : Quaternion.identity;

        if (movementController != null) movementController.SetYaw(yaw);
        else transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (cameraRoot != null) cameraRoot.rotation = keepCameraRoot;
    }

    // =========================================================
    // WEAPON SAFETY
    // The sword hitbox / kick hitbox / trail are switched on and off by
    // animation events. If a swing is interrupted (hit, dodge, a new
    // attack) the "off" event never comes and they stayed on at idle.
    // When no attack or kick is happening, force them off.
    // =========================================================

    private void WeaponSafety()
    {
        if (isAttacking || IsHeavyAttacking || isKicking)
        {
            lastWeaponActionTime = Time.time;
            return;
        }

        // small grace so the end of a swing still plays normally
        if (Time.time - lastWeaponActionTime < 0.15f)
            return;

        DisableWeaponNow();
    }

    private void DisableWeaponNow()
    {
        if (attackEvent == null)
            attackEvent = GetComponentInChildren<AttackEvent>(true);

        if (attackEvent != null)
        {
            if (attackEvent.hitbox != null && attackEvent.hitbox.enabled) attackEvent.hitbox.enabled = false;
            if (attackEvent.kick != null && attackEvent.kick.enabled) attackEvent.kick.enabled = false;
        }

        if (trail != null && trail.activeSelf)
            trail.SetActive(false);
    }



    // =========================================================
    // EQUIP
    // =========================================================

    private void Equip()
    {
        if (GameInput.Down(KeyCode.R, Act.Equip) &&
            playerAnim.GetBool("Grounded"))
        {
            if (isEquipping || isDodging)
                return;

            isEquipping = true;

            playerAnim.SetTrigger("Equip");
        }
    }


    // =========================================================
    // WEAPON
    // =========================================================

    public void ActiveWeapon()
    {
        if (!isEquipped)
        {
            sword.SetActive(true);
            swordOnShoulder.SetActive(false);

            isEquipped = true;
        }
        else
        {
            sword.SetActive(false);
            swordOnShoulder.SetActive(true);

            isEquipped = false;
        }
    }


    // =========================================================
    // EQUIP FINISHED
    // =========================================================

    public void Equipped()
    {
        isEquipping = false;
    }


    // =========================================================
    // BLOCK
    // =========================================================

    private void Block()
    {
        if (GameInput.Held(KeyCode.Mouse1, Act.Block) &&
            playerAnim.GetBool("Grounded"))
        {
            if (isDodging)
                return;

            playerAnim.SetBool("Block", true);
            isBlocking = true;
        }
        else
        {
            playerAnim.SetBool("Block", false);
            isBlocking = false;
        }
    }


    // =========================================================
    // KICK
    // =========================================================

    public void Kick()
    {
        bool wantsKick = GameInput.Held(KeyCode.LeftControl, Act.Kick) &&
                         playerAnim.GetBool("Grounded") &&
                         !isDodging;

        // STAMINA: starting a kick costs stamina
        if (wantsKick && !wasKicking)
        {
            if (stamina == null)
                stamina = GetComponent<PlayerStamina>();

            if (stamina != null && !stamina.TrySpend(stamina.kickCost))
                wantsKick = false;

            if (wantsKick)
                StartFacingCamera();
        }

        if (GameInput.Held(KeyCode.LeftControl, Act.Kick) && wasKicking && !isDodging)
            wantsKick = true;

        wasKicking = wantsKick;

        playerAnim.SetBool("Kick", wantsKick);
        isKicking = wantsKick;
    }


    // =========================================================
    // ATTACK
    // =========================================================

    private void Attack()
    {
        if (stamina == null)
            stamina = GetComponent<PlayerStamina>();

        // safety: never stay stuck in "attacking"
        if (isAttacking && Time.time > attackEndTime)
        {
            isAttacking = false;
            IsHeavyAttacking = false;
        }

        // ---- press / hold / release of the left mouse button
        if (Input.GetMouseButtonDown(0) || GameInput.PadDown(Act.Attack))
        {
            attackHeld = true;
            attackPressTime = Time.time;
        }

        if (attackHeld)
        {
            if (!Input.GetMouseButton(0) && !GameInput.PadHeld(Act.Attack))
            {
                // released quickly = light attack
                attackHeld = false;
                queuedLightTime = Time.time;
            }
            else if (Time.time - attackPressTime >= holdTimeForHeavy)
            {
                // held = heavy attack
                attackHeld = false;
                queuedLightTime = -10f;
                TryHeavyAttack();
            }
        }

        // ---- controller: RT / R2 is a heavy attack straight away
        if (GameInput.PadDown(Act.HeavyAttack))
        {
            attackHeld = false;
            queuedLightTime = -10f;
            TryHeavyAttack();
        }

        // ---- a click waiting for its turn
        if (Time.time - queuedLightTime <= attackInputBuffer && TryLightAttack())
            queuedLightTime = -10f;
    }

    private bool CanStartAttack()
    {
        if (!isEquipped || isEquipping || isDodging)
            return false;

        return playerAnim.GetBool("Grounded");
    }

    private bool TryLightAttack()
    {
        if (!CanStartAttack() || Time.time < nextAttackTime)
            return false;

        if (stamina != null && !stamina.TrySpend(stamina.lightAttackCost))
        {
            queuedLightTime = -10f;
            return false;
        }

        // 2-hit combo: 1 -> 2 -> 1 ...  (starts over after a pause)
        if (timeSinceAttack > comboResetTime || currentAttack >= 2)
            currentAttack = 1;
        else
            currentAttack++;

        SetSwordMultiplier(1f);
        StartFacingCamera();

        ResetAnimTrigger(heavyAttackTrigger);
        playerAnim.SetTrigger("Attack" + currentAttack);

        isAttacking = true;
        IsHeavyAttacking = false;
        timeSinceAttack = 0f;
        nextAttackTime = Time.time + lightAttackInterval;
        attackEndTime = Time.time + lightAttackDuration;
        return true;
    }

    private void TryHeavyAttack()
    {
        if (!CanStartAttack())
            return;

        // can follow a light attack a little sooner than another light one
        if (Time.time < nextAttackTime - (lightAttackInterval - heavyAfterLightDelay))
            return;

        if (IsHeavyAttacking)
            return;

        if (stamina != null && !stamina.TrySpend(stamina.heavyAttackCost))
            return;

        SetSwordMultiplier(heavyDamageMultiplier);
        StartFacingCamera();
        SetAnimFloat("HeavyAttackSpeed", heavyAnimationSpeed);

        playerAnim.ResetTrigger("Attack1");
        playerAnim.ResetTrigger("Attack2");
        SetAnimTrigger(heavyAttackTrigger);

        currentAttack = 0;           // next click starts the light combo again
        isAttacking = true;
        IsHeavyAttacking = true;
        timeSinceAttack = 0f;
        nextAttackTime = Time.time + heavyAttackDuration;
        attackEndTime = Time.time + heavyAttackDuration;
    }

    private void SetSwordMultiplier(float multiplier)
    {
        if (swordDamage == null)
        {
            foreach (WeaponDamage w in GetComponentsInChildren<WeaponDamage>(true))
            {
                if (w.name.ToLower().Contains("sword"))
                {
                    swordDamage = w;
                    break;
                }
            }
        }

        if (swordDamage != null)
            swordDamage.DamageMultiplier = multiplier;
    }


    // =========================================================
    // ATTACK FINISHED
    // =========================================================

    public void ResetAttack()
    {
        // ignore a late "ResetAttack" event from the previous swing's animation
        if (Time.time < attackEndTime - 0.6f)
            return;

        isAttacking = false;
        IsHeavyAttacking = false;
    }


    // =========================================================
    // DODGE
    // =========================================================

    private void Dodge()
    {
        bool pressed = GameInput.Down(dodgeKey, Act.Dodge);

        // Pressed during a dodge -> remember it, so it chains right after.
        if (isDodging)
        {
            if (pressed)
                bufferedDodgeTime = Time.time;

            return;
        }

        bool buffered = Time.time - bufferedDodgeTime <= dodgeInputBuffer;

        if (!pressed && !buffered)
            return;

        if (Time.time - lastDodgeEndTime < dodgeCooldown)
        {
            // Keep a fresh press alive so it fires once the cooldown ends.
            if (pressed)
                bufferedDodgeTime = Time.time;

            return;
        }

        if (!playerAnim.GetBool("Grounded"))
            return;

        if (isEquipping || isAttacking || isBlocking || isKicking)
            return;

        bufferedDodgeTime = -10f;

        // STAMINA: no dodge without stamina
        if (stamina == null)
            stamina = GetComponent<PlayerStamina>();

        if (stamina != null && !stamina.TrySpend(stamina.dodgeCost))
            return;

        if (lockOnManager == null)
            lockOnManager = FindObjectOfType<LockOnManager>();

        if (starterInputs == null)
            starterInputs = GetComponent<StarterAssetsInputs>();

        bool lockedOn = lockOnManager != null &&
                        lockOnManager.IsLockedOn &&
                        lockOnManager.currentTarget != null;

        if (dodgeOnlyWhenLockedOn && !lockedOn)
            return;

        Vector2 move = starterInputs != null
            ? starterInputs.move
            : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        if (move.sqrMagnitude > 1f)
            move.Normalize();

        // -------------------------------------------------
        // FORWARD / RIGHT AXES
        // Locked on: relative to the target.
        // Free: relative to the camera.
        // -------------------------------------------------

        Vector3 forwardAxis;
        Vector3 rightAxis;
        Vector3 toTarget = Vector3.zero;

        if (lockedOn)
        {
            Transform targetPoint =
                lockOnManager.currentTarget.targetPoint != null
                    ? lockOnManager.currentTarget.targetPoint
                    : lockOnManager.currentTarget.transform;

            toTarget = targetPoint.position - transform.position;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude < 0.0001f)
                toTarget = transform.forward;

            toTarget.Normalize();

            forwardAxis = toTarget;
        }
        else
        {
            Transform cam = Camera.main != null ? Camera.main.transform : transform;

            forwardAxis = cam.forward;
            forwardAxis.y = 0f;

            if (forwardAxis.sqrMagnitude < 0.0001f)
                forwardAxis = transform.forward;

            forwardAxis.Normalize();
        }

        rightAxis = Vector3.Cross(Vector3.up, forwardAxis).normalized;

        // -------------------------------------------------
        // PICK THE DODGE
        // -------------------------------------------------

        bool noInput = move.sqrMagnitude < 0.04f;
        bool mostlyBack = move.y < -0.5f && Mathf.Abs(move.x) < 0.5f;

        if (noInput || (lockedOn && mostlyBack))
        {
            // Back jump: hop away. Locked on = away from the target, facing it.
            Vector3 face = lockedOn ? toTarget : Vector3.zero;
            Vector3 back = lockedOn ? -toTarget : -transform.forward;
            back.y = 0f;

            StartDodge(DodgeType.BackJump, back.normalized, face, backJumpSettings, 1f, 0.05f);
            return;
        }

        Vector3 diveDirection = (rightAxis * move.x + forwardAxis * move.y).normalized;

        DodgeType type;
        float distanceMultiplier = 1f;

        if (Mathf.Abs(move.x) > Mathf.Abs(move.y))
        {
            type = move.x > 0f ? DodgeType.Right : DodgeType.Left;
            distanceMultiplier = sideDiveDistanceMultiplier;
        }
        else
        {
            type = DodgeType.Forward;
        }

        // The dive clip is a forward dive, so the character turns into
        // the dive direction (smoothly, over diveTurnTime). After the
        // dive, lock-on turns him back toward the target.
        StartDodge(type, diveDirection, diveDirection, diveSettings, distanceMultiplier, diveTurnTime);
    }

    private void StartDodge(DodgeType type, Vector3 moveDirection, Vector3 faceDirection, DodgeSettings settings, float distanceMultiplier, float turnTime)
    {
        isDodging = true;
        lastDodge = type;
        activeDodge = settings;
        dodgeStartTime = Time.time;

        // Make sure no queued attack fires right after the dodge.
        playerAnim.ResetTrigger("Attack1");
        playerAnim.ResetTrigger("Attack2");
        ResetAnimTrigger(heavyAttackTrigger);

        if (type == DodgeType.BackJump)
        {
            SetAnimFloat("BackJumpAnimSpeed", settings.animationSpeed);
            playerAnim.ResetTrigger("Dodge");
            SetAnimTrigger("BackJump");
        }
        else
        {
            SetAnimFloat("DodgeAnimSpeed", settings.animationSpeed);
            ResetAnimTrigger("BackJump");
            playerAnim.SetTrigger("Dodge");
        }

        ThirdPersonController movement = GetComponent<ThirdPersonController>();

        if (movement != null)
        {
            movement.PerformDodge(
                moveDirection,
                faceDirection,
                settings.distance * distanceMultiplier,
                settings.duration,
                settings.movementCurve,
                turnTime);
        }
        else
        {
            Invoke(nameof(ResetDodge), settings.duration);
        }
    }

    private bool HasAnimParam(string name)
    {
        foreach (AnimatorControllerParameter p in playerAnim.parameters)
        {
            if (p.name == name)
                return true;
        }

        return false;
    }

    private void SetAnimFloat(string name, float value)
    {
        if (HasAnimParam(name))
            playerAnim.SetFloat(name, value);
    }

    private void SetAnimTrigger(string name)
    {
        if (HasAnimParam(name))
            playerAnim.SetTrigger(name);
    }

    private void ResetAnimTrigger(string name)
    {
        if (HasAnimParam(name))
            playerAnim.ResetTrigger(name);
    }



    // =========================================================
    // DODGE FINISHED
    // =========================================================

    public void ResetDodge()
    {
        if (isDodging)
            lastDodgeEndTime = Time.time;

        isDodging = false;
        activeDodge = null;
    }


    // =========================================================
    // CANCEL ACTIONS WHEN HIT
    // =========================================================

    public void CancelActionStates()
    {
        isEquipping = false;
        isAttacking = false;
        IsHeavyAttacking = false;
        attackHeld = false;
        queuedLightTime = -10f;

        if (isDodging)
        {
            ThirdPersonController movement =
                GetComponent<ThirdPersonController>();

            if (movement != null)
            {
                movement.StopDodge();
            }

            lastDodgeEndTime = Time.time;
        }

        isDodging = false;
        activeDodge = null;
        bufferedDodgeTime = -10f;

        // interrupted: make sure the sword isn't left switched on
        faceCameraUntil = -10f;
        DisableWeaponNow();
    }


    public void EnableTrail()
    {
        trail.gameObject.SetActive(true);
    }

    public void DisableTrail()
    {
        trail.gameObject.SetActive(false);
    }
}