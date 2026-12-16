using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dreamscape
{
    /// <summary>
    /// Generated art: painted-style cloud sprites, stone textures, mist, rock meshes, and the post-processing stack.
    /// "Dreamscape > Setup Project" bakes the textures to Assets/Resources/Art/Generated so artists can paint over them;
    /// if a file is missing the game generates it on the fly.
    /// </summary>
    public static class Gfx
    {
        // ---------- noise ----------
        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(s * 362437);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        static float Value(float x, float y, int seed, int wrap)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int xa = ((x0 % wrap) + wrap) % wrap, xb = (xa + 1) % wrap, ya = ((y0 % wrap) + wrap) % wrap, yb = (ya + 1) % wrap;
            return Mathf.Lerp(Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx), Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx), fy);
        }

        /// <summary>Tileable fractal noise, u,v in 0..1.</summary>
        static float Fbm(float u, float v, int seed, int cells, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(u * cells, v * cells, seed + o * 17, cells) * amp;
                norm += amp; amp *= 0.5f; cells *= 2;
            }
            return sum / norm;
        }

        // ---------- textures ----------
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        static Texture2D Cached(string name, System.Func<Texture2D> make)
        {
            Texture2D t;
            if (cache.TryGetValue(name, out t) && t != null) return t;
            t = Resources.Load<Texture2D>("Art/Generated/" + name);
            if (t == null) t = make();
            cache[name] = t;
            return t;
        }

        public const int CloudVariants = 6;
        public static Texture2D CloudTex(int i) { return Cached("Cloud" + i, () => Cloud(i)); }
        public static Texture2D MistTex { get { return Cached("Mist", Mist); } }

        /// <summary>
        /// A cumulus cloud in the style of the team's sky painting: scalloped lobes, cream highlights,
        /// pink mid-tones, lavender shadows and a thin outline. The base fades out so it can sit on a tunnel wall.
        /// </summary>
        public static Texture2D Cloud(int seed)
        {
            const int N = 512;
            var rng = new System.Random(seed * 7919 + 13);
            System.Func<float> rnd = () => (float)rng.NextDouble();
            int lobes = 12 + rng.Next(6);
            var cx = new float[lobes]; var cy = new float[lobes]; var cr = new float[lobes];
            for (int i = 0; i < lobes; i++)
            {
                float x = 0.14f + 0.72f * (i + rnd() * 0.8f) / lobes;
                float arch = Mathf.Sin(Mathf.InverseLerp(0.1f, 0.9f, x) * Mathf.PI);
                cx[i] = x;
                cy[i] = 0.34f + arch * (0.16f + rnd() * 0.2f) + (i % 3 == 0 ? -0.08f : 0);
                cr[i] = 0.075f + arch * 0.07f + rnd() * 0.05f;
            }
            // paint back (top) to front (bottom)
            var order = new int[lobes];
            for (int i = 0; i < lobes; i++) order[i] = i;
            System.Array.Sort(order, (a, b) => cy[b].CompareTo(cy[a]));
            Color hi = new Color(1f, 0.97f, 0.9f), mid = Color.Lerp(new Color(1f, 0.8f, 0.9f), new Color(0.9f, 0.8f, 1f), rnd());
            Color lo = new Color(0.78f, 0.69f, 0.96f), deep = new Color(0.63f, 0.57f, 0.88f), line = new Color(0.5f, 0.42f, 0.74f);
            Vector2 light = new Vector2(-0.45f, 0.89f);
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    int top = -1; float dTop = 0, sdf = 1;
                    foreach (int i in order)
                    {
                        float d = Mathf.Sqrt((u - cx[i]) * (u - cx[i]) + (v - cy[i]) * (v - cy[i])) - cr[i];
                        if (d < sdf) sdf = d;
                        if (d < 0) { top = i; dTop = d; }
                    }
                    if (top < 0) { px[y * N + x] = new Color(hi.r, hi.g, hi.b, 0); continue; }
                    float nl = ((u - cx[top]) * light.x + (v - cy[top]) * light.y) / cr[top];      // -1 shadow side .. 1 lit side
                    Color c = Color.Lerp(deep, lo, Mathf.SmoothStep(-0.75f, -0.45f, nl));
                    c = Color.Lerp(c, mid, Mathf.SmoothStep(-0.3f, -0.05f, nl));
                    c = Color.Lerp(c, hi, Mathf.SmoothStep(0.3f, 0.55f, nl));
                    float rim = Mathf.SmoothStep(-0.012f, -0.003f, dTop);                              // drawn outline on each lobe
                    c = Color.Lerp(c, line, rim * (nl < 0.2f ? 0.75f : 0.3f));
                    float a = Mathf.SmoothStep(0, -0.006f, sdf) * Mathf.SmoothStep(0.12f, 0.34f, v);   // soft edge, base fades out
                    px[y * N + x] = new Color(c.r, c.g, c.b, a);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels(px); t.Apply();
            return t;
        }

        /// <summary>Soft drifting mist: white with a noisy alpha that fades at the edges.</summary>
        public static Texture2D Mist()
        {
            const int N = 256;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    float n = Fbm(u, v, 91, 4, 4);
                    float edge = Mathf.SmoothStep(0, 0.3f, v) * Mathf.SmoothStep(1, 0.6f, v) * Mathf.SmoothStep(0, 0.2f, u) * Mathf.SmoothStep(1, 0.8f, u);
                    px[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01((n - 0.3f) * 2.2f) * edge);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels(px); t.Apply();
            return t;
        }

        static float StoneHeight(float u, float v)
        {
            // worn stone: broad lumps, grit, and cracks along cell borders
            float lumps = Fbm(u, v, 5, 4, 4);
            float grit = Fbm(u, v, 31, 32, 2);
            const int C = 5;
            float best = 9, second = 9;
            int cx = Mathf.FloorToInt(u * C), cy = Mathf.FloorToInt(v * C);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = cx + i, gy = cy + j, wx = ((gx % C) + C) % C, wy = ((gy % C) + C) % C;
                    float px = gx + Hash(wx, wy, 7), py = gy + Hash(wx, wy, 8);
                    float d = (u * C - px) * (u * C - px) + (v * C - py) * (v * C - py);
                    if (d < best) { second = best; best = d; } else if (d < second) second = d;
                }
            float crack = Mathf.SmoothStep(0.0f, 0.09f, Mathf.Sqrt(second) - Mathf.Sqrt(best));
            return lumps * 0.55f + grit * 0.15f + crack * 0.3f;
        }

        public static void Stone(out Texture2D albedo, out Texture2D normal)
        {
            const int N = 512;
            var h = new float[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) h[y * N + x] = StoneHeight((x + 0.5f) / N, (y + 0.5f) / N);
            var a = new Color[N * N]; var n = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float c = h[y * N + x];
                    float dx = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], dy = h[((y + 1) % N) * N + x] - h[((y + N - 1) % N) * N + x];
                    var nv = new Vector3(-dx * 9, -dy * 9, 1).normalized;
                    float tone = Mathf.Lerp(0.42f, 1.05f, c);
                    a[y * N + x] = new Color(0.44f * tone, 0.45f * tone, 0.55f * tone, 1);
                    n[y * N + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1);
                }
            albedo = new Texture2D(N, N, TextureFormat.RGBA32, true); albedo.SetPixels(a); albedo.Apply();
            normal = new Texture2D(N, N, TextureFormat.RGBA32, true, true); normal.SetPixels(n); normal.Apply();
        }

        // ---------- meshes ----------
        static readonly Dictionary<int, Mesh> rocks = new Dictionary<int, Mesh>();

        /// <summary>A faceted low-poly rock. taper > 0 pinches the top into a spire.</summary>
        public static Mesh Rock(int seed, float rough = 0.32f, float taper = 0f)
        {
            int key = seed * 100 + Mathf.RoundToInt(taper * 10) * 10 + Mathf.RoundToInt(rough * 9);
            Mesh m;
            if (rocks.TryGetValue(key, out m) && m != null) return m;
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int pass = 0; pass < 2; pass++)
            {
                var mid = new Dictionary<long, int>();
                var nf = new List<int>();
                System.Func<int, int, int> M = (a, b) =>
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int idx;
                    if (!mid.TryGetValue(k, out idx)) { idx = v.Count; v.Add(((v[a] + v[b]) * 0.5f).normalized); mid[k] = idx; }
                    return idx;
                };
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2], ab = M(a, b), bc = M(b, c), ca = M(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 d = v[i];
                float n = (Mathf.PerlinNoise(d.x * 1.6f + seed * 3.1f, d.y * 1.6f) + Mathf.PerlinNoise(d.y * 1.6f + seed * 1.7f, d.z * 1.6f) + Mathf.PerlinNoise(d.z * 1.6f, d.x * 1.6f + seed * 5.3f)) / 3f;
                Vector3 p = d * (1 + rough * (n - 0.5f) * 2.4f);
                float k = 1 - taper * Mathf.Pow((p.y + 1) * 0.5f, 0.8f);
                v[i] = new Vector3(p.x * k, p.y, p.z * k);
            }
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                Vector3 a = v[f[i]], b = v[f[i + 1]], c = v[f[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0) { var s = b; b = c; c = s; }   // keep faces outward
                tris.Add(verts.Count); verts.Add(a); tris.Add(verts.Count); verts.Add(b); tris.Add(verts.Count); verts.Add(c);
            }
            m = new Mesh { name = "Rock" + key };
            m.SetVertices(verts); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            rocks[key] = m;
            return m;
        }

        public static Transform MeshObject(Mesh mesh, Transform parent, Vector3 pos, Vector3 scale, Material mat, string name)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<MeshFilter>().sharedMesh = mesh;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return g.transform;
        }
    }

    /// <summary>Post-processing: bloom, vignette, colour grading and a brief colour-fringe kick when hurt.</summary>
    public class Post
    {
        readonly Bloom bloom; readonly Vignette vignette; readonly ColorAdjustments color; readonly ChromaticAberration fringe;
        float kick;

        public Post(GameObject host)
        {
            var vol = host.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 50;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            vol.sharedProfile = p;
            bloom = p.Add<Bloom>(true); vignette = p.Add<Vignette>(true); color = p.Add<ColorAdjustments>(true); fringe = p.Add<ChromaticAberration>(true);
            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            bloom.threshold.Override(1.0f); bloom.scatter.Override(0.72f);
            vignette.smoothness.Override(0.45f);
            Set(0.5f, 0.2f, 5, 5, Color.white, 0);
        }

        public void Set(float bloomAmount, float vignetteAmount, float saturation, float contrast, Color filter, float exposure)
        {
            bloom.intensity.Override(bloomAmount);
            vignette.intensity.Override(vignetteAmount);
            color.saturation.Override(saturation);
            color.contrast.Override(contrast);
            color.colorFilter.Override(filter);
            color.postExposure.Override(exposure);
        }

        public void Kick() { kick = 1; }

        public void Tick(float dt)
        {
            kick = Mathf.MoveTowards(kick, 0, dt * 2.2f);
            fringe.intensity.Override(kick);
        }
    }
}
