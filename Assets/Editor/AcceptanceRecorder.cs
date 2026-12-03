// AcceptanceRecorder.cs
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEngine;

/// <summary>验收录像：Game View 1920×1080 / 30fps / MP4。仅编辑器使用。</summary>
public static class AcceptanceRecorder
{
    private static RecorderController controller;
    private static EditorApplication.CallbackFunction repaint;
    public static bool IsRecording => controller != null;
    public static string LastError { get; private set; }

    public static void Start(string outputFileWithoutExtension, int width = 1920, int height = 1080, bool audio = true)
    {
        Stop();
        LastError = null;
        // 后台工作时 Game View 不重绘，录像会断；录制期间强制重绘
        if (repaint == null)
        {
            repaint = () => UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            EditorApplication.update += repaint;
        }

        var controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        controllerSettings.SetRecordModeToManual();
        controllerSettings.FrameRate = 30f;
        controllerSettings.CapFrameRate = true;

        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "AcceptanceMovie";
        movie.Enabled = true;
        movie.OutputFile = outputFileWithoutExtension;
        movie.OutputFormat = MovieRecorderSettings.VideoRecorderOutputFormat.MP4;
        movie.VideoBitRateMode = VideoBitrateMode.High;
        movie.CaptureAudio = audio;

        var input = new GameViewInputSettings
        {
            OutputWidth = width,
            OutputHeight = height,
        };
        movie.ImageInputSettings = input;
        controllerSettings.AddRecorderSettings(movie);

        controller = new RecorderController(controllerSettings);
        controller.PrepareRecording();
        if (!controller.StartRecording())
        {
            LastError = "StartRecording failed";
            controller = null;
        }
    }

    public static void Stop()
    {
        if (repaint != null)
        {
            EditorApplication.update -= repaint;
            repaint = null;
        }
        if (controller == null) return;
        controller.StopRecording();
        controller = null;
    }
}
