// R41 presentation switch: off by default, opt in with -r41presentation or the editor flag.
using System;
using System.IO;
using UnityEngine;

public static class R41Route
{
    public static readonly bool Enabled = Compute();

    private static bool Compute()
    {
        foreach (string arg in Environment.GetCommandLineArgs())
            if (string.Equals(arg, "-r41presentation", StringComparison.OrdinalIgnoreCase)) return true;
#if UNITY_EDITOR
        return File.Exists("_simshots/r41_presentation.flag");
#else
        return false;
#endif
    }
}
