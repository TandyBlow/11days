using UnityEngine;

namespace ElevenDays.Strata
{
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class IslandView : MonoBehaviour
    {
        Camera lens;
        Vector3 pivot;
        float yaw, pitch, radius;
        int mode;
        public TextAsset placements;
        GameObject footprintRoot;
        readonly System.Collections.Generic.Dictionary<string,Material> paints =
            new System.Collections.Generic.Dictionary<string,Material>();

        public void ToggleFootprints()
        {
            if (!Application.IsPlaying(gameObject) || !placements) return;
            if (footprintRoot)
            {
                footprintRoot.SetActive(!footprintRoot.activeSelf);
                return;
            }
            footprintRoot = new GameObject("Initial layout • footprint check");
            var source = GameObject.Find("Terrace").GetComponent<MeshRenderer>().sharedMaterial;
            foreach (var row in placements.text.Split('\n'))
            {
                if (row.Length < 2 || row.StartsWith("asset,")) continue;
                var fields = row.Split(',');
                float Value(int i) => float.Parse(fields[i], System.Globalization.CultureInfo.InvariantCulture);
                string id = fields[0];
                bool road = id.StartsWith("Road"), farm = id.StartsWith("Farm");
                float h = road ? .035f : farm ? .065f : .135f;
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = id;
                block.transform.SetParent(footprintRoot.transform);
                Destroy(block.GetComponent<Collider>());
                if (!paints.TryGetValue(id,out var mat))
                {
                    mat = new Material(source);
                    mat.SetFloat("_Meadow",0);
                    Color tint = road ? new Color(.78f,.52f,.25f) :
                        farm ? new Color(.35f,.17f,.05f) :
                        id.StartsWith("Decoration") ? new Color(.13f,.32f,.27f) : new Color(.75f,.23f,.095f);
                    mat.SetVector("_Pigment",tint);
                    paints.Add(id,mat);
                }
                block.GetComponent<Renderer>().sharedMaterial = mat;
                block.transform.position = new Vector3(Value(7),Value(10)+h*.5f,Value(8));
                block.transform.rotation = Quaternion.Euler(0,-45,0);
                block.transform.localScale = new Vector3(Value(3)*.183f,h,Value(4)*.183f);
            }
        }

        void OnDestroy()
        {
            if (footprintRoot) Destroy(footprintRoot);
            foreach (var mat in paints.Values) Destroy(mat);
        }

        void OnEnable()
        {
            lens = GetComponent<Camera>();
            lens.depthTextureMode |= DepthTextureMode.Depth;
            if (Application.IsPlaying(gameObject)) Concept();
        }

        public void Concept()
        {
            lens = GetComponent<Camera>();
            mode = 0;
            lens.orthographic = true;
            lens.orthographicSize = Mathf.Max(1167/64f, 1348/64f/lens.aspect);
            transform.position = new Vector3(0, .56f, -.8285f).normalized * 62;
            transform.LookAt(Vector3.zero);
        }

        public void Village()
        {
            mode = 1;
            lens.orthographic = true;
            lens.orthographicSize = 3.4875f;
            transform.rotation = Quaternion.Euler(30, 0, 0);
            transform.position = new Vector3(-2.5679f,.75f,-4.056f) - transform.forward * 44;
        }

        public void Town()
        {
            mode = 1;
            lens.orthographic = true;
            lens.orthographicSize = 3.4f;
            transform.rotation = Quaternion.Euler(30, 0, 0);
            transform.position = new Vector3(.6f,.75f,-.85f) - transform.forward * 44;
        }

        public void Lab()
        {
            mode = 1;
            lens.orthographic = true;
            lens.orthographicSize = 4.2f;
            transform.rotation = Quaternion.Euler(30, 0, 0);
            transform.position = new Vector3(-.32f,.75f,-9.27f) - transform.forward * 44;
        }

        public void Orbit()
        {
            mode = 2;
            lens.orthographic = false;
            lens.fieldOfView = 44;
            pivot = new Vector3(0,1,0);
            yaw = -36;
            pitch = 27;
            radius = 50;
            Position();
        }

        void Position()
        {
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            transform.position = pivot - transform.forward * radius;
        }

        void LateUpdate()
        {
            if (!Application.IsPlaying(gameObject)) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) Concept();
            if (Input.GetKeyDown(KeyCode.Alpha2)) Village();
            if (Input.GetKeyDown(KeyCode.Alpha3)) Orbit();
            if (Input.GetKeyDown(KeyCode.F)) ToggleFootprints();
            if (mode == 0) lens.orthographicSize = Mathf.Max(1167/64f, 1348/64f/lens.aspect);
            if (mode != 2) return;
            Vector2 delta = new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
            if (Input.GetMouseButton(0))
            {
                yaw += delta.x*3;
                pitch = Mathf.Clamp(pitch-delta.y*3,3,89);
            }
            if (Input.GetMouseButton(1) || Input.GetMouseButton(2))
                pivot -= (transform.right * delta.x + transform.up * delta.y) * (.015f*radius);
            radius = Mathf.Clamp(radius*Mathf.Exp(-.13f*Input.mouseScrollDelta.y),2,90);
            Position();
        }
    }
}
