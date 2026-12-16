using UnityEngine;

namespace Dreamscape
{
    /// <summary>
    /// Animation without a skeleton. Tools/convert_models.sh exports each model as a few named parts
    /// (hero: Head, Body, ArmL, ArmR, LegL, LegR; toys and monsters: Head, Body). These classes put a pivot
    /// at each joint and pose the parts in code. Replace with real rigged animation when the models get skeletons.
    /// </summary>
    public static class RigUtil
    {
        public static Transform Part(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name && t.GetComponent<Renderer>() != null) return t;
            return null;
        }

        public static Bounds BoundsOf(Transform t) { return t.GetComponent<Renderer>().bounds; }

        /// <summary>Inserts a joint above <paramref name="part"/> at a world position; rotate the joint to move the part.</summary>
        public static Transform Joint(Transform part, Vector3 world, Transform parent)
        {
            var j = new GameObject(part.name + "_Joint").transform;
            j.SetParent(parent, false);
            j.position = world; j.rotation = parent.rotation;
            j.localScale = Vector3.one;
            part.SetParent(j, true);
            return j;
        }
    }

    public class HeroRig
    {
        public readonly bool Ok;
        readonly Transform torso, head, armL, armR, legL, legR;
        float sideL = -1, sideR = 1, hitT, t;
        Quaternion qTorso = Quaternion.identity, qHead = Quaternion.identity, qArmL = Quaternion.identity, qArmR = Quaternion.identity, qLegL = Quaternion.identity, qLegR = Quaternion.identity;

        /// <summary>Call straight after Models.Spawn, before the model is rotated.</summary>
        public HeroRig(Transform model)
        {
            Transform body = RigUtil.Part(model, "Body"), hd = RigUtil.Part(model, "Head"), al = RigUtil.Part(model, "ArmL"), ar = RigUtil.Part(model, "ArmR"), ll = RigUtil.Part(model, "LegL"), lr = RigUtil.Part(model, "LegR");
            if (body == null || hd == null || al == null || ar == null || ll == null || lr == null) return;
            Transform holder = body.parent;
            Bounds bb = RigUtil.BoundsOf(body), hb = RigUtil.BoundsOf(hd);
            torso = RigUtil.Joint(body, new Vector3(bb.center.x, bb.min.y, bb.center.z), holder);
            head = RigUtil.Joint(hd, new Vector3(hb.center.x, hb.min.y + hb.size.y * 0.1f, hb.center.z), torso);
            armL = Arm(al, bb, out sideL); armR = Arm(ar, bb, out sideR);
            legL = Leg(ll, holder); legR = Leg(lr, holder);
            Ok = true;
        }

        Transform Arm(Transform arm, Bounds body, out float side)
        {
            Bounds b = RigUtil.BoundsOf(arm);
            side = Mathf.Sign(b.center.x - body.center.x);
            float inner = side > 0 ? b.min.x : b.max.x;
            return RigUtil.Joint(arm, new Vector3(inner, b.max.y - b.size.y * 0.15f, b.center.z), torso);
        }

        static Transform Leg(Transform leg, Transform holder)
        {
            Bounds b = RigUtil.BoundsOf(leg);
            return RigUtil.Joint(leg, new Vector3(b.center.x, b.max.y, b.center.z), holder);
        }

        // limb helpers: degrees forward (swing) and outward (raise)
        static Quaternion Limb(float forward, float outward, float side) { return Quaternion.Euler(-forward, 0, outward * side); }

        void Apply(float dt, Quaternion to, Quaternion h, Quaternion al, Quaternion ar, Quaternion ll, Quaternion lr)
        {
            if (!Ok) return;
            t += dt;
            if (hitT > 0)
            {
                // flail when hurt
                hitT -= dt;
                float w = Mathf.Sin(t * 42);
                al = Limb(40 + 50 * w, 95, sideL); ar = Limb(40 - 50 * w, 95, sideR);
                h = Quaternion.Euler(-18, 0, 22 * w);
            }
            float k = 1 - Mathf.Exp(-16 * dt);
            torso.localRotation = qTorso = Quaternion.Slerp(qTorso, to, k);
            head.localRotation = qHead = Quaternion.Slerp(qHead, h, k);
            armL.localRotation = qArmL = Quaternion.Slerp(qArmL, al, k);
            armR.localRotation = qArmR = Quaternion.Slerp(qArmR, ar, k);
            legL.localRotation = qLegL = Quaternion.Slerp(qLegL, ll, k);
            legR.localRotation = qLegR = Quaternion.Slerp(qLegR, lr, k);
        }

        public void Hit() { hitT = 0.5f; }

        /// <summary>phase advances with distance run; returns true on the frame a foot lands (for footstep sounds).</summary>
        public bool Run(float dt, float phase, float effort)
        {
            float s = Mathf.Sin(phase), amp = 48 + 14 * effort;
            Apply(dt, Quaternion.Euler(9 + 6 * effort, s * 6, 0), Quaternion.Euler(-7, -s * 5, 0),
                Limb(-s * amp, 12, sideL), Limb(s * amp, 12, sideR), Limb(s * amp, 0, sideL), Limb(-s * amp, 0, sideR));
            bool step = Mathf.Sign(s) != Mathf.Sign(lastS) && lastS != 0;
            lastS = s;
            return step;
        }

        float lastS;

        public void Jump(float dt, float rising)
        {
            Apply(dt, Quaternion.Euler(-10 + 14 * (1 - rising), 0, 0), Quaternion.Euler(8, 0, 0),
                Limb(150, 25, sideL), Limb(150, 25, sideR), Limb(55, 0, sideL), Limb(-30, 0, sideR));
        }

        public void Slide(float dt)
        {
            Apply(dt, Quaternion.Euler(0, 0, 0), Quaternion.Euler(38, 0, 0),
                Limb(-55, 30, sideL), Limb(-55, 30, sideR), Limb(70, 8, sideL), Limb(55, 8, sideR));
        }

        /// <summary>Spread-eagle free fall, limbs fluttering in the wind.</summary>
        public void Skydive(float dt, float vx, float vy)
        {
            float f = Mathf.Sin(t * 11) * 7, g = Mathf.Sin(t * 9 + 1.3f) * 7;
            Apply(dt, Quaternion.Euler(-vy * 1.5f, 0, 0), Quaternion.Euler(14 - vy * 2, vx * 3, 0),
                Limb(25 + f, 100 + g - vx * 4, sideL), Limb(25 - f, 100 - g + vx * 4, sideR), Limb(-40 + g, 32, sideL), Limb(-40 - g, 32, sideR));
        }

        public void Idle(float dt)
        {
            float s = Mathf.Sin(t * 1.8f);
            Apply(dt, Quaternion.Euler(s * 1.5f, 0, 0), Quaternion.Euler(-4 + s * 2, Mathf.Sin(t * 0.7f) * 8, 0),
                Limb(s * 4, 10, sideL), Limb(-s * 4, 10, sideR), Quaternion.identity, Quaternion.identity);
        }

        public void Cheer(float dt)
        {
            float s = Mathf.Sin(t * 9);
            Apply(dt, Quaternion.Euler(-6, 0, s * 4), Quaternion.Euler(-16, 0, -s * 5),
                Limb(20, 150 + s * 12, sideL), Limb(20, 150 - s * 12, sideR), Limb(s * 10, 6, sideL), Limb(-s * 10, 6, sideR));
        }
    }

    /// <summary>Head-and-body puppet for toys and their nightmare versions.</summary>
    public class ToyRig
    {
        readonly Transform head;
        readonly float seed;
        float t, twitchIn, hold;
        Quaternion pose = Quaternion.identity, target = Quaternion.identity;

        /// <summary>Call straight after Models.Spawn, before the model is rotated.</summary>
        public ToyRig(Transform model, float seed)
        {
            this.seed = seed;
            Transform hd = RigUtil.Part(model, "Head"), body = RigUtil.Part(model, "Body");
            if (hd == null || body == null) return;
            Bounds hb = RigUtil.BoundsOf(hd), bb = RigUtil.BoundsOf(body);
            head = RigUtil.Joint(hd, hb.ClosestPoint(Vector3.Lerp(hb.center, bb.center, 0.55f)), hd.parent);
            twitchIn = 0.5f + (seed * 7.3f) % 2f;
        }

        /// <summary>scary: sudden broken-doll twitches. alert 0..1: the player is close.</summary>
        public void Tick(float dt, bool scary, float alert)
        {
            if (head == null) return;
            t += dt;
            if (!scary)
            {
                head.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.3f + seed) * 7, Mathf.Sin(t * 0.9f + seed * 2) * 14, Mathf.Sin(t * 1.7f + seed * 3) * 10);
                return;
            }
            twitchIn -= dt * (1 + alert * 2.5f);
            if (twitchIn <= 0)
            {
                twitchIn = Random.Range(0.25f, 2.2f);
                hold = Random.Range(0.08f, 0.5f);
                target = Quaternion.Euler(Random.Range(-24f, 24f), Random.Range(-38f, 38f), Random.Range(-34f, 34f));
            }
            hold -= dt;
            if (hold <= 0) target = Quaternion.Slerp(target, Quaternion.Euler(Mathf.Sin(t * 0.8f + seed) * 6, 0, Mathf.Sin(t * 0.6f) * 8), dt * 3);
            pose = Quaternion.Slerp(pose, target, 1 - Mathf.Exp(-38 * dt));     // snap fast, like a glitch
            head.localRotation = pose * Quaternion.Euler(0, 0, Mathf.Sin(t * 47) * 1.5f * alert);
        }
    }
}
