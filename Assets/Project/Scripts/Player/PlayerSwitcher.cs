using System;
using System.Reflection;
using StarterAssets;
using UnityEngine;

// =====================================================================
// PlayerSwitcher  =  choose which player you play with
//
// Both players (Player 1 and Player 2) stay in the scene. Only ONE is played at a time.
//
//   WHICHEVER IS SWITCHED ON IN THE HIERARCHY IS THE ONE YOU PLAY
//     - Player 2 OFF, Player 1 ON   ->  you play Player 1
//     - Player 1 OFF, Player 2 ON   ->  you play Player 2
//   You can also pick in the Inspector ("Play With"), or set a Switch Key to swap while playing.
//
// Each time the active player changes this script
//   - makes the camera follow the active player
//   - re-points everything that targets "the player": enemies, boss, lock-on, door, key, mobile controls
//   - refreshes the health bar for the active player
//   - (while playing) puts the new player where the old one was, facing the same way
//
// It does not change anything inside the players themselves.
// =====================================================================

[DefaultExecutionOrder(-10000)]
public class PlayerSwitcher : MonoBehaviour
{
    public enum Mode { WhicheverIsOn, Player1, Player2 }

    public enum Which { Player1, Player2 }

    [Header("The two players (both stay in the scene)")]
    [SerializeField] private GameObject player1;
    [SerializeField] private GameObject player2;

    [Header("Which one do I play?")]
    [Tooltip("WhicheverIsOn: the player that is switched ON in the Hierarchy is played.\nPlayer1 / Player2: always play that one, whatever is switched on.")]
    [SerializeField] private Mode playWith = Mode.WhicheverIsOn;

    [Tooltip("Only used if BOTH players are switched on when the game starts.")]
    [SerializeField] private Which ifBothAreOn = Which.Player1;

    [Header("While playing")]
    [Tooltip("Press this key to swap players while the game runs. None = off.")]
    [SerializeField] private KeyCode switchKey = KeyCode.None;

    [Tooltip("When swapping while playing, the new player appears where the old one was.")]
    [SerializeField] private bool keepPositionWhenSwitching = true;

    private GameObject current;
    private bool lastOn1;
    private bool lastOn2;

    private Vector3 lastPosition1;
    private Vector3 lastPosition2;
    private Quaternion lastRotation1;
    private Quaternion lastRotation2;


    // ---------------------------------------------------------------
    // START OF THE SCENE
    // ---------------------------------------------------------------

    private void Awake()
    {
        if (player1 == null || player2 == null)
        {
            Debug.LogError("PlayerSwitcher: assign both players.", this);

            enabled = false;

            return;
        }

        GameObject start = ChooseStart();

        // only one player may be on, before anything else wakes up and looks for "the Player"
        player1.SetActive(start == player1);
        player2.SetActive(start == player2);

        current = start;

        lastOn1 = player1.activeSelf;
        lastOn2 = player2.activeSelf;

        Remember();

        Rewire(start, null);
    }

    private void Start()
    {
        // once more after every other script has started
        if (current != null)
            Rewire(current, null);
    }

    private GameObject ChooseStart()
    {
        if (playWith == Mode.Player1)
            return player1;

        if (playWith == Mode.Player2)
            return player2;

        bool on1 = player1.activeSelf;
        bool on2 = player2.activeSelf;

        if (on1 && !on2)
            return player1;

        if (on2 && !on1)
            return player2;

        // both on, or both off
        return ifBothAreOn == Which.Player2 ? player2 : player1;
    }


    // ---------------------------------------------------------------
    // WHILE PLAYING
    // ---------------------------------------------------------------

    private void Update()
    {
        Remember();

        if (switchKey != KeyCode.None && Input.GetKeyDown(switchKey))
        {
            SwitchTo(current == player1 ? player2 : player1);

            return;
        }

        bool on1 = player1.activeSelf;
        bool on2 = player2.activeSelf;

        if (on1 == lastOn1 && on2 == lastOn2)
            return;

        // somebody switched a player on or off in the Hierarchy
        GameObject target;

        if (on1 && on2)
        {
            // both on: the one that was just switched on wins
            if (on1 && !lastOn1)
                target = player1;
            else if (on2 && !lastOn2)
                target = player2;
            else
                target = current;
        }
        else if (on1)
        {
            target = player1;
        }
        else if (on2)
        {
            target = player2;
        }
        else
        {
            // both off: bring back the last one so the game is never without a player
            target = current != null ? current : player1;
        }

        SwitchTo(target);
    }

    private void Remember()
    {
        if (player1.activeSelf)
        {
            lastPosition1 = player1.transform.position;
            lastRotation1 = player1.transform.rotation;
        }

        if (player2.activeSelf)
        {
            lastPosition2 = player2.transform.position;
            lastRotation2 = player2.transform.rotation;
        }
    }

    private void SwitchTo(GameObject target)
    {
        GameObject from = current;

        player1.SetActive(target == player1);
        player2.SetActive(target == player2);

        if (keepPositionWhenSwitching && from != null && from != target)
        {
            Vector3 position = from == player1 ? lastPosition1 : lastPosition2;
            Quaternion rotation = from == player1 ? lastRotation1 : lastRotation2;

            Teleport(target, position, rotation);
        }

        Rewire(target, from);

        current = target;

        lastOn1 = player1.activeSelf;
        lastOn2 = player2.activeSelf;
    }

    private static void Teleport(GameObject player, Vector3 position, Quaternion rotation)
    {
        CharacterController controller = player.GetComponent<CharacterController>();

        if (controller != null)
            controller.enabled = false;

        player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));

        if (controller != null)
            controller.enabled = true;

        Physics.SyncTransforms();
    }


    // ---------------------------------------------------------------
    // POINT EVERYTHING AT THE ACTIVE PLAYER
    // ---------------------------------------------------------------

    private void Rewire(GameObject target, GameObject from)
    {
        if (target == null)
            return;

        ThirdPersonController movement = target.GetComponent<ThirdPersonController>();
        Animator animator = target.GetComponent<Animator>();
        StarterAssetsInputs inputs = target.GetComponent<StarterAssetsInputs>();

        // the camera keeps looking the same way as before the swap
        if (from != null && from != target)
            CopyCameraAngles(from.GetComponent<ThirdPersonController>(), movement);

        Transform followTarget = null;

        if (movement != null && movement.CinemachineCameraTarget != null)
            followTarget = movement.CinemachineCameraTarget.transform;

        Transform t1 = player1.transform;
        Transform t2 = player2.transform;

        MonoBehaviour[] everything = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (MonoBehaviour behaviour in everything)
        {
            if (behaviour == null || behaviour == this)
                continue;

            Transform owner = behaviour.transform;

            // the players themselves are left alone
            if (owner == t1 || owner == t2 || owner.IsChildOf(t1) || owner.IsChildOf(t2))
                continue;

            Type type = behaviour.GetType();

            // Cinemachine follow camera (by name, so this script does not depend on the package)
            if (followTarget != null && (type.Name == "CinemachineVirtualCamera" || type.Name == "CinemachineCamera"))
            {
                PropertyInfo follow = type.GetProperty("Follow");

                if (follow != null && follow.CanWrite)
                    follow.SetValue(behaviour, followTarget);

                PropertyInfo valid = type.GetProperty("PreviousStateIsValid");

                if (valid != null && valid.CanWrite)
                    valid.SetValue(behaviour, false);
            }

            // anything that holds "the player": enemies, boss, lock-on, door, key, mobile controls ...
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                FieldInfo[] fields = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

                foreach (FieldInfo field in fields)
                {
                    if (field.Name == "player" && field.FieldType == typeof(Transform))
                    {
                        Transform now = (Transform)field.GetValue(behaviour);

                        if (now == null || now == t1 || now == t2)
                            field.SetValue(behaviour, target.transform);
                    }
                    else if (field.Name == "playerAnimator" && field.FieldType == typeof(Animator) && animator != null)
                    {
                        Animator now = (Animator)field.GetValue(behaviour);

                        if (now == null || now == player1.GetComponent<Animator>() || now == player2.GetComponent<Animator>())
                            field.SetValue(behaviour, animator);
                    }
                    else if (field.Name == "starterAssetsInputs" && field.FieldType == typeof(StarterAssetsInputs) && inputs != null)
                    {
                        field.SetValue(behaviour, inputs);
                    }
                }
            }
        }

        RefreshHealthBar(target);
    }

    private static void CopyCameraAngles(ThirdPersonController from, ThirdPersonController to)
    {
        if (from == null || to == null)
            return;

        foreach (string name in new string[] { "_cinemachineTargetYaw", "_cinemachineTargetPitch" })
        {
            FieldInfo field = typeof(ThirdPersonController).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (field != null)
                field.SetValue(to, field.GetValue(from));
        }
    }

    // PlayerHealth only fills the health bar once when it starts, so after a swap do it again.
    private static void RefreshHealthBar(GameObject player)
    {
        PlayerHealth health = player.GetComponent<PlayerHealth>();

        if (health == null)
            return;

        Type type = typeof(PlayerHealth);

        BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        FieldInfo barField = type.GetField("healthBar", flags);
        FieldInfo currentField = type.GetField("currentHealth", flags);
        FieldInfo maxField = type.GetField("maxHealth", flags);

        if (barField == null || currentField == null || maxField == null)
            return;

        object bar = barField.GetValue(health);

        if (bar == null)
            return;

        MethodInfo setMax = bar.GetType().GetMethod("SetMaxHealth");
        MethodInfo setHealth = bar.GetType().GetMethod("SetHealth");

        if (setMax == null || setHealth == null)
            return;

        setMax.Invoke(bar, new object[] { maxField.GetValue(health) });
        setHealth.Invoke(bar, new object[] { currentField.GetValue(health) });
    }


    // ---------------------------------------------------------------
    // EDITOR HELPERS (right-click the component header)
    // ---------------------------------------------------------------

    [ContextMenu("Play with Player 1 (switch Player 2 off)")]
    private void UsePlayer1()
    {
        SetEditorState(true, false);
    }

    [ContextMenu("Play with Player 2 (switch Player 1 off)")]
    private void UsePlayer2()
    {
        SetEditorState(false, true);
    }

    private void SetEditorState(bool on1, bool on2)
    {
        if (player1 == null || player2 == null)
            return;

        player1.SetActive(on1);
        player2.SetActive(on2);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(player1);
        UnityEditor.EditorUtility.SetDirty(player2);
#endif
    }

    private void Reset()
    {
        if (player1 == null)
            player1 = GameObject.Find("Player");

        if (player2 == null)
            player2 = GameObject.Find("Player 2");
    }
}
