using System.Collections.Generic;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>Material and primitive helpers. Base materials are created by Dreamscape > Setup Project.</summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> bases = new Dictionary<string, Material>();
        static readonly Dictionary<int, Material> shared = new Dictionary<int, Material>();

        static Material Base(string n)
        {
            Material m;
            if (!bases.TryGetValue(n, out m) || m == null)
            {
                m = Resources.Load<Material>("Materials/" + n);
                if (m == null) Debug.LogError("[DS] Missing material Resources/Materials/" + n + " - run Dreamscape > Setup Project");
                bases[n] = m;
            }
            return m;
        }

        public static Material NewLit(Color c, float smooth = 0.1f)
        {
            var m = new Material(Base("Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        public static Material NewEmissive(Color c, Color e)
        {
            var m = new Material(Base("LitEmissive"));
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", e);
            return m;
        }

        public static Material NewUnlit(Color c) { var m = new Material(Base("Unlit")); m.SetColor("_BaseColor", c); return m; }

        public static Material NewFade(Color c, Texture t = null)
        {
            var m = new Material(Base("UnlitFade"));
            m.SetColor("_BaseColor", c);
            if (t != null) m.SetTexture("_BaseMap", t);
            return m;
        }

        public static Material NewAdd(Color c, Texture t = null)
        {
            var m = new Material(Base("UnlitAdd"));
            m.SetColor("_BaseColor", c);
            if (t != null) m.SetTexture("_BaseMap", t);
            return m;
        }

        /// <summary>Cached lit material, shared between every object of the same colour.</summary>
        public static Material Lit(Color c)
        {
            int key = ((Color32)c).GetHashCode();
            Material m;
            if (!shared.TryGetValue(key, out m) || m == null) { m = NewLit(c); shared[key] = m; }
            return m;
        }
    }

    public static class Prim
    {
        public static Transform Make(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, string name = null)
        {
            var g = GameObject.CreatePrimitive(type);
            var col = g.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            if (name != null) g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g.transform;
        }

        /// <summary>A camera-facing soft glow.</summary>
        public static Transform Glow(Transform parent, Vector3 localPos, float size, Color c)
        {
            var t = Make(PrimitiveType.Quad, parent, localPos, Vector3.one * size, Mats.NewAdd(c, Tex.GlowTexture), "Glow");
            t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }
}
