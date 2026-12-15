using System;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>Placeholder UI art drawn in code (hearts, pills, glows) until the UI team supplies sprites.</summary>
    public static class Tex
    {
        static Sprite pill, card, heart, circle, glow, clock;
        static Texture2D glowTex;

        static Texture2D Make(int w, int h, Func<float, float, float> alpha, int ss = 3)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            a += alpha((x + (sx + 0.5f) / ss) / w, (y + (sy + 0.5f) / ss) / h);
                    px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(a / (ss * ss)));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Sprite Sliced(Texture2D t, int border)
        {
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        static float RoundRect(float u, float v, float r)
        {
            float x = Mathf.Abs(u - 0.5f) - (0.5f - r), y = Mathf.Abs(v - 0.5f) - (0.5f - r);
            float d = new Vector2(Mathf.Max(x, 0), Mathf.Max(y, 0)).magnitude + Mathf.Min(Mathf.Max(x, y), 0) - r;
            return d <= 0 ? 1 : 0;
        }

        public static Sprite Pill { get { if (pill == null) pill = Sliced(Make(64, 64, (u, v) => RoundRect(u, v, 0.5f)), 31); return pill; } }
        public static Sprite Card { get { if (card == null) card = Sliced(Make(96, 96, (u, v) => RoundRect(u, v, 0.3f)), 30); return card; } }

        public static Sprite Heart
        {
            get
            {
                if (heart == null)
                    heart = Sprite.Create(Make(64, 64, (u, v) =>
                    {
                        float x = (u - 0.5f) * 2.7f, y = (v - 0.5f) * 2.7f + 0.2f;
                        float k = x * x + y * y - 1;
                        return k * k * k - x * x * y * y * y <= 0 ? 1 : 0;
                    }), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
                return heart;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                    circle = Sprite.Create(Make(64, 64, (u, v) => new Vector2(u - 0.5f, v - 0.5f).magnitude <= 0.48f ? 1 : 0),
                        new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
                return circle;
            }
        }

        public static Texture2D GlowTexture
        {
            get
            {
                if (glowTex == null)
                    glowTex = Make(64, 64, (u, v) =>
                    {
                        float r = Mathf.Clamp01(new Vector2(u - 0.5f, v - 0.5f).magnitude * 2);
                        return (1 - r) * (1 - r);
                    }, 1);
                return glowTex;
            }
        }

        public static Sprite Glow
        {
            get { if (glow == null) glow = Sprite.Create(GlowTexture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f)); return glow; }
        }

        static float Seg(float u, float v, float ax, float ay, float bx, float by, float w)
        {
            Vector2 p = new Vector2(u, v), a = new Vector2(ax, ay), b = new Vector2(bx, by);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            return (p - (a + (b - a) * t)).magnitude <= w ? 1 : 0;
        }

        public static Sprite ClockIcon
        {
            get
            {
                if (clock == null)
                    clock = Sprite.Create(Make(64, 64, (u, v) =>
                    {
                        float r = new Vector2(u - 0.5f, v - 0.5f).magnitude;
                        float ring = (r > 0.36f && r < 0.46f) ? 1 : 0;
                        return Mathf.Max(ring, Mathf.Max(Seg(u, v, 0.5f, 0.5f, 0.5f, 0.76f, 0.04f), Seg(u, v, 0.5f, 0.5f, 0.66f, 0.5f, 0.04f)));
                    }), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
                return clock;
            }
        }
    }
}
