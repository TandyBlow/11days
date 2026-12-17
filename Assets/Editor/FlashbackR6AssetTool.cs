using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FlashbackR6;
using UnityEditor;
using UnityEngine;

// FlashbackR6 import settings and asset validation (batch + menu).
public static class FlashbackR6AssetTool
{
    const string ArtDir = "Assets/Resources/FlashbackR6/Art";
    const string AudioDir = "Assets/Resources/FlashbackR6/Audio";
    const string TimelinePath = "Assets/Resources/FlashbackR6/timeline.json";

    static readonly string[] CueClips =
    {
        "amb_cicada", "amb_grass_wind", "foley_pen_wood", "foley_cloth", "foley_window_knock",
        "foley_pen_scratch", "foley_pen_stop", "foley_door_hinge", "foley_curtain", "foley_dry_leaves", "foley_fire_soft"
    };

    static readonly string[] PrologueUiTextures = { "Paper", "Wave", "Name", "Crest", "White", "Skip" };

    [MenuItem("Tools/Flashback R6/Apply Import Settings")]
    public static void ApplyImportSettings()
    {
        int texCount = ApplyTextures();
        int audioCount = ApplyAudio();
        AssetDatabase.SaveAssets();
        Debug.Log("[FlashbackR6Tool] import settings applied textures=" + texCount + " audio=" + audioCount);
    }

    public static void SetupAllBatch()
    {
        int code = 0;
        try
        {
            ApplyImportSettings();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            bool ok = ValidateInternal(out string report);
            Debug.Log("[FlashbackR6Tool] VALIDATE " + (ok ? "OK" : "FAIL") + "\n" + report);
            if (!ok) code = 1;
        }
        catch (Exception e)
        {
            Debug.LogError("[FlashbackR6Tool] setup failed: " + e);
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    public static void ValidateBatch()
    {
        int code = 0;
        try
        {
            bool ok = ValidateInternal(out string report);
            Debug.Log("[FlashbackR6Tool] VALIDATE " + (ok ? "OK" : "FAIL") + "\n" + report);
            if (!ok) code = 1;
        }
        catch (Exception e)
        {
            Debug.LogError("[FlashbackR6Tool] validate failed: " + e);
            code = 1;
        }
        EditorApplication.Exit(code);
    }

    [MenuItem("Tools/Flashback R6/Validate Assets")]
    public static void ValidateMenu()
    {
        bool ok = ValidateInternal(out string report);
        Debug.Log("[FlashbackR6Tool] VALIDATE " + (ok ? "OK" : "FAIL") + "\n" + report);
    }

    static int ApplyTextures()
    {
        if (!Directory.Exists(ArtDir)) return 0;
        int count = 0;
        foreach (string path in Directory.GetFiles(ArtDir, "*.png"))
        {
            string assetPath = path.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) continue;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.sRGBTexture != true) { importer.sRGBTexture = true; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.alphaSource != TextureImporterAlphaSource.None) { importer.alphaSource = TextureImporterAlphaSource.None; changed = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (importer.isReadable) { importer.isReadable = false; changed = true; }
            if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (importer.isReadable) { importer.isReadable = false; changed = true; }
            if (changed) { importer.SaveAndReimport(); count++; }
        }
        return count;
    }

    static int ApplyAudio()
    {
        if (!Directory.Exists(AudioDir)) return 0;
        int count = 0;
        foreach (string path in Directory.GetFiles(AudioDir, "*.wav"))
        {
            string assetPath = path.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) continue;
            bool changed = false;
            if (importer.forceToMono) { importer.forceToMono = false; changed = true; }
            if (importer.loadInBackground) { importer.loadInBackground = false; changed = true; }
            var s = importer.defaultSampleSettings;
            bool isAmb = Path.GetFileNameWithoutExtension(assetPath).StartsWith("amb_");
            if (s.loadType != AudioClipLoadType.DecompressOnLoad) { s.loadType = AudioClipLoadType.DecompressOnLoad; changed = true; }
            if (s.compressionFormat != AudioCompressionFormat.Vorbis) { s.compressionFormat = AudioCompressionFormat.Vorbis; changed = true; }
            float q = isAmb ? 0.70f : 0.80f;
            if (Mathf.Abs(s.quality - q) > 0.001f) { s.quality = q; changed = true; }
            if (s.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate) { s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; changed = true; }
            if (s.preloadAudioData != true) { s.preloadAudioData = true; changed = true; }
            if (changed)
            {
                importer.defaultSampleSettings = s;
                importer.SaveAndReimport();
                count++;
            }
        }
        return count;
    }

    static bool ValidateInternal(out string report)
    {
        var sb = new StringBuilder();
        var errors = new List<string>();
        if (!File.Exists(TimelinePath)) errors.Add("timeline.json missing");
        string json = File.Exists(TimelinePath) ? File.ReadAllText(TimelinePath, Encoding.UTF8) : "";
        FlashbackR6Timeline tl = null;
        try { tl = JsonUtility.FromJson<FlashbackR6Timeline>(json); }
        catch (Exception e) { errors.Add("timeline parse: " + e.Message); }
        if (tl == null || tl.shots == null || tl.shots.Length == 0) errors.Add("timeline has no shots");
        else
        {
            FlashbackR6Data.OverrideTimelineJson = json;
            string err;
            if (!FlashbackR6Data.Validate(tl, out err)) errors.Add("validate: " + err);
            FlashbackR6Data.ResetCache();
            var counts = new Dictionary<int, int> { { 4, 0 }, { 6, 0 }, { 8, 0 } };
            var totals = new Dictionary<int, float> { { 4, 0f }, { 6, 0f }, { 8, 0f } };
            foreach (var s in tl.shots)
            {
                if (s == null) continue;
                if (counts.ContainsKey(s.day)) { counts[s.day]++; totals[s.day] += s.seconds; }
                string art = "Assets/Resources/FlashbackR6/" + s.file;
                if (!File.Exists(art)) errors.Add("art missing: " + art);
                else
                {
                    var imp = AssetImporter.GetAtPath(art) as TextureImporter;
                    if (imp != null && imp.maxTextureSize < 2048 && s.file.EndsWith(".png"))
                        sb.AppendLine("note: " + art + " maxTextureSize=" + imp.maxTextureSize);
                }
                if (string.IsNullOrEmpty(s.sound)) errors.Add("sound empty: " + s.file);
                if (string.IsNullOrEmpty(s.title)) errors.Add("title empty: " + s.file);
            }
            if (counts[4] != 3 || Mathf.Abs(totals[4] - 15f) > 0.01f) errors.Add("day4 shots/total=" + counts[4] + "/" + totals[4]);
            if (counts[6] != 4 || Mathf.Abs(totals[6] - 22f) > 0.01f) errors.Add("day6 shots/total=" + counts[6] + "/" + totals[6]);
            if (counts[8] != 5 || Mathf.Abs(totals[8] - 28f) > 0.01f) errors.Add("day8 shots/total=" + counts[8] + "/" + totals[8]);
            sb.AppendLine("shots=" + tl.shots.Length + " day4=" + counts[4] + "/" + totals[4] + "s day6=" + counts[6] + "/" + totals[6] + "s day8=" + counts[8] + "/" + totals[8] + "s");
        }
        foreach (string clip in CueClips)
        {
            string p = AudioDir + "/" + clip + ".wav";
            if (!File.Exists(p)) errors.Add("audio missing: " + p);
        }
        foreach (string tex in PrologueUiTextures)
        {
            string p = "Assets/Prologue/Resources/Prologue/UI/" + tex + ".png";
            if (!File.Exists(p)) errors.Add("prologue ui missing: " + p);
        }
        if (errors.Count == 0) sb.AppendLine("errors=0");
        else { sb.AppendLine("errors=" + errors.Count); foreach (string e in errors) sb.AppendLine("ERROR " + e); }
        report = sb.ToString();
        return errors.Count == 0;
    }
}
