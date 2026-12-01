using UnityEngine;

// =====================================================================
// QuestData  =  ONE side quest (the text, the goal, the reward)
//
// Create one:  Project window > right-click > Create > Relics > Reputation > Quest
// Then put a QuestGiver on a villager and drag this asset into it.
// =====================================================================

public enum QuestType
{
    Defend,   // raiders attack - kill them all
    Fetch     // bring an item to the villager
}

[CreateAssetMenu(menuName = "Relics/Reputation/Quest", fileName = "New Quest")]
public class QuestData : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Unique id (used for saving). Filled from the asset name if empty.")]
    public string id;
    public string title = "New Quest";
    public QuestType type = QuestType.Fetch;

    [Header("Dialogue")]
    [TextArea(2, 5)] public string offerText = "Please, I need your help!";
    [TextArea(1, 3)] public string acceptReply = "Thank you! Hurry!";
    [TextArea(1, 3)] public string declineReply = "I see... I'll find someone else.";
    [TextArea(1, 3)] public string inProgressText = "Did you do it yet?";
    [TextArea(1, 3)] public string completeText = "You did it! Here, take this.";
    [TextArea(1, 3)] public string afterCompleteText = "Thank you again, friend.";
    [TextArea(1, 3)] public string failText = "It's too late now...";

    [Header("Reward")]
    public int rewardCoins = 50;
    public int rewardReputation = 15;

    [Header("Penalties")]
    [Tooltip("Refusing to help.")] public int declinePenalty = -5;
    [Tooltip("Accepting and then failing (time ran out, or the villager died).")] public int failPenalty = -10;
    [Tooltip("Seconds to finish after accepting. 0 = no time limit.")] public float timeLimit = 0f;

    [Header("Defend quest")]
    public int raiderCount = 3;

    [Header("Fetch quest")]
    public ItemData requiredItem;
    public int requiredAmount = 1;

    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id)) id = name.ToLowerInvariant().Replace(' ', '_');
    }
}
