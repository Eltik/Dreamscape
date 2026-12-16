using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>
    /// Sound. Clips are recordings in Assets/Resources/Audio (cut by Tools/build_audio.py, sources in CREDITS.md).
    /// Files named name_1, name_2 ... are random variations of "name". If a clip is missing, a synthesized
    /// stand-in is used so the game never goes silent.
    /// </summary>
    public class Sfx
    {
        const int Rate = 44100;
        readonly AudioSource[] pool = new AudioSource[10];
        readonly AudioSource loop, loopB;
        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        int next;
        string loopName, loopBName;
        float loopVol, loopTarget, loopBVol, loopBTarget;
        public float Volume = 0.8f;

        public Sfx(GameObject host)
        {
            for (int i = 0; i < pool.Length; i++) { pool[i] = host.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
            loop = host.AddComponent<AudioSource>();
            loop.loop = true; loop.playOnAwake = false;
            loopB = host.AddComponent<AudioSource>();
            loopB.loop = true; loopB.playOnAwake = false;
        }

        AudioClip Get(string n)
        {
            AudioClip[] set;
            if (!clips.TryGetValue(n, out set))
            {
                var found = new List<AudioClip>();
                var single = Resources.Load<AudioClip>("Audio/" + n);
                if (single != null) found.Add(single);
                for (int i = 1; i <= 9; i++)
                {
                    var c = Resources.Load<AudioClip>("Audio/" + n + "_" + i);
                    if (c == null) break;
                    found.Add(c);
                }
                if (found.Count == 0) { var syn = Synth(n); if (syn != null) found.Add(syn); }
                set = found.ToArray();
                clips[n] = set;
            }
            return set.Length == 0 ? null : set[UnityEngine.Random.Range(0, set.Length)];
        }

        public void Play(string n, float vol = 1f, float pitch = 1f)
        {
            var c = Get(n);
            if (c == null) return;
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.pitch = pitch; s.volume = vol * Volume; s.clip = c; s.Play();
        }

        public void Loop(string n, float vol)
        {
            if (loopName != n) { loopName = n; loop.clip = n == null ? null : Get(n); loopVol = 0; if (loop.clip != null) loop.Play(); else loop.Stop(); }
            loopTarget = vol;
        }

        /// <summary>A second looping layer (wind in Level 1, the collapse rumble in Level 2).</summary>
        public void LoopB(string n, float vol)
        {
            if (loopBName != n) { loopBName = n; loopB.clip = n == null ? null : Get(n); loopBVol = 0; if (loopB.clip != null) loopB.Play(); else loopB.Stop(); }
            loopBTarget = vol;
        }

        public void Tick(float udt)
        {
            loopVol = Mathf.MoveTowards(loopVol, loopTarget, udt * 0.6f);
            loop.volume = loopVol * Volume;
            loopBVol = Mathf.MoveTowards(loopBVol, loopBTarget, udt * 1.5f);
            loopB.volume = loopBVol * Volume;
        }

        // ---------- placeholder synthesis ----------
        static AudioClip Build(string n, float seconds, Func<float, float, float> f, bool seamless = false)
        {
            int len = (int)(seconds * Rate);
            var d = new float[len];
            for (int i = 0; i < len; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, i / (float)len), -1, 1);
            if (seamless)
            {
                int x = Rate / 4;
                for (int i = 0; i < x; i++) { float k = i / (float)x; d[i] = d[i] * k + d[len - x + i] * (1 - k); }
                Array.Resize(ref d, len - x);
            }
            var c = AudioClip.Create(n, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float Sin(float hz, float t) { return Mathf.Sin(2 * Mathf.PI * hz * t); }

        static AudioClip Synth(string n)
        {
            var rng = new System.Random(n.GetHashCode());
            float lp = 0;
            Func<float> noise = () => (float)(rng.NextDouble() * 2 - 1);
            switch (n)
            {
                case "hit": return Build(n, 0.3f, (t, k) => { lp += (noise() - lp) * 0.25f; return (lp * 0.9f + Sin(85, t) * 0.8f) * Mathf.Exp(-t * 14); });
                case "land": return Build(n, 0.35f, (t, k) => { lp += (noise() - lp) * 0.12f; return (lp * 1.2f + Sin(60, t) * 0.7f) * Mathf.Exp(-t * 11); });
                case "pickup": return Build(n, 0.5f, (t, k) => (Sin(880, t) * (t < 0.12f ? 1 : 0) + Sin(1320, t) * (t >= 0.1f ? 1 : 0) + Sin(1760, t) * 0.3f) * 0.35f * Mathf.Exp(-t * 5));
                case "jump": return Build(n, 0.16f, (t, k) => Sin(320 + 500 * k, t) * 0.3f * (1 - k));
                case "slide": return Build(n, 0.3f, (t, k) => { lp += (noise() - lp) * (0.3f - 0.25f * k); return lp * 0.5f * (1 - k); });
                case "whoosh": return Build(n, 0.45f, (t, k) => { lp += (noise() - lp) * (0.05f + 0.3f * Mathf.Sin(k * Mathf.PI)); return lp * 0.6f * Mathf.Sin(k * Mathf.PI); });
                case "thunder": return Build(n, 1.8f, (t, k) => { lp += (noise() - lp) * 0.035f; return lp * 3.2f * Mathf.Exp(-t * 2.2f) * (0.6f + 0.4f * Sin(7, t)); });
                case "crumble": return Build(n, 0.5f, (t, k) => { lp += (noise() - lp) * 0.08f; return lp * 1.6f * (1 - k) * (0.5f + 0.5f * Mathf.Abs(Sin(23, t))); });
                case "tick": return Build(n, 0.05f, (t, k) => Sin(2100, t) * 0.4f * Mathf.Exp(-t * 90));
                case "click": return Build(n, 0.07f, (t, k) => Sin(660, t) * 0.3f * (1 - k));
                case "alarm": return Build(n, 1.0f, (t, k) => (t % 0.25f < 0.12f ? 1 : 0) * Mathf.Sign(Sin(1000, t)) * 0.16f);
                case "dream": return Build(n, 6.25f, (t, k) => (Sin(261.6f, t) + Sin(329.6f, t) * 0.8f + Sin(392f, t) * 0.7f + Sin(493.9f, t) * 0.5f + Sin(784f, t) * 0.2f * (0.5f + 0.5f * Sin(0.5f, t))) * 0.07f * (0.75f + 0.25f * Sin(0.32f, t)), true);
                case "nightmare": return Build(n, 6.25f, (t, k) => { lp += (noise() - lp) * 0.01f; return (Sin(55, t) + Sin(58.3f, t) * 0.8f + Sin(82.4f, t) * 0.5f) * 0.13f * (0.7f + 0.3f * Sin(0.4f, t)) + lp * 0.9f; }, true);
                default: return null;
            }
        }
    }

    /// <summary>Tiny debris-particle system (dust, crumbling stone, sparkles).</summary>
    public class Fx
    {
        class P { public Transform T; public Vector3 V; public float Life, Max, Size; public Vector3 Spin; }
        readonly List<P> live = new List<P>();
        readonly Stack<Transform> free = new Stack<Transform>();
        readonly Transform root;

        readonly bool sprites;

        /// <summary>sprites = false: tumbling cubes (debris). true: camera-facing glow dots (sparkles, embers).</summary>
        public Fx(Transform parent, bool sprites = false)
        {
            this.sprites = sprites;
            root = new GameObject(sprites ? "Sparkles" : "Fx").transform; root.SetParent(parent, false);
        }

        public void Burst(Vector3 pos, Material mat, int count, float speed, float size, float life = 0.9f, float gravity = 1f)
        {
            for (int i = 0; i < count; i++)
            {
                Transform t;
                if (free.Count > 0) { t = free.Pop(); t.gameObject.SetActive(true); t.GetComponent<Renderer>().sharedMaterial = mat; }
                else
                {
                    t = Prim.Make(sprites ? PrimitiveType.Quad : PrimitiveType.Cube, root, Vector3.zero, Vector3.one, mat, "p");
                    t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                t.position = pos + UnityEngine.Random.insideUnitSphere * size;
                float s = size * UnityEngine.Random.Range(0.5f, 1.2f);
                t.localScale = Vector3.one * s;
                var v = UnityEngine.Random.onUnitSphere * speed * UnityEngine.Random.Range(0.4f, 1f);
                v.y = Mathf.Abs(v.y) * gravity + (gravity == 0 ? v.y : 0);
                live.Add(new P { T = t, V = v, Life = life * UnityEngine.Random.Range(0.6f, 1f), Max = life, Size = s, Spin = UnityEngine.Random.onUnitSphere * 300 });
            }
            gravityScale = gravity;
        }

        float gravityScale = 1;

        public void Tick(float dt)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.Life -= dt;
                if (p.Life <= 0) { p.T.gameObject.SetActive(false); free.Push(p.T); live.RemoveAt(i); continue; }
                p.V.y -= 14f * gravityScale * dt;
                p.T.position += p.V * dt;
                if (!sprites) p.T.Rotate(p.Spin * dt);
                p.T.localScale = Vector3.one * p.Size * Mathf.Clamp01(p.Life / (p.Max * 0.5f));
            }
        }

        public void Clear()
        {
            foreach (var p in live) { p.T.gameObject.SetActive(false); free.Push(p.T); }
            live.Clear();
        }
    }
}
