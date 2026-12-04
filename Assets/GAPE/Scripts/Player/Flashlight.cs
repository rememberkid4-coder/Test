using UnityEngine;

namespace Gape
{
    /// The torch: an LED spot shaped by a reflector cookie (hotspot, dark gap, faint ring, wide dim spill) with soft
    /// shadows, a faint beam in the night air, dust that glints only inside the cone, and a loose contact that
    /// flickers - much worse when the thing is near. Fear.Kill switches it fully dead for scares.
    public class Flashlight : MonoBehaviour
    {
        public static Flashlight Local;
        public Light Spot;
        public Renderer Beam, Lens;
        public bool On = true;
        public bool IsLocal = true;
        float flicker, t;
        static Texture2D cookie;
        MaterialPropertyBlock mpb;
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int GLightPos = Shader.PropertyToID("_GapeTorchPos"), GLightDir = Shader.PropertyToID("_GapeTorchDir"), GLightOn = Shader.PropertyToID("_GapeTorchOn");

        public float Level { get; private set; }
        public Vector3 Pos => Spot ? Spot.transform.position : transform.position;
        public Vector3 Dir => Spot ? Spot.transform.forward : transform.forward;

        void Awake()
        {
            if (IsLocal) Local = this;
            mpb = new MaterialPropertyBlock();
            if (!Spot) Spot = GetComponentInChildren<Light>();
            if (Spot)
            {
                Spot.type = LightType.Spot; Spot.range = Torch.Range; Spot.spotAngle = Torch.Angle; Spot.innerSpotAngle = Torch.InnerAngle;
                Spot.color = new Color(1f, 0.945f, 0.863f); Spot.intensity = Torch.Intensity;
                Spot.shadows = LightShadows.Soft; Spot.shadowNearPlane = 0.06f; Spot.shadowBias = 0.02f; Spot.shadowNormalBias = 0.4f;
                Spot.cookie = Cookie();
            }
        }

        public static Texture2D Cookie()
        {
            if (cookie) return cookie;
            const int N = 256; cookie = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, name = "TorchCookie" };
            float[] o = { 0, 0.1f, 0.17f, 0.22f, 0.27f, 0.31f, 0.335f, 0.36f, 0.45f, 0.62f, 0.8f, 0.94f, 1f };
            float[] v = { 1, 0.99f, 0.886f, 0.612f, 0.369f, 0.486f, 0.557f, 0.384f, 0.227f, 0.137f, 0.071f, 0.02f, 0 };
            var rnd = new Rng(4242); var px = new Color32[N * N];
            var facets = new float[14 * 3]; for (int i = 0; i < 14; i++) { facets[i * 3] = rnd.Range(12, 118) / 128f; facets[i * 3 + 1] = rnd.Range(0.05f, 0.14f); facets[i * 3 + 2] = rnd.Range(0.8f, 2.6f) / 128f; }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy), val = 0;
                if (r < 1) for (int k = 1; k < o.Length; k++) if (r <= o[k]) { val = Mathf.Lerp(v[k - 1], v[k], (r - o[k - 1]) / (o[k] - o[k - 1])); break; }
                for (int i = 0; i < 14; i++) if (Mathf.Abs(r - facets[i * 3]) < facets[i * 3 + 2]) val *= 1 - facets[i * 3 + 1];   // reflector facets
                byte b = (byte)(Mathf.Clamp01(val) * 255); px[y * N + x] = new Color32(b, b, b, b);
            }
            cookie.SetPixels32(px); cookie.Apply(false, true);
            return cookie;
        }

        public void Toggle() { On = !On; Sfx.Play(S.Click); }

        void Update()
        {
            float dt = Time.deltaTime; t += dt;
            float nf = IsLocal ? Fear.Interf : 0f;
            flicker -= dt;
            if (flicker < (nf > 0.15f ? -0.5f : -6f) && Random.value < dt * (Torch.FlickerOdds + nf * Dread.FlickerNear)) flicker = U.R(0.12f, 0.45f) * (1 + nf * 2.5f);
            float k = (IsLocal && Fear.Kill > 0) ? 0 : flicker > 0 ? (Mathf.Sin(t * 83) * Mathf.Sin(t * 29) > 0.1f ? 0.85f : 0.12f) : 1;
            Level = On ? k : 0;
            if (Spot) { Spot.intensity = Torch.Intensity * Level; Spot.enabled = Level > 0.02f; }
            mpb.SetFloat(AlphaId, Level);
            if (Beam) { Beam.enabled = Level > 0.05f; Beam.SetPropertyBlock(mpb); }
            if (Lens) { Lens.enabled = Level > 0.05f; Lens.SetPropertyBlock(mpb); }
            if (IsLocal)
            {
                Shader.SetGlobalVector(GLightPos, Pos); Shader.SetGlobalVector(GLightDir, Dir); Shader.SetGlobalFloat(GLightOn, Level);
            }
        }

        /// A flicker burst (grabbed, the thing bolting past you).
        public void Burst(float sec) { flicker = Mathf.Max(flicker, sec); }
    }
}
