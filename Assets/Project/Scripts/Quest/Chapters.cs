using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// =====================================================================
// CHAPTERS  =  the main story, chapter by chapter (the Quest Journal)
//
// ChapterBook (asset: Assets/Project/Resources/ChapterBook.asset)
//   The list of chapters: number, name, story text, objectives, reward.
//   Add Chapter II, III ... there when you write them.
//
// Chapters (static)
//   Remembers which chapter you are in and which objectives are done,
//   saved to chapters.json next to the checkpoint save.
//   Objectives are completed by "events": anything can call
//       Chapters.Notify("kill_commander");
//   and every objective of the current chapter with that id is done.
//   Ready-made senders: QuestEventZone (walk into a trigger),
//   QuestEventOnDeath (an enemy / boss dies), DoorPortal ("enter_portal").
//   When all objectives of a chapter are done, the chapter is complete
//   and the next one starts.
//
// The journal only lists chapters you've reached: finished ones and the
// one in progress - never chapters still ahead of you.
// =====================================================================

// (ChapterBook / ChapterInfo / ChapterObjective are in ChapterBook.cs)

public static class Chapters
{
    [Serializable]
    private class Progress
    {
        public int current;
        public List<string> done = new List<string>();
    }

    private static ChapterBook book;
    private static Progress progress;

    public static event Action Changed;

    private static string SavePath { get { return Path.Combine(Application.persistentDataPath, "chapters.json"); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        book = null;
        progress = null;
        Changed = null;
    }

    public static ChapterBook Book
    {
        get
        {
            if (book == null) book = Resources.Load<ChapterBook>("ChapterBook");
            return book;
        }
    }

    public static int Count { get { return Book != null ? Book.chapters.Count : 0; } }

    /// Index of the chapter in progress (Count when the whole story is finished).
    public static int CurrentIndex { get { Load(); return Mathf.Clamp(progress.current, 0, Count); } }

    public static ChapterInfo Current
    {
        get
        {
            int i = CurrentIndex;
            return i < Count ? Book.chapters[i] : null;
        }
    }

    /// Chapters shown in the journal: the finished ones and the current one.
    public static int VisibleCount { get { return Mathf.Min(CurrentIndex + 1, Count); } }

    public static ChapterInfo Get(int index) { return Book.chapters[index]; }

    public static bool IsChapterComplete(int index) { return index < CurrentIndex; }

    public static bool IsDone(int chapterIndex, ChapterObjective objective)
    {
        if (objective.isOrder) return IsChapterComplete(chapterIndex);
        if (IsChapterComplete(chapterIndex)) return true;
        Load();
        return progress.done.Contains(Key(chapterIndex, objective.id));
    }

    /// The first unfinished objective of a chapter (null if none).
    public static ChapterObjective NextObjective(int chapterIndex)
    {
        ChapterInfo c = Get(chapterIndex);
        foreach (ChapterObjective o in c.objectives)
            if (!o.isOrder && !IsDone(chapterIndex, o)) return o;
        return null;
    }

    /// Something happened in the world. Completes matching objectives of the current chapter.
    public static void Notify(string eventId)
    {
        if (string.IsNullOrEmpty(eventId)) return;
        ChapterInfo chapter = Current;
        if (chapter == null) return;

        int index = CurrentIndex;
        ChapterObjective completed = null;
        foreach (ChapterObjective o in chapter.objectives)
        {
            if (o.isOrder || o.id != eventId) continue;
            string key = Key(index, o.id);
            if (progress.done.Contains(key)) continue;
            progress.done.Add(key);
            completed = o;
        }
        if (completed == null) return;

        if (NextObjective(index) == null)
        {
            // chapter finished -> next one starts
            progress.current = index + 1;
            Save();
            ChronisHUD.Flash("CHAPTER " + chapter.number + " COMPLETE", chapter.title);
        }
        else
        {
            Save();
            ChronisHUD.Flash("OBJECTIVE COMPLETE", completed.text);
        }

        if (Changed != null) Changed();
    }

    /// New game: back to chapter I.
    public static void ResetProgress()
    {
        progress = new Progress();
        if (File.Exists(SavePath)) File.Delete(SavePath);
        if (Changed != null) Changed();
    }

    // =================================================================

    private static string Key(int chapterIndex, string id) { return chapterIndex + ":" + id; }

    private static void Load()
    {
        if (progress != null) return;
        progress = new Progress();
        try
        {
            if (File.Exists(SavePath))
            {
                Progress p = JsonUtility.FromJson<Progress>(File.ReadAllText(SavePath));
                if (p != null) progress = p;
                if (progress.done == null) progress.done = new List<string>();
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("Chapter progress could not be read: " + e.Message);
        }
    }

    private static void Save()
    {
        try { File.WriteAllText(SavePath, JsonUtility.ToJson(progress, true)); }
        catch (Exception e) { Debug.LogWarning("Chapter progress could not be saved: " + e.Message); }
    }
}
