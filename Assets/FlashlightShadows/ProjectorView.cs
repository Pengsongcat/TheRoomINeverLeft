using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TRINL.Lighting
{
    /// What the projector shows: only the lit floor of the real room, straight from above, on a second display.
    /// P starts and ends aligning: 1 to 4 choose a corner, the arrow keys move it onto the room's real corner.
    /// The alignment belongs to this computer and is kept by itself.
    /// In a built app it opens on the second screen; in the Editor use TRINL > Projector Window.
    [DefaultExecutionOrder(10)]
    public sealed class ProjectorView : MonoBehaviour
    {
        [Tooltip("The floor's material: how large the lit square is and how it fades at its edge.")]
        public Material floor;
        public Shader shader;
        [Tooltip("2 is the first screen besides the main one.")]
        [Range(2, 8)] public int display = 2;
        [Tooltip("Fine grain that hides the steps between very dark shades. 0: off.")]
        [Range(0, 3)] public float grain = 1;
        [Tooltip("Starts and ends aligning the picture with the real floor.")]
        public Key alignKey = Key.P;

        const string Store = "TRINL.Projector";
        const int Layer = 31; // seen by this camera only, and nothing else is drawn on it for others

        // Where the room's corners are on the screen, 0 to 1 from the lower left: front left, front right, back right, back left
        [System.Serializable]
        sealed class Placing
        {
            public bool moved;
            public Vector2[] corners = new Vector2[4];
        }

        Placing placing = new();
        Camera cam;
        Material mat;
        Mesh sheet;
        int corner;
        float held;

        public bool Aligning { get; private set; }
        public Camera Camera => cam;
        public Vector2 Corner(int i) => placing.corners[i];

        void OnEnable()
        {
            var o = new GameObject("Projector Camera");
            o.transform.SetParent(transform, false);
            cam = o.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << Layer;
            cam.orthographic = true;
            cam.allowHDR = cam.allowMSAA = false;
            cam.targetDisplay = display - 1;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            var more = cam.GetUniversalAdditionalCameraData();
            more.renderPostProcessing = more.renderShadows = more.allowXRRendering = false;

            mat = new Material(shader);
            sheet = new Mesh { vertices = new[] { Vector3.zero, Vector3.up, new Vector3(1, 1), Vector3.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f) };
            placing = new Placing();
            if (PlayerPrefs.HasKey(Store)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Store), placing);
            if (placing.corners is not { Length: 4 }) placing = new Placing();
#if !UNITY_EDITOR
            if (Display.displays.Length >= display) Display.displays[display - 1].Activate();
#endif
        }

        void OnDisable()
        {
            if (cam) Destroy(cam.gameObject);
            Destroy(mat);
            Destroy(sheet);
            Aligning = false;
        }

        void Update()
        {
            if (!placing.moved) Fit();
            var k = Keyboard.current;
            if (k == null) return;
            if (alignKey != Key.None && k[alignKey].wasPressedThisFrame) Aligning = !Aligning;
            if (!Aligning) return;

            for (int i = 0; i < 4; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) corner = i;
            if (k.digit0Key.wasPressedThisFrame) Turn();
            if (k.backspaceKey.wasPressedThisFrame)
            {
                placing.moved = false;
                Fit();
                PlayerPrefs.DeleteKey(Store);
            }
            var way = new Vector2((k.rightArrowKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed ? 1 : 0), (k.upArrowKey.isPressed ? 1 : 0) - (k.downArrowKey.isPressed ? 1 : 0));
            if (way == Vector2.zero)
            {
                if (held > 0) Save();
                held = 0;
                return;
            }
            // One pixel at a tap, then on and on while the key is held
            float pixels = held == 0 ? 1 : held > .35f ? 60 * Time.unscaledDeltaTime : 0;
            held += Time.unscaledDeltaTime;
            if (k.shiftKey.isPressed) pixels *= 10;
            Move(corner, way * pixels);
        }

        /// Moves a corner by this many pixels, unless the picture would fold over.
        public void Move(int which, Vector2 pixels)
        {
            var was = placing.corners[which];
            placing.corners[which] += new Vector2(pixels.x / Mathf.Max(1, cam.pixelWidth), pixels.y / Mathf.Max(1, cam.pixelHeight));
            if (Folds()) placing.corners[which] = was;
            else placing.moved = true;
        }

        // The next quarter turn, for a projector that hangs the other way round
        void Turn()
        {
            var c = placing.corners;
            placing.corners = new[] { c[1], c[2], c[3], c[0] };
            placing.moved = true;
            Save();
        }

        void Save()
        {
            PlayerPrefs.SetString(Store, JsonUtility.ToJson(placing));
            PlayerPrefs.Save();
        }

        // The largest square in the middle of the screen, the front wall at the top
        void Fit()
        {
            float w = Mathf.Max(1, cam.pixelWidth), h = Mathf.Max(1, cam.pixelHeight), side = Mathf.Min(w, h);
            float x = side / w / 2, y = side / h / 2;
            placing.corners = new[] { new Vector2(.5f - x, .5f + y), new Vector2(.5f + x, .5f + y), new Vector2(.5f + x, .5f - y), new Vector2(.5f - x, .5f - y) };
        }

        bool Folds()
        {
            var c = placing.corners;
            float sign = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = c[(i + 1) % 4] - c[i], b = c[(i + 2) % 4] - c[(i + 1) % 4];
                float turn = a.x * b.y - a.y * b.x;
                if (Mathf.Abs(turn) < .002f || turn * sign < 0) return true;
                sign = turn;
            }
            return false;
        }

        // From the floor (0 to 1 from the back left corner) to the screen, seen in perspective; the shader needs the way back
        Matrix4x4 ToFloor()
        {
            Vector2 a = placing.corners[3], b = placing.corners[2], c = placing.corners[1], d = placing.corners[0];
            Vector2 e = b - c, f = d - c, g = a - b + c - d;
            float det = e.x * f.y - e.y * f.x, u = (g.x * f.y - g.y * f.x) / det, v = (e.x * g.y - e.y * g.x) / det;
            var m = Matrix4x4.identity;
            m.SetRow(0, new Vector4(b.x - a.x + u * b.x, d.x - a.x + v * d.x, a.x, 0));
            m.SetRow(1, new Vector4(b.y - a.y + u * b.y, d.y - a.y + v * d.y, a.y, 0));
            m.SetRow(2, new Vector4(u, v, 1, 0));
            m = m.inverse;
            return m;
        }

        void LateUpdate()
        {
            float room = floor ? floor.GetFloat("_Room") : 5;
            mat.SetFloat("_Room", room);
            mat.SetFloat("_Edge", floor ? floor.GetFloat("_Edge") : .7f);
            mat.SetFloat("_Grain", grain);
            mat.SetMatrix("_ToFloor", ToFloor());
            mat.SetVector("_Align", new Vector4(Aligning ? 1 : 0, corner, room, Time.frameCount % 61 * 13));
            Graphics.DrawMesh(sheet, cam.transform.position + cam.transform.forward, Quaternion.identity, mat, Layer, cam);
        }

        [GUITarget(0)]
        void OnGUI()
        {
            if (!Aligning) return;
            var box = new Rect(Screen.width / 2f - 250, 12, 500, 70);
            GUI.color = new Color(0, 0, 0, .8f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            string[] names = { "front left", "front right", "back right", "back left" };
            GUI.Label(new Rect(box.x + 12, box.y + 6, 480, 60), $"Aligning the projector: {names[corner]} corner\n1 2 3 4  corner     Arrows  move (Shift: faster)     0  quarter turn\nBackspace  start over     {alignKey}  done (kept on this computer)");
        }
    }
}
