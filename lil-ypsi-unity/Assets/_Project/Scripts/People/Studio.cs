using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LilYpsi.People
{
    /// <summary>
    /// A small photo studio high above the city, for the Character Creator. Its camera films one person onto a picture that
    /// the menu shows. It has its own lamp, so the character looks the same by day and by night.
    /// </summary>
    public class Studio : MonoBehaviour
    {
        static readonly Vector3 High = new(0f, 900f, 0f);
        const float Angle = 24f, Sharpest = 1400f;

        Camera lens;
        Mesh disc;
        float yaw = 158f, low, high, wide;

        public PersonBody Body { get; private set; }
        public Camera Lens => lens;
        public RenderTexture Film { get; private set; }

        public static Studio Make(CharacterProfile look)
        {
            var studio = new GameObject("Studio").AddComponent<Studio>();
            studio.transform.position = High;
            studio.Body = PersonBody.Make(studio.transform, look);
            studio.Body.InStudio = true;
            studio.MakeFloor();

            studio.lens = new GameObject("Studio camera").AddComponent<Camera>();
            studio.lens.transform.SetParent(studio.transform, false);
            (studio.lens.clearFlags, studio.lens.backgroundColor) = (CameraClearFlags.SolidColor, new Color(0.062f, 0.075f, 0.095f));
            (studio.lens.fieldOfView, studio.lens.nearClipPlane, studio.lens.farClipPlane, studio.lens.allowHDR) = (Angle, 0.3f, 14f, false);
            UniversalAdditionalCameraData more = studio.lens.GetUniversalAdditionalCameraData();
            (more.renderPostProcessing, more.renderShadows) = (false, false);
            studio.Frame(0f, 1.95f, 1.1f, true);
            return studio;
        }

        void MakeFloor()
        {
            const int sides = 40;
            var points = new Vector3[sides + 1];
            var colours = new Color[sides + 1];
            var ups = new Vector3[sides + 1];
            var faces = new int[sides * 3];
            (colours[0], ups[0]) = (new Color(0.2f, 0.22f, 0.25f, 0.1f), Vector3.up);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                (points[i + 1], colours[i + 1], ups[i + 1]) = (new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.95f, new Color(0.045f, 0.05f, 0.06f, 0.1f), Vector3.up);
                (faces[i * 3], faces[i * 3 + 1], faces[i * 3 + 2]) = (0, (i + 1) % sides + 1, i + 1);
            }
            disc = new Mesh { vertices = points, normals = ups, colors = colours, uv = new Vector2[sides + 1], triangles = faces };
            var floor = new GameObject("Floor", typeof(MeshFilter), typeof(MeshRenderer));
            floor.transform.SetParent(transform, false);
            floor.GetComponent<MeshFilter>().sharedMesh = disc;
            var looks = floor.GetComponent<MeshRenderer>();
            looks.sharedMaterial = GearSet.Get.strap;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Studio", 1f);
            looks.SetPropertyBlock(block);
        }

        /// <summary>The picture gets this many dots.</summary>
        public void SetSize(float width, float height)
        {
            float shrink = Mathf.Min(1f, Sharpest / Mathf.Max(width, height, 1f));
            int w = Mathf.Max(16, Mathf.RoundToInt(width * shrink)), h = Mathf.Max(16, Mathf.RoundToInt(height * shrink));
            if (Film != null && Film.width == w && Film.height == h) return;
            if (Film != null) { lens.targetTexture = null; Destroy(Film); }
            Film = new RenderTexture(w, h, 24) { antiAliasing = 4, name = "Character" };
            lens.targetTexture = Film;
        }

        /// <summary>What has to be in the picture, in metres above the floor.</summary>
        public void Frame(float from, float to, float width, bool now = false)
        {
            (goalLow, goalHigh, goalWide) = (from, to, width);
            if (now) (low, high, wide) = (from, to, width);
            Place();
        }
        float goalLow, goalHigh, goalWide;

        public void Turn(float degrees) => yaw += degrees;
        public void Face(float degrees) => yaw = degrees;

        void Update()
        {
            float part = 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime);
            (low, high, wide) = (Mathf.Lerp(low, goalLow, part), Mathf.Lerp(high, goalHigh, part), Mathf.Lerp(wide, goalWide, part));
            Place();
        }

        void Place()
        {
            if (lens == null) return;
            float aspect = Film != null ? (float)Film.width / Film.height : 1f, half = Mathf.Max((high - low) / 2f, wide / 2f / aspect);
            lens.transform.localPosition = new Vector3(0f, (low + high) / 2f + 0.06f * half, half / Mathf.Tan(Angle / 2f * Mathf.Deg2Rad) + 0.15f);
            lens.transform.localRotation = Quaternion.Euler(1.5f, 180f, 0f);
            Body.transform.localRotation = Quaternion.Euler(0f, yaw - 180f, 0f);
        }

        void OnDestroy()
        {
            if (Film != null) Destroy(Film);
            Destroy(disc);
        }
    }
}
