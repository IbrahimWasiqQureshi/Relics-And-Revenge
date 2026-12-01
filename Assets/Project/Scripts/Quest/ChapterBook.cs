using System;
using System.Collections.Generic;
using UnityEngine;

// The list of story chapters shown in the Quest Journal (see Chapters.cs).
// Asset: Assets/Project/Resources/ChapterBook.asset

[CreateAssetMenu(menuName = "Relics/Quest/Chapter Book", fileName = "ChapterBook")]
public class ChapterBook : ScriptableObject
{
    public List<ChapterInfo> chapters = new List<ChapterInfo>();
}

[Serializable]
public class ChapterInfo
{
    public string number = "I";
    public string title = "Chapter name";
    [Tooltip("Shown under the title, e.g. the place.")]
    public string region = "";
    [TextArea(2, 6)] public string story = "";
    [TextArea(2, 6)] public string description = "";
    public List<ChapterObjective> objectives = new List<ChapterObjective>();
    public string rewards = "";
}

[Serializable]
public class ChapterObjective
{
    [Tooltip("Event that completes this objective, e.g. kill_commander.")]
    public string id;
    [TextArea(1, 3)] public string text;
    [Tooltip("A standing order shown with a dash (e.g. 'Kill anyone who comes in your way'). Never needs completing.")]
    public bool isOrder;
}
