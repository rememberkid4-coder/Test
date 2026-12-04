using UnityEngine;

namespace Gape
{
    /// In-headset overlays on quads just in front of the eyes: the dread vignette, the red hurt tint and impact
    /// flash, blood on your eyes, and the black cut.
    public class Overlay : MonoBehaviour
    {
        public static Overlay I;
        public Material OverlayMat;   // GAPE/Overlay
        Renderer fear, red, black, blood;
        Texture2D bloodTex; Color32[] bloodPx; bool bloodDirty;
        public float Flash, Hurt, Fade, FearV;
        static readonly int ColorId = Shader.PropertyToID("_Color"), TexId = Shader.PropertyToID("_MainTex");
        const int BN = 512;

        void Awake()
        {
            I = this;
            fear = Quad("Fear", 0.13f, 0.5f, Radial(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 1), 0.3f), 3000);
            red = Quad("Red", 0.12f, 0.7f, Radial(new Color(0.47f, 0, 0, 0.35f), new Color(0.59f, 0, 0, 0.8f), new Color(0.24f, 0, 0, 1), 0.31f), 3001);
            bloodTex = new Texture2D(BN, BN, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; bloodPx = new Color32[BN * BN]; ClearBlood();
            blood = Quad("Blood", 0.115f, 0.6f, bloodTex, 3002);
            black = Quad("Black", 0.11f, 0.7f, Texture2D.whiteTexture, 3010);
            Set(black, Color.black, 0); Set(fear, Color.white, 0); Set(red, Color.white, 0); Set(blood, Color.white, 1); blood.enabled = false;
        }

        Renderer Quad(string n, float z, float size, Texture tex, int queue)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = n;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(0, 0, z); go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = new Material(OverlayMat) { renderQueue = queue }; r.sharedMaterial.SetTexture(TexId, tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
            return r;
        }

        static Texture2D Radial(Color c0, Color c1, Color c2, float inner)
        {
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * N + x] = r < inner ? c0 : r < 0.6f ? Color.Lerp(c0, c1, (r - inner) / (0.6f - inner)) : Color.Lerp(c1, c2, Mathf.Clamp01((r - 0.6f) / 0.4f));
            }
            t.SetPixels(px); t.Apply(); return t;
        }

        static void Set(Renderer r, Color c, float a) { c.a = a; r.sharedMaterial.SetColor(ColorId, c); r.enabled = a > 0.01f; }

        /// Blood on your eyes: splashes, spatter and runs, mostly towards the edges.
        public void BloodScreen(int n)
        {
            for (int k = 0; k < n; k++)
            {
                float a = U.R(0, 6.283f), r = U.R(0.18f, 0.46f) * BN, x = BN / 2 + Mathf.Cos(a) * r, y = BN / 2 + Mathf.Sin(a) * r * 0.9f, s = U.R(18, 55);
                var col = new Color32((byte)(90 + Random.value * 40), 0, 0, (byte)(U.R(0.75f, 0.95f) * 255));
                Disc(x, y, s, col);
                for (int i = 0; i < 14; i++) { float b = U.R(0, 6.283f), q = s * U.R(0.9f, 2.6f); Disc(x + Mathf.Cos(b) * q, y + Mathf.Sin(b) * q, U.R(2, s * 0.28f), col); }
                for (int i = 0; i < 3; i++) { float dx = x + U.R(-s * 0.6f, s * 0.6f), len = U.R(30, 140), w = U.R(3, 9); Box(dx - w / 2, y - len, w, len, col); Disc(dx, y - len, w * 0.8f, col); }
            }
            bloodDirty = true; blood.enabled = true;
        }

        void Disc(float cx, float cy, float r, Color32 c)
        {
            int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(BN - 1, (int)(cx + r)), y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(BN - 1, (int)(cy + r));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float dx = x - cx, dy = y - cy; if (dx * dx + dy * dy <= r * r) Over(x, y, c); }
        }
        void Box(float bx, float by, float w, float h, Color32 c)
        {
            int x0 = Mathf.Max(0, (int)bx), x1 = Mathf.Min(BN - 1, (int)(bx + w)), y0 = Mathf.Max(0, (int)by), y1 = Mathf.Min(BN - 1, (int)(by + h));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Over(x, y, c);
        }
        void Over(int x, int y, Color32 c)
        {
            ref var d = ref bloodPx[y * BN + x]; float a = c.a / 255f, da = d.a / 255f, oa = a + da * (1 - a);
            if (oa <= 0) return;
            d = new Color32((byte)((c.r * a + d.r * da * (1 - a)) / oa), 0, 0, (byte)(oa * 255));
        }

        public void ClearBlood()
        {
            for (int i = 0; i < bloodPx.Length; i++) bloodPx[i] = new Color32(0, 0, 0, 0);
            bloodDirty = true; if (blood) blood.enabled = false;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Flash = Mathf.Max(0, Flash - dt * 1.8f);
            Set(red, Color.white, Mathf.Min(1, Flash * 0.9f + Hurt));
            Set(black, Color.black, Fade);
            Set(fear, Color.white, FearV);
            if (bloodDirty) { bloodTex.SetPixels32(bloodPx); bloodTex.Apply(false); bloodDirty = false; }
        }
    }
}
