using System.Collections.Generic;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>
    /// Loads the art team's models from Assets/Resources/Models (converted from .blend by Tools/convert_models.sh).
    /// Anything missing becomes a labelled grey-box placeholder, so levels never break.
    /// </summary>
    public static class Models
    {
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

        static GameObject Load(string n)
        {
            GameObject p;
            if (prefabs.TryGetValue(n, out p)) return p;
            p = Resources.Load<GameObject>("Models/" + n);
            if (p != null)
                foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.name.Contains("Glow") && m.HasProperty("_EmissionColor"))
                        {
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", new Color(3f, 0.15f, 0.1f));
                        }
            prefabs[n] = p;
            return p;
        }

        public static bool Has(string n) { return Load(n) != null; }

        /// <summary>
        /// Spawns a model scaled so its height (or largest side) equals <paramref name="size"/>.
        /// The returned transform's origin is the model's centre (or bottom-centre). half = collision half-extents.
        /// </summary>
        public static Transform Spawn(string n, Transform parent, float size, bool centerPivot, out Vector3 half, bool fitLargest = false, Color? placeholder = null)
        {
            var root = new GameObject(n).transform;
            var prefab = Load(n);
            if (prefab == null)
            {
                var c = placeholder ?? new Color(0.75f, 0.6f, 0.9f);
                Prim.Make(PrimitiveType.Cube, root, new Vector3(0, centerPivot ? 0 : size * 0.5f, 0), Vector3.one * size, Mats.Lit(c), "Placeholder_" + n);
                half = Vector3.one * size * 0.5f;
                root.SetParent(parent, false);
                return root;
            }
            var inst = Object.Instantiate(prefab).transform;
            inst.SetParent(root, false);
            var rs = inst.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            float dim = fitLargest ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) : b.size.y;
            float s = size / Mathf.Max(0.001f, dim);
            Vector3 anchor = centerPivot ? b.center : new Vector3(b.center.x, b.min.y, b.center.z);
            inst.localScale = inst.localScale * s;
            inst.localPosition = (inst.localPosition - anchor) * s;
            half = b.extents * s;
            root.SetParent(parent, false);
            return root;
        }

        public static Transform FindChild(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }
    }
}
