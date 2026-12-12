using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElevenDays.Strata
{
    [ScriptedImporter(1, "strata")]
    public sealed class StrataImporter : ScriptedImporter
    {
        static string ReadName(BinaryReader input) =>
            Encoding.UTF8.GetString(input.ReadBytes(input.ReadInt32()));

        static Vector3 V3(BinaryReader input) =>
            new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string folder = "Assets/StrataShowcase/";
            Shader Load(string filename)
            {
                string path = folder + filename;
                ctx.DependsOnSourceAsset(path);
                return AssetDatabase.LoadAssetAtPath<Shader>(path)
                    ?? throw new InvalidDataException($"Missing {path}");
            }
            Shader land = Load("Strata.shader"), sea = Load("Tide.shader");
            using var input = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (Encoding.ASCII.GetString(input.ReadBytes(4)) != "ST01")
                throw new InvalidDataException("Re-export this model with Tools/StrataUnityExport.py");
            var root = new GameObject("Strata");
            ctx.AddObjectToAsset("root", root);
            ctx.SetMainObject(root);
            int count = input.ReadInt32();
            var palette = new System.Collections.Generic.Dictionary<string, Material>();
            for (int i = 0; i < count; i++)
            {
                string label = ReadName(input);
                bool water = label == "Tide";
                var part = new GameObject(label);
                part.transform.SetParent(root.transform, false);
                int length = input.ReadInt32();
                var vertices = new Vector3[length];
                var normals = new Vector3[length];
                var uv = new Vector2[length];
                var colors = new Color[length];
                for (int k = 0; k < length; k++)
                {
                    vertices[k] = V3(input);
                    normals[k] = V3(input);
                    uv[k] = new Vector2(input.ReadSingle(), input.ReadSingle());
                    Vector3 tint = V3(input);
                    colors[k] = new Color(tint.x, tint.y, tint.z);
                }
                var mesh = new Mesh
                {
                    name = label,
                    indexFormat = length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = vertices, normals = normals, uv = uv, colors = colors,
                    subMeshCount = input.ReadInt32()
                };
                var slots = new Material[mesh.subMeshCount];
                for (int s = 0; s < slots.Length; s++)
                {
                    string key = ReadName(input);
                    Vector3 col = V3(input);
                    if (!palette.TryGetValue(key, out var mat))
                    {
                        mat = new Material(water ? sea : land) { name = key };
                        mat.SetVector("_Pigment", new Vector4(col.x, col.y, col.z, 1));
                        if (!water) mat.SetFloat("_Cull", label.StartsWith("Scrub_") ? 0 : 2);
                        if (!water) mat.SetFloat("_Meadow", key == "Meadow" ? 1 : 0);
                        if (!water) mat.SetFloat("_Leaf", label.StartsWith("Scrub_") ? 1 : 0);
                        palette.Add(key, mat);
                        ctx.AddObjectToAsset("Paint_" + key, mat);
                    }
                    slots[s] = mat;
                    var indices = new int[input.ReadInt32()];
                    for (int k = 0; k < indices.Length; k++) indices[k] = input.ReadInt32();
                    mesh.SetTriangles(indices, s, false);
                }
                mesh.RecalculateBounds();
                ctx.AddObjectToAsset("Mesh_" + label, mesh);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = slots;
                if (water) renderer.shadowCastingMode = ShadowCastingMode.Off;
                else if (!label.StartsWith("Scrub_")) part.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            if (input.BaseStream.Position != input.BaseStream.Length)
                throw new InvalidDataException("Unexpected bytes after Strata mesh data");
        }
    }
}
