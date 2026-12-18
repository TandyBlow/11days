using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Day10R7
{
    // 开发用：-r71wav <path> 时从 AudioListener 总线采集 16bit 立体声 WAV
    public class R7AudioTap : MonoBehaviour
    {
        static string path;
        static bool booted;
        readonly object gate = new object();
        readonly List<short> pending = new List<short>(1 << 15);
        FileStream fs;
        long dataBytes;
        float flushTimer;
        bool failed, firstLogged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (booted) return;
            booted = true;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-r71wav") { path = args[i + 1]; break; }
            if (string.IsNullOrEmpty(path)) return;
            SceneManager.sceneLoaded += (s, m) => Attach();
            Attach();
        }

        static void Attach()
        {
            AudioListener l = FindObjectOfType<AudioListener>();
            if (l == null) return;
            if (l.GetComponent<R7AudioTap>() != null) return;
            l.gameObject.AddComponent<R7AudioTap>();
        }

        void Start()
        {
            try
            {
                bool append = File.Exists(path) && new FileInfo(path).Length >= 44;
                fs = new FileStream(path, append ? FileMode.Open : FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
                if (append) dataBytes = fs.Length - 44;
                else dataBytes = 0;
                WriteHeader();
                fs.Seek(0, SeekOrigin.End);
                Debug.Log("[R71wav] open t=" + Time.realtimeSinceStartup.ToString("0.000") + " append=" + append + " len=" + dataBytes);
            }
            catch (Exception e) { failed = true; Debug.LogWarning("[R71wav] open failed: " + e.Message); }
        }

        void WriteHeader()
        {
            fs.Seek(0, SeekOrigin.Begin);
            byte[] h = new byte[44];
            Encoding.ASCII.GetBytes("RIFF").CopyTo(h, 0);
            BitConverter.GetBytes((uint)(36 + dataBytes)).CopyTo(h, 4);
            Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(h, 8);
            BitConverter.GetBytes((uint)16).CopyTo(h, 16);
            BitConverter.GetBytes((ushort)1).CopyTo(h, 20);
            BitConverter.GetBytes((ushort)2).CopyTo(h, 22);
            BitConverter.GetBytes((uint)48000).CopyTo(h, 24);
            BitConverter.GetBytes((uint)(48000 * 4)).CopyTo(h, 28);
            BitConverter.GetBytes((ushort)4).CopyTo(h, 32);
            BitConverter.GetBytes((ushort)16).CopyTo(h, 34);
            Encoding.ASCII.GetBytes("data").CopyTo(h, 36);
            BitConverter.GetBytes((uint)dataBytes).CopyTo(h, 40);
            fs.Write(h, 0, 44);
        }

        void OnAudioFilterRead(float[] data, int ch)
        {
            if (failed || ch <= 0) return;
            lock (gate)
            {
                if (ch == 1)
                {
                    for (int i = 0; i < data.Length; i++)
                    {
                        short s = (short)(Mathf.Clamp(data[i], -1f, 1f) * 32767f);
                        pending.Add(s); pending.Add(s);
                    }
                }
                else
                {
                    for (int i = 0; i + 1 < data.Length; i += ch)
                    {
                        pending.Add((short)(Mathf.Clamp(data[i], -1f, 1f) * 32767f));
                        pending.Add((short)(Mathf.Clamp(data[i + 1], -1f, 1f) * 32767f));
                    }
                }
            }
        }

        void Update()
        {
            if (failed || fs == null) return;
            short[] grab = null;
            lock (gate)
            {
                if (pending.Count > 0)
                {
                    grab = pending.ToArray();
                    pending.Clear();
                }
            }
            if (grab != null)
            {
                byte[] bytes = new byte[grab.Length * 2];
                Buffer.BlockCopy(grab, 0, bytes, 0, bytes.Length);
                fs.Seek(0, SeekOrigin.End);
                fs.Write(bytes, 0, bytes.Length);
                dataBytes += bytes.Length;
                if (!firstLogged) { firstLogged = true; Debug.Log("[R71wav] first t=" + Time.realtimeSinceStartup.ToString("0.000") + " bytes=" + dataBytes); }
            }
            flushTimer += Time.unscaledDeltaTime;
            if (flushTimer >= 0.5f)
            {
                flushTimer = 0f;
                WriteHeader();
                fs.Flush();
                fs.Seek(0, SeekOrigin.End);
            }
        }

        void OnDisable()
        {
            Close();
        }

        void Close()
        {
            if (failed || fs == null) return;
            try
            {
                WriteHeader();
                fs.Flush();
                fs.Dispose();
            }
            catch (Exception) { }
            fs = null;
        }
    }
}
