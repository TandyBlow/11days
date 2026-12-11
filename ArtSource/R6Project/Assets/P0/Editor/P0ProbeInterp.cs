// Compare light probe interpolation and tetrahedra between projects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class P0ProbeInterp
{
    public static void Run()
    {
        string scene = Environment.GetEnvironmentVariable("P0_SCENE");
        EditorSceneManager.OpenScene(scene);
        string dir = Environment.GetEnvironmentVariable("P0_OUT_INTERP");
        if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("P0Captures/interp");
        Directory.CreateDirectory(dir);
        var lp = LightmapSettings.lightProbes;
        var sb = new StringBuilder();
        sb.AppendLine("scene=" + scene);
        sb.AppendLine("count=" + (lp != null ? lp.count : -1));
        if (lp == null)
        {
            File.WriteAllText(Path.Combine(dir, "interp.txt"), sb.ToString());
            EditorApplication.Exit(0);
            return;
        }
        var pos = lp.positions;
        sb.AppendLine("positions=" + pos.Length);
        var so = new SerializedObject(lp);
        var tet = so.FindProperty("m_Data.m_Tetrahedralization.m_Tetrahedra");
        int valid = 0, invalid = 0, neg = 0;
        long hash = 17;
        if (tet != null)
        {
            for (int i = 0; i < tet.arraySize; i++)
            {
                var e = tet.GetArrayElementAtIndex(i);
                var v = e.FindPropertyRelative("isValid");
                bool ok = v != null && v.boolValue;
                if (ok) valid++; else invalid++;
                hash = hash * 31 + (ok ? 1 : 0);
                for (int k = 0; k < 4; k++)
                {
                    var idx = e.FindPropertyRelative("indices[" + k + "]");
                    var nei = e.FindPropertyRelative("neighbors[" + k + "]");
                    int iv = idx != null ? idx.intValue : -999;
                    int nv = nei != null ? nei.intValue : -999;
                    if (iv < 0) neg++;
                    hash = hash * 31 + iv;
                    hash = hash * 31 + nv;
                }
            }
        }
        sb.AppendLine("tetra=" + (tet != null ? tet.arraySize : -1) + " valid=" + valid + " invalid=" + invalid + " neg=" + neg + " hash=" + hash);

        var dummy = UnityEngine.Object.FindObjectOfType<Renderer>();
        var names = new List<string>();
        var points = new List<Vector3>();
        names.Add("probe0"); points.Add(pos[0]);
        names.Add("probe100"); points.Add(pos[100]);
        names.Add("probe300"); points.Add(pos[300]);
        names.Add("zero"); points.Add(Vector3.zero);
        foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>())
        {
            string p = PathOf(r.transform);
            if (p.Contains("Props_Floating/Arrows/Arrow (11)") || p.Contains("Props_Floating/Buoys/Buoy (46)"))
            {
                names.Add(p);
                points.Add(r.bounds.center);
            }
        }
        for (int i = 0; i < points.Count; i++)
        {
            try
            {
                SphericalHarmonicsL2 sh;
                LightProbes.GetInterpolatedProbe(points[i], dummy, out sh);
                var dirs = new[] { Vector3.up, Vector3.forward, Vector3.right };
                var cols = new Color[3];
                sh.Evaluate(dirs, cols);
                sb.AppendLine(names[i] + " pos=" + F3(points[i]) + " up=" + Col(cols[0]) + " fwd=" + Col(cols[1]) + " right=" + Col(cols[2]));
            }
            catch (Exception e)
            {
                sb.AppendLine(names[i] + " error=" + e.GetType().Name);
            }
        }
        File.WriteAllText(Path.Combine(dir, "interp.txt"), sb.ToString());
        Debug.Log("[P0ProbeInterp] written " + dir);
        EditorApplication.Exit(0);
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        while (t != null) { parts.Add(t.name); t = t.parent; }
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }

    static string Col(Color c) { return ((int)(c.r * 255f)) + "/" + ((int)(c.g * 255f)) + "/" + ((int)(c.b * 255f)); }
    static string F3(Vector3 v) { return v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2"); }
}
