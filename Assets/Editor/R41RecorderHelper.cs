// Editor-only helper: keeps a RecorderController alive across Locus snippets.
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

public static class R41RecorderHelper
{
    private static RecorderController controller;

    public static bool Start(string output, int width, int height)
    {
        Stop();
        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "R41Recorder";
        movie.Enabled = true;
        movie.OutputFile = output;
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = width, OutputHeight = height };
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        controller = new RecorderController(settings);
        controller.PrepareRecording();
        controller.StartRecording();
        return controller.IsRecording();
    }

    public static void Stop()
    {
        if (controller == null) return;
        controller.StopRecording();
        controller = null;
    }

    public static bool Recording => controller != null && controller.IsRecording();
}
