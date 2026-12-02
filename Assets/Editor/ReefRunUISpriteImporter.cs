// Reef Run UI kit importer.
// Put this file in any Editor folder (e.g. Assets/Editor/) and copy the ReefRun_UI_Kit folder into Assets.
// Every PNG under ReefRun_UI_Kit/sprites/ is imported as a UI sprite; the 9-slice border for each one is read
// from ReefRun_UI_Kit/manifest.json, so panels, tags, buttons, cards and bars stretch without smearing
// their painted edges. Use them on a UI Image with Image Type = Sliced (or Tiled for long bars).
// The painted shader tiles under ReefRun_UI_Kit/Textures/ are imported as repeating linear data textures.
// Tools > Reef Run > Create Painted UI Material builds Resources/ReefRunUIPainted.mat (used by ReefRunUIPaint).
using System.IO;
using UnityEditor;
using UnityEngine;

public class ReefRunUISpriteImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        var path = assetPath.Replace('\\', '/');
        int t = path.IndexOf("ReefRun_UI_Kit/Textures/");
        if (t >= 0)
        {
            var ti0 = (TextureImporter)assetImporter;
            ti0.textureType = TextureImporterType.Default;
            ti0.sRGBTexture = false;                 // grain / caustic values are data, not colour
            ti0.wrapMode = TextureWrapMode.Repeat;
            ti0.mipmapEnabled = true;
            ti0.filterMode = FilterMode.Trilinear;
            ti0.textureCompression = TextureImporterCompression.CompressedHQ;
            return;
        }
        int i = path.IndexOf("ReefRun_UI_Kit/sprites/");
        if (i < 0) return;
        var ti = (TextureImporter)assetImporter;
        bool hi = path.Contains("/@2x/");
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.spritePixelsPerUnit = hi ? 200 : 100;   // @2x and @1x come out the same size in a Canvas

        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;   // needed for clean 9-slicing
        ti.SetTextureSettings(settings);

        ti.spriteBorder = Border(path.Substring(0, i) + "ReefRun_UI_Kit/manifest.json",
                                 Path.GetFileNameWithoutExtension(path), hi);
    }

    static Vector4 Border(string manifestPath, string sprite, bool hi)
    {
        if (!File.Exists(manifestPath)) return Vector4.zero;
        var json = File.ReadAllText(manifestPath);
        // light parse: find this sprite's block and its border array
        int at = json.IndexOf("\"name\": \"" + sprite + "\"");
        if (at < 0) return Vector4.zero;
        string key = hi ? "\"border@2x_LBRT\":" : "\"border@1x_LBRT\":";
        int b = json.IndexOf(key, at);
        int next = json.IndexOf("\"name\":", at + 8);
        if (b < 0 || (next > 0 && b > next)) return Vector4.zero;
        int s = json.IndexOf('[', b), e = json.IndexOf(']', b);
        int nul = json.IndexOf("null", b);
        if (s < 0 || (nul > 0 && nul < s)) return Vector4.zero;
        var parts = json.Substring(s + 1, e - s - 1).Split(',');
        if (parts.Length != 4) return Vector4.zero;
        return new Vector4(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]), float.Parse(parts[3]));
    }

    [MenuItem("Tools/Reef Run/Create Painted UI Material")]
    public static void CreatePaintedMaterial()
    {
        var shader = Shader.Find("ReefRun/UI Painted");
        if (shader == null) { Debug.LogError("Reef Run: shader 'ReefRun/UI Painted' not found"); return; }
        string kit = FindKitFolder();
        string res = kit + "/Resources";
        if (!AssetDatabase.IsValidFolder(res)) AssetDatabase.CreateFolder(kit, "Resources");
        string path = res + "/ReefRunUIPainted.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        mat.SetTexture("_GrainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(kit + "/Textures/reefrun_grain.png"));
        mat.SetTexture("_CausticTex", AssetDatabase.LoadAssetAtPath<Texture2D>(kit + "/Textures/reefrun_caustic.png"));
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("Reef Run: painted UI material ready at " + path);
    }

    static string FindKitFolder()
    {
        foreach (var g in AssetDatabase.FindAssets("manifest t:TextAsset"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (p.EndsWith("ReefRun_UI_Kit/manifest.json")) return p.Substring(0, p.Length - "/manifest.json".Length);
        }
        return "Assets/ReefRun_UI_Kit";
    }
}
