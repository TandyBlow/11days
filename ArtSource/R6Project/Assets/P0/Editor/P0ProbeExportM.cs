// Export migrated baked light probes and tetrahedra validity.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P0ProbeExportM
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/P0/BoatAttack/Scenes/P0_BoatAttack.unity");
        string dir = Environment.GetEnvironmentVariable("P0_OUT_PROBES");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/probes");
        Directory.CreateDirectory(dir);
        var lp = LightmapSettings.lightProbes;
        var sb = new StringBuilder();
        sb.Append("{\"count\":" + (lp != null ? lp.count : -1) + ",");
        sb.Append("\"baked\":" + (lp != null ? lp.bakedProbes.Length : -1) + ",");
        sb.Append("\"positions\":[");
        if (lp != null)
        {
            var pos = lp.positions;
            for (int i = 0; i < pos.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("[" + F(pos[i].x) + "," + F(pos[i].y) + "," + F(pos[i].z) + "]");
            }
        }
        sb.Append("],\"probes\":[");
        if (lp != null)
        {
            var baked = lp.bakedProbes;
            for (int i = 0; i < baked.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("[");
                for (int c = 0; c < 9; c++)
                {
                    for (int r = 0; r < 3; r++)
                    {
                        if (c > 0 || r > 0) sb.Append(",");
                        sb.Append(F(baked[i][r, c]));
                    }
                }
                sb.Append("]");
            }
        }
        sb.Append("]}");
        File.WriteAllText(Path.Combine(dir, "probes_migrated.json"), sb.ToString());

        var report = new StringBuilder();
        if (lp != null)
        {
            var so = new SerializedObject(lp);
            var tet = so.FindProperty("m_Data.m_Tetrahedralization.m_Tetrahedra");
            report.AppendLine("tetra=" + (tet != null ? tet.arraySize : -1));
            if (tet != null)
            {
                int valid = 0, invalid = 0, neg = 0;
                for (int i = 0; i < tet.arraySize; i++)
                {
                    var e = tet.GetArrayElementAtIndex(i);
                    var v = e.FindPropertyRelative("isValid");
                    if (v != null && v.boolValue) valid++; else invalid++;
                    for (int k = 0; k < 4; k++)
                    {
                        var idx = e.FindPropertyRelative("indices[" + k + "]");
                        if (idx != null && idx.intValue < 0) { neg++; break; }
                    }
                }
                report.AppendLine("valid=" + valid + " invalid=" + invalid + " negIndex=" + neg);
            }
            var pos = so.FindProperty("m_Data.m_Positions");
            report.AppendLine("positionsProp=" + (pos != null ? pos.arraySize.ToString() : "null"));
        }
        File.WriteAllText(Path.Combine(dir, "tetra.txt"), report.ToString());
        Debug.Log("[P0ProbeExportM] count=" + (lp != null ? lp.count : -1));
        EditorApplication.Exit(0);
    }

    static string F(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
}
