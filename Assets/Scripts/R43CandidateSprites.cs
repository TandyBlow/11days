// R43: opt-in preview of the C1/C3 building candidates in builds (-r43c1 / -r43c3).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class R43CandidateSprites : MonoBehaviour
{
    private static readonly Dictionary<string, string> Map = new Dictionary<string, string>
    {
        { "平房", "bungalow" }, { "高脚屋", "hut" }, { "鱼店", "shop" }, { "瞭望塔", "tower" }
    };
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
    private string prefix;
    private float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        string p = Array.IndexOf(args, "-r43c3") >= 0 ? "c3" : Array.IndexOf(args, "-r43c1") >= 0 ? "c1" : null;
        if (p == null && File.Exists("_simshots/r43_c3.flag")) p = "c3";
        if (p == null && File.Exists("_simshots/r43_c1.flag")) p = "c1";
        if (p == null) return;
        var go = new GameObject("[R43CandidateSprites]");
        DontDestroyOnLoad(go);
        go.AddComponent<R43CandidateSprites>().prefix = p;
    }

    private void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.5f;
        Scan();
    }

    private void Scan()
    {
        foreach (var bi in FindObjectsOfType<BuildingInstance>())
        {
            var data = bi.GetBuildingData();
            if (data == null || !Map.TryGetValue(data.buildingName, out var key)) continue;
            var sr = bi.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null || sr.sprite.texture.name == prefix + "_" + key) continue;
            if (!Cache.TryGetValue(key, out var sp))
            {
                var tex = Resources.Load<Texture2D>("R43P3/" + prefix + "_" + key);
                if (tex == null) continue;
                sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.0025f),
                    100f, 0, SpriteMeshType.FullRect);
                Cache[key] = sp;
            }
            sr.sprite = sp;
        }
    }
}
