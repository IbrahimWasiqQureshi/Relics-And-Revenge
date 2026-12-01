using System.Collections.Generic;
using UnityEngine;

// =====================================================================
// MenuBackgrounds  =  the main menu picture for each level
// Asset: Assets/Project/Resources/MenuBackgrounds.asset
//   element 0 = Level 1 (Chapter I), element 1 = Level 2, ...
// The menu shows the picture of the chapter you're in (from your save).
// If a level has no picture yet, the last one before it is used.
// =====================================================================

[CreateAssetMenu(menuName = "Relics/UI/Menu Backgrounds", fileName = "MenuBackgrounds")]
public class MenuBackgrounds : ScriptableObject
{
    public List<Texture2D> perLevel = new List<Texture2D>();

    public Texture2D ForLevel(int index)
    {
        for (int i = Mathf.Min(index, perLevel.Count - 1); i >= 0; i--)
            if (perLevel[i] != null) return perLevel[i];
        return null;
    }
}
