using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

// Tools > Relics > Build Controller Button Icons
// Slices Resources/Input/InputIcons.png (rects in InputIcons.json) into sprites and
// builds the TMP sprite asset "InputIcons" so any text can show <sprite name="xb_a">.
// It's also set as TextMesh Pro's default sprite asset.
public static class InputIconsSetup
{
    const string Png = "Assets/Project/Resources/Input/InputIcons.png";
    const string Json = "Assets/Project/Resources/Input/InputIcons.json";
    const string AssetPath = "Assets/Project/Resources/Input/InputIcons.asset";

    [MenuItem("Tools/Relics/Build Controller Button Icons")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        AssetDatabase.ImportAsset(Png);
        string json = System.IO.File.ReadAllText(Json);
        var rects = new List<KeyValuePair<string, Rect>>();
        foreach (Match m in Regex.Matches(json, "\"(\\w+)\": \\[(\\d+), (\\d+), (\\d+), (\\d+)\\]"))
            rects.Add(new KeyValuePair<string, Rect>(m.Groups[1].Value,
                new Rect(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value))));

        // texture -> sprite sheet
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(Png);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.filterMode = FilterMode.Bilinear;
        var metas = new List<SpriteMetaData>();
        foreach (var r in rects)
            metas.Add(new SpriteMetaData { name = r.Key, rect = r.Value, alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) });
#pragma warning disable 618
        imp.spritesheet = metas.ToArray();
#pragma warning restore 618
        imp.SaveAndReimport();

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Png);

        // TMP sprite asset
        TMP_SpriteAsset sa = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
        if (sa != null) AssetDatabase.DeleteAsset(AssetPath);
        sa = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
        AssetDatabase.CreateAsset(sa, AssetPath);
        sa.spriteSheet = tex;

        Material mat = new Material(Shader.Find("TextMeshPro/Sprite"));
        mat.mainTexture = tex;
        mat.name = "InputIcons Material";
        AssetDatabase.AddObjectToAsset(mat, sa);
        sa.material = mat;

        var glyphs = new List<TMP_SpriteGlyph>();
        var chars = new List<TMP_SpriteCharacter>();
        uint i = 0;
        foreach (var r in rects)
        {
            var g = new TMP_SpriteGlyph();
            g.index = i;
            g.metrics = new GlyphMetrics(r.Value.width, r.Value.height, 0f, r.Value.height * 0.74f, r.Value.width * 1.06f);
            g.glyphRect = new GlyphRect((int)r.Value.x, (int)r.Value.y, (int)r.Value.width, (int)r.Value.height);
            g.scale = 1.5f;   // icons a bit bigger than the letters
            g.atlasIndex = 0;
            glyphs.Add(g);
            var c = new TMP_SpriteCharacter(0xFFFE, g);
            c.name = r.Key;
            c.scale = 1f;
            chars.Add(c);
            i++;
        }
        var so = new SerializedObject(sa);
        so.ApplyModifiedPropertiesWithoutUndo();
        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        typeof(TMP_SpriteAsset).GetField("m_GlyphTable", bf).SetValue(sa, glyphs);
        FaceInfo fi = new FaceInfo();
        fi.pointSize = 96;
        fi.scale = 1f;
        fi.lineHeight = 96f;
        fi.ascentLine = 80f;
        fi.baseline = 0f;
        fi.descentLine = -16f;
        typeof(TMP_Asset).GetField("m_FaceInfo", bf).SetValue(sa, fi);
        typeof(TMP_SpriteAsset).GetField("m_SpriteCharacterTable", bf).SetValue(sa, chars);
        // current format: stops TMP from trying to "upgrade" an old-style asset
        System.Reflection.FieldInfo ver = typeof(TMP_SpriteAsset).GetField("m_Version", bf) ?? typeof(TMP_Asset).GetField("m_Version", bf);
        if (ver != null) ver.SetValue(sa, "1.1.0");
        System.Reflection.FieldInfo info = typeof(TMP_SpriteAsset).GetField("spriteInfoList", bf | System.Reflection.BindingFlags.Public);
        if (info != null && info.GetValue(sa) == null) info.SetValue(sa, System.Activator.CreateInstance(info.FieldType));
        sa.UpdateLookupTables();
        EditorUtility.SetDirty(sa);

        // default sprite asset for every TMP text
        TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
        string note = "TMP Settings not found";
        if (settings != null)
        {
            var sso = new SerializedObject(settings);
            var prop = sso.FindProperty("m_defaultSpriteAsset");
            if (prop != null) { prop.objectReferenceValue = sa; sso.ApplyModifiedPropertiesWithoutUndo(); note = "set as TMP default"; }
        }
        AssetDatabase.SaveAssets();
        return "Input icons: " + rects.Count + " sprites, " + note;
    }
}
