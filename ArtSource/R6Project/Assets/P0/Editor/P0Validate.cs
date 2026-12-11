// P0 完整性校验：缺脚本/材质、Shader 错误、Addressables。
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class P0Validate
{
    const string ScenePath = "Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity";

    [Serializable]
    public class Report
    {
        public string scene;
        public string unity;
        public string colorSpace;
        public string pipeline;
        public string activePipeline;
        public string quality;
        public int renderers;
        public int materials;
        public int missingScripts;
        public int nullMaterials;
        public int nullShaders;
        public int renderersWithNoMaterials;
        public int nullBaseTextures;
        public int shaderErrors;
        public bool addressablesSettings;
        public bool addressablesCatalog;
        public string[] rendererFeatures;
        public string[] missingScriptObjects;
        public string[] badMaterials;
        public string[] shaderErrorList;
        public bool pass;
    }

    public static void Run()
    {
        string outDir = Environment.GetEnvironmentVariable("P0_OUT");
        if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath("P0Captures/validate");
        Directory.CreateDirectory(outDir);

        string scenePath = Environment.GetEnvironmentVariable("P0_SCENE");
        if (string.IsNullOrEmpty(scenePath)) scenePath = ScenePath;
        EditorSceneManager.OpenScene(scenePath);
        var rep = new Report
        {
            scene = scenePath,
            unity = Application.unityVersion,
            colorSpace = PlayerSettings.colorSpace.ToString(),
            pipeline = GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "null",
            activePipeline = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "null",
            quality = QualitySettings.names[QualitySettings.GetQualityLevel()]
        };

        int missing = 0;
        var missingList = new List<string>();
        foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            foreach (var c in go.GetComponents<Component>())
                if (c == null)
                {
                    missing++;
                    if (missingList.Count < 50) missingList.Add(go.name);
                }
        rep.missingScripts = missing;

        var badMats = new List<string>();
        var shaderErr = new List<string>();
        var seen = new HashSet<Shader>();
        foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(true))
        {
            rep.renderers++;
            int validMats = 0;
            foreach (var m in r.sharedMaterials)
            {
                rep.materials++;
                if (m == null)
                {
                    rep.nullMaterials++;
                    if (badMats.Count < 50) badMats.Add(r.name + ": null material");
                    continue;
                }
                validMats++;
                if (m.shader == null)
                {
                    rep.nullShaders++;
                    if (badMats.Count < 50) badMats.Add(m.name + ": null shader");
                    continue;
                }
                if (seen.Add(m.shader) && ShaderUtil.ShaderHasError(m.shader))
                {
                    var sb = new StringBuilder(m.shader.name);
                    foreach (var msg in ShaderUtil.GetShaderMessages(m.shader))
                        sb.Append(" | L").Append(msg.line).Append(' ').Append(msg.message);
                    shaderErr.Add(sb.ToString());
                }
                bool hasBase = m.HasProperty("_BaseMap");
                bool hasMain = m.HasProperty("_MainTex");
                var tex = hasBase ? m.GetTexture("_BaseMap") : hasMain ? m.GetTexture("_MainTex") : null;
                if (tex == null && (hasBase || hasMain))
                {
                    rep.nullBaseTextures++;
                    if (badMats.Count < 50) badMats.Add(m.name + ": null base texture");
                }
            }
            if (validMats == 0)
            {
                rep.renderersWithNoMaterials++;
                if (badMats.Count < 50) badMats.Add(r.name + ": no materials");
            }
        }
        rep.shaderErrors = shaderErr.Count;

        var feats = new List<string>();
        string rendererPath = Environment.GetEnvironmentVariable("P0_RENDERER");
        if (string.IsNullOrEmpty(rendererPath)) rendererPath = "Assets/ThirdParty/BoatAttack/Data/UniversalRP/BoatDemoRenderer.asset";
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
        var prop = typeof(ScriptableRendererData).GetProperty("rendererFeatures", BindingFlags.Public | BindingFlags.Instance);
        var list = data != null && prop != null ? prop.GetValue(data) as System.Collections.IList : null;
        if (list != null)
            foreach (var f in list)
            {
                var feature = f as ScriptableRendererFeature;
                feats.Add(feature != null
                    ? feature.GetType().Name + ":" + feature.name + ":" + (feature.isActive ? "on" : "off")
                    : "null");
            }

        rep.rendererFeatures = feats.ToArray();
        rep.missingScriptObjects = missingList.ToArray();
        rep.badMaterials = badMats.ToArray();
        rep.shaderErrorList = shaderErr.ToArray();
        rep.addressablesSettings = AddressableAssetSettingsDefaultObject.Settings != null;
        rep.addressablesCatalog = File.Exists(Path.GetFullPath("Library/com.unity.addressables/aa/Windows/settings.json"));
        rep.pass = rep.missingScripts == 0 && rep.nullShaders == 0 && rep.renderersWithNoMaterials == 0 &&
                   rep.shaderErrors == 0 && rep.addressablesSettings;

        File.WriteAllText(Path.Combine(outDir, "validate.json"), JsonUtility.ToJson(rep, true));
        Debug.Log("[P0Validate] pass=" + rep.pass + " renderers=" + rep.renderers + " materials=" + rep.materials +
                  " missingScripts=" + rep.missingScripts + " nullMaterials=" + rep.nullMaterials +
                  " nullShaders=" + rep.nullShaders + " nullBaseTextures=" + rep.nullBaseTextures +
                  " shaderErrors=" + rep.shaderErrors + " addressables=" + rep.addressablesSettings + "/" + rep.addressablesCatalog);
        EditorApplication.Exit(rep.pass ? 0 : 2);
    }
}
