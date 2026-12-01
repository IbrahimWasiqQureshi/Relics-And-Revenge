using UnityEditor;

public static class ReputationEditorMenu
{
    [MenuItem("Tools/Relics/Reset Reputation Save")]
    private static void ResetSave()
    {
        ReputationManager.DeleteSave();
        EditorUtility.DisplayDialog("Reputation", "Reputation save deleted.\nReputation, quests, dead villagers and weapon level start fresh next time you press Play.", "OK");
    }

    [MenuItem("Tools/Relics/Open Save Folder")]
    private static void OpenFolder()
    {
        EditorUtility.RevealInFinder(UnityEngine.Application.persistentDataPath);
    }
}
