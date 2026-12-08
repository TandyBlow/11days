// 取证：-r42island <dir> 固定时刻与机位截空岛，随后退出。
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class R42IslandCapture : MonoBehaviour
{
    private static string outDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-r42island");
        if (i < 0 || i + 1 >= args.Length) return;
        outDir = args[i + 1];
        var go = new GameObject("[R42IslandCapture]");
        DontDestroyOnLoad(go);
        go.AddComponent<R42IslandCapture>();
    }

    private IEnumerator Start()
    {
        while (SceneManager.GetActiveScene().name != "SampleScene") yield return null;
        while (BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) yield return null;
        yield return new WaitForSecondsRealtime(2.5f);

        Directory.CreateDirectory(outDir);
        if (UIManager.Instance != null) UIManager.Instance.HideInGameUI();
        int buildingsBefore = FindObjectsOfType<BuildingInstance>().Length;
        foreach (BuildingInstance b in FindObjectsOfType<BuildingInstance>()) b.gameObject.SetActive(false);
        int actorsHidden = 0;
        foreach (MonoBehaviour mb in FindObjectsOfType<MonoBehaviour>())
        {
            string n = mb.GetType().Name;
            if (n == "ResidentAI" || n == "TownWalker" || n == "R40Walker" || n == "TownLife" || n == "KiraController")
            {
                mb.gameObject.SetActive(false);
                actorsHidden++;
            }
        }
        foreach (CameraController cc in FindObjectsOfType<CameraController>()) cc.enabled = false;

        Camera cam = Camera.main;
        cam.transform.position = new Vector3(2.92f, 0.69f, -10f);
        cam.orthographic = true;
        cam.orthographicSize = 12.5f;
        DayLighting.ProgressOverride = 0.25f;

        yield return new WaitForSecondsRealtime(1.5f);
        Time.timeScale = 0f;
        yield return null;

        var island = GameObject.Find("island_draw_1");
        var sr = island != null ? island.GetComponent<SpriteRenderer>() : null;
        File.WriteAllText(Path.Combine(outDir, "r34_state.txt"),
            "screen=" + Screen.width + "x" + Screen.height + " aspect=" + cam.aspect + "\n" +
            "saveFile=" + SaveManager.GetSaveFilePath() + " isolated=" + SaveManager.IsIsolated + "\n" +
            "island=" + (sr != null && sr.sprite != null ? sr.sprite.name : "null") +
            " mat=" + (sr != null && sr.sharedMaterial != null ? sr.sharedMaterial.name : "null") + "\n" +
            "pos=" + island.transform.position + " ppu=" + (sr != null ? sr.sprite.pixelsPerUnit : -1f) +
            " pivot=" + (sr != null ? sr.sprite.pivot : Vector2.zero) +
            " bounds=" + (sr != null ? sr.bounds.ToString() : "-") + "\n" +
            "buildingsBefore=" + buildingsBefore + " actorsHidden=" + actorsHidden + "\n" +
            "dayProgress=" + DayLighting.Progress + " override=" + DayLighting.ProgressOverride +
            " timeScale=" + Time.timeScale + " time=" + Time.time + "\n" +
            "camera=" + cam.transform.position + " orthoSize=" + cam.orthographicSize + "\n");
        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "r34_day_025.png"));
        yield return new WaitForSecondsRealtime(1.0f);
        Application.Quit();
    }
}
