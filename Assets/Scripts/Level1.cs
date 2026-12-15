using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>One thing the player can hit or collect.</summary>
    public class Ob
    {
        public Transform T;
        public Vector3 Pos, Half, Vel, SpinAxis;
        public int Damage, Kind, Piece = -1;
        public float Spin, FallT = -1, RestY;
        public bool Dead, Landed;
        public Transform Shadow;
    }

    public struct Spec
    {
        public float Z, X, Y, Size;
        public string Model;
        public int Damage, Kind, Piece;
        public Vector3 Vel;
    }

    /// <summary>
    /// LEVEL 1 - THE DREAM. The hero free-falls through a tunnel of clouds (camera behind their back),
    /// steering with WASD and holding SPACE to fall faster. Friendly dream objects drift past; as the fall
    /// goes on the sky turns to storm and the nightmare versions take over. Ends in the dark hole.
    /// The level is built along +Z: "down" in the story is "forward" in the scene.
    /// </summary>
    public class Level1
    {
        static readonly string[] Friendly = { "Sheep", "TeddyBear", "Unicorn", "RagDoll", "Cat", "Anvil", "Pillow" };
        static readonly string[] Nightmare = { "Sheep_nightmare", "TeddyBear_nightmare", "Unicorn_nightmare", "RagDoll_nightmare", "Anvil_rusty_bloody" };
        static readonly Color[] DreamPuffs = { new Color(1f, 0.74f, 0.87f), new Color(0.8f, 0.72f, 0.98f), new Color(1f, 0.93f, 0.86f), new Color(1f, 0.82f, 0.78f), new Color(0.88f, 0.76f, 0.99f), new Color(0.97f, 0.86f, 0.97f) };
        static readonly Color[] StormPuffs = { new Color(0.26f, 0.25f, 0.34f), new Color(0.18f, 0.18f, 0.27f), new Color(0.33f, 0.31f, 0.41f), new Color(0.22f, 0.2f, 0.3f), new Color(0.15f, 0.15f, 0.22f), new Color(0.29f, 0.27f, 0.37f) };
        const float RingStep = 11f;
        const int RingCount = 18;

        readonly GameRoot g;
        Transform root, player, model;
        readonly Material[] puffMats = new Material[6];
        readonly List<Transform> rings = new List<Transform>();
        readonly List<Spec> specs = new List<Spec>();
        public readonly List<Ob> Obs = new List<Ob>();
        int nextSpec;
        float vx, vy, lightningIn = 4f, bob;
        public float Z, Px, Py, StartZ, Speed;
        public bool Playing, Completed;
        public bool Retry;   // true after a game over: skip the story beats
        public float Progress { get { return Playing ? Mathf.Clamp01((Z - StartZ) / Tuning.L1Length) : 0; } }

        public Level1(GameRoot game) { g = game; }

        public void Dispose() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); }

        void Build()
        {
            root = new GameObject("Level1_TheDream").transform;
            player = new GameObject("Player").transform;
            player.SetParent(root, false);
            Vector3 half;
            model = Models.Spawn("Character", player, 1.5f, true, out half);
            for (int i = 0; i < 6; i++) puffMats[i] = Mats.NewLit(DreamPuffs[i], 0f);
            var rng = new System.Random(77);
            for (int r = 0; r < RingCount; r++)
            {
                var ring = new GameObject("CloudRing").transform;
                ring.SetParent(root, false);
                ring.position = new Vector3(0, 0, (r - 2) * RingStep);
                ring.rotation = Quaternion.Euler(0, 0, (float)rng.NextDouble() * 360);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI * 2 / 6f, rad = 17.5f + (float)rng.NextDouble() * 6f;
                    var c = new Vector3(Mathf.Cos(a) * rad * 1.35f, Mathf.Sin(a) * rad, 0);
                    for (int s = 0; s < 3; s++)
                    {
                        var off = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 5.5f;
                        var puff = Prim.Make(PrimitiveType.Sphere, ring, c + off, Vector3.one * (5f + (float)rng.NextDouble() * 3.5f), puffMats[rng.Next(6)], "Puff");
                        puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                rings.Add(ring);
            }
            g.Hud.SetBackdrop(g.SkyTexture, GameRoot.SkyUv, Color.white);
            Atmosphere(0, 0);
        }

        /// <summary>Lays out every obstacle wave from a fixed seed, so the level is the same on every play.</summary>
        void Generate()
        {
            var rng = new System.Random(1207);
            Func<float> rnd = () => (float)rng.NextDouble();
            float L = Tuning.L1Length, pieceAt = L * Tuning.L1OptionalPieceAt;
            specs.Clear();
            for (float d = 90; d < L - 80;)
            {
                float p = d / L;
                int n = 2 + (p > 0.25f ? 1 : 0) + (p > 0.5f ? 1 : 0) + (p > 0.75f && rnd() < 0.7f ? 1 : 0);
                var placed = new List<Vector2>();
                for (int i = 0; i < n; i++)
                {
                    Vector2 pos = Vector2.zero;
                    for (int tries = 0; tries < 12; tries++)
                    {
                        // the first object of each wave sits near the middle, so hovering in one spot is never safe
                        float spread = i == 0 ? 0.45f : 1f;
                        pos = new Vector2((rnd() * 2 - 1) * (Tuning.L1HalfWidth - 0.5f) * spread, (rnd() * 2 - 1) * (Tuning.L1HalfHeight - 0.4f) * spread);
                        bool ok = true;
                        foreach (var q in placed) if ((q - pos).magnitude < 4.6f) ok = false;
                        if (ok) break;
                    }
                    placed.Add(pos);
                    bool scary = rnd() < Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.42f, 0.8f, p));
                    bool big = rnd() < 0.12f + 0.3f * p;
                    string m = scary ? Nightmare[rng.Next(Nightmare.Length)] : Friendly[rng.Next(Friendly.Length)];
                    var s = new Spec { Z = d + rnd() * 5f, X = pos.x, Y = pos.y, Model = m, Size = big ? 4.2f : 2.4f, Damage = big ? Tuning.BigDamage : Tuning.SmallDamage, Piece = -1 };
                    if (m.StartsWith("Sheep")) s.Vel = new Vector3((rnd() < 0.5f ? -1 : 1) * (1.5f + rnd() * 1.8f), 0, 0);   // flying sheep
                    else if (rnd() < 0.2f + 0.3f * p) s.Vel = new Vector3(rnd() - 0.5f, rnd() - 0.5f, 0) * (2f + 3f * p);
                    specs.Add(s);
                }
                d += Mathf.Lerp(Tuning.L1WaveGapStart, Tuning.L1WaveGapEnd, p) * (0.85f + 0.3f * rnd());
            }
            // the bonus clock piece: off in a corner, out of the way
            specs.Add(new Spec { Z = pieceAt, X = Tuning.L1HalfWidth - 0.9f, Y = -Tuning.L1HalfHeight + 0.8f, Model = "ClockPiece", Size = 1.7f, Piece = 1 });
            specs.Sort((a, b) => a.Z.CompareTo(b.Z));
            nextSpec = 0;
        }

        Ob Spawn(Spec s)
        {
            var o = new Ob { Pos = new Vector3(s.X, s.Y, StartZ + s.Z), Vel = s.Vel, Damage = s.Damage, Piece = s.Piece };
            Vector3 half;
            if (s.Piece >= 0)
            {
                o.T = ClockPieces.Make(root, s.Piece, s.Size);
                o.Half = new Vector3(1.2f, 1.2f, 1.4f);
                o.Spin = 90; o.SpinAxis = Vector3.up;
            }
            else if (s.Model == "Pillow")
            {
                // "oversized pillows" - not modelled yet
                o.T = new GameObject("Pillow_placeholder").transform;
                o.T.SetParent(root, false);
                Prim.Make(PrimitiveType.Sphere, o.T, Vector3.zero, new Vector3(1.25f, 0.5f, 0.9f) * s.Size, Mats.Lit(new Color(1f, 0.97f, 0.99f)), "Pillow");
                o.Half = new Vector3(0.6f, 0.25f, 0.45f) * s.Size * 0.8f;
                o.Spin = 25; o.SpinAxis = new Vector3(0.3f, 1, 0.2f).normalized;
            }
            else
            {
                o.T = Models.Spawn(s.Model, root, s.Size, true, out half, true);
                o.Half = half * 0.72f;
                o.T.rotation = Quaternion.Euler(-20 + (s.Z * 37 % 40), Tuning.ModelYawTowardCamera + (s.Z * 53 % 60) - 30, (s.Z * 17 % 30) - 15);
                o.Spin = 12 + s.Z % 20; o.SpinAxis = Vector3.up;
            }
            o.T.position = o.Pos;
            Obs.Add(o);
            return o;
        }

        void Atmosphere(float p, float extraDark)
        {
            float s = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.4f, 0.92f, p));
            float hole = Mathf.Clamp01(Mathf.InverseLerp(0.93f, 1f, p) + extraDark);
            Color fog = Color.Lerp(Color.Lerp(new Color(0.84f, 0.73f, 0.96f), new Color(0.15f, 0.14f, 0.23f), s), Color.black, hole);
            g.SetAtmosphere(fog, Mathf.Lerp(70, 35, s), Mathf.Lerp(175, 120, s),
                Color.Lerp(new Color(0.86f, 0.8f, 0.92f), new Color(0.3f, 0.29f, 0.45f), s) * (1 - hole * 0.7f),
                Color.Lerp(new Color(1f, 0.95f, 0.9f), new Color(0.6f, 0.65f, 1f), s), Mathf.Lerp(0.9f, 0.45f, s), new Vector3(35, -25, 0));
            g.Hud.TintBackdrop(Color.Lerp(Color.Lerp(Color.white, new Color(0.3f, 0.28f, 0.44f), s), Color.black, hole));
            for (int i = 0; i < 6; i++) puffMats[i].SetColor("_BaseColor", Color.Lerp(Color.Lerp(DreamPuffs[i], StormPuffs[i], s), Color.black, hole * 0.85f));
            if (s > 0.2f && hole < 0.5f)
            {
                lightningIn -= Time.deltaTime;
                if (lightningIn <= 0)
                {
                    lightningIn = UnityEngine.Random.Range(2.5f, 7f) / (0.5f + s);
                    g.Hud.Flash(new Color(0.85f, 0.88f, 1f), 0.3f * s + 0.1f);
                    g.Sfx.Play("thunder", 0.5f * s + 0.2f, UnityEngine.Random.Range(0.8f, 1.2f));
                    g.Shake(0.15f * s, 0.4f);
                }
            }
        }

        /// <summary>One frame of falling. control=false during cut-scenes.</summary>
        void Step(float dt, float speed, bool control)
        {
            Speed = speed;
            float prevZ = Z;
            Z += speed * dt;
            Vector2 input = control ? new Vector2(In.X, In.Y) : Vector2.zero;
            if (input.sqrMagnitude > 1) input.Normalize();
            vx = Mathf.MoveTowards(vx, input.x * Tuning.L1MoveSpeed, 45 * dt);
            vy = Mathf.MoveTowards(vy, input.y * Tuning.L1MoveSpeed, 45 * dt);
            Px = Mathf.Clamp(Px + vx * dt, -Tuning.L1HalfWidth, Tuning.L1HalfWidth);
            Py = Mathf.Clamp(Py + vy * dt, -Tuning.L1HalfHeight, Tuning.L1HalfHeight);
            bob += dt;
            player.position = new Vector3(Px, Py + Mathf.Sin(bob * 2.1f) * 0.12f, Z);
            // skydiving pose: tipped forward into the fall, banking with movement, blinking while hurt
            model.localRotation = Quaternion.Euler(14 - vy * 2.2f, 0, -vx * 3.5f + Mathf.Sin(bob * 1.3f) * 4) * Quaternion.Euler(0, Tuning.ModelYawTowardCamera + 180, 0);
            model.gameObject.SetActive(!g.Invulnerable || Mathf.Repeat(g.InvulnLeft * 12, 1) > 0.4f);

            g.Cam.transform.position = new Vector3(Px * 0.55f, Py * 0.55f + 0.9f, Z - 7.5f);
            g.Cam.transform.rotation = Quaternion.Euler(3 - vy * 0.25f, vx * 0.3f, -vx * 0.5f);
            g.Cam.fieldOfView = Mathf.Lerp(g.Cam.fieldOfView, In.Fast && control ? 70 : 60, dt * 4);
            g.ApplyShake();

            foreach (var r in rings)
                if (r.position.z < Z - 16)
                {
                    r.position += new Vector3(0, 0, RingStep * RingCount);
                    r.Rotate(0, 0, 51.4f);
                }

            if (!Playing) return;
            while (nextSpec < specs.Count && StartZ + specs[nextSpec].Z < Z + 190) Spawn(specs[nextSpec++]);
            Vector3 ph = new Vector3(0.5f, 0.5f, 0.6f);
            for (int i = Obs.Count - 1; i >= 0; i--)
            {
                var o = Obs[i];
                o.Pos += o.Vel * dt;
                if (Mathf.Abs(o.Pos.x) > Tuning.L1HalfWidth) o.Vel.x = -Mathf.Sign(o.Pos.x) * Mathf.Abs(o.Vel.x);
                if (Mathf.Abs(o.Pos.y) > Tuning.L1HalfHeight) o.Vel.y = -Mathf.Sign(o.Pos.y) * Mathf.Abs(o.Vel.y);
                o.T.position = o.Pos;
                o.T.Rotate(o.SpinAxis, o.Spin * dt, Space.World);
                if (o.Pos.z < Z - 14) { UnityEngine.Object.Destroy(o.T.gameObject); Obs.RemoveAt(i); continue; }
                if (o.Dead) continue;
                bool zHit = o.Pos.z + o.Half.z + ph.z >= prevZ && o.Pos.z - o.Half.z - ph.z <= Z;
                if (zHit && Mathf.Abs(o.Pos.x - Px) < o.Half.x + ph.x && Mathf.Abs(o.Pos.y - Py) < o.Half.y + ph.y)
                {
                    if (o.Piece >= 0)
                    {
                        o.Dead = true;
                        g.Fx.Burst(o.Pos, Mats.NewEmissive(new Color(1, 0.85f, 0.4f), new Color(3, 2.2f, 0.8f)), 14, 6, 0.25f, 0.8f, 0);
                        o.T.gameObject.SetActive(false);
                        g.AwardPiece(o.Piece, "Bonus clock piece found!  +" + Tuning.ScoreOptionalPiece);
                    }
                    else if (g.Damage(o.Damage, o.T.name))
                    {
                        o.Dead = true;
                        o.Vel += new Vector3((o.Pos.x - Px) * 3, (o.Pos.y - Py) * 3, 6);
                        o.Spin = 260;
                        g.Fx.Burst(player.position, Mats.Lit(Color.white), 8, 5, 0.25f, 0.6f, 0);
                    }
                }
            }
        }

        public IEnumerator Play()
        {
            Build();
            g.Mark("level1_intro");
            g.Sfx.Loop("dream", 0.45f);
            g.Hud.ShowHud(false);
            Func<bool> skip = () => In.ConfirmDown || In.ClickDown;
            Action<float> drift = dt => { Step(dt, 4f, true); Atmosphere(0, 0); };
            g.StartCoroutine(g.Hud.FadeTo(Color.black, 0, 1.5f));
            if (!Retry)
            {
                yield return GameRoot.Wait(1.2f, drift);
                g.Hud.Message("You are falling… slowly. Weightless.", 3.5f, 54);
                yield return GameRoot.Wait(3.8f, drift, skip);

                // the broken alarm clock appears
                Vector3 half;
                var clock = Models.Spawn("BrokenClock", root, 6.5f, true, out half, true);
                clock.rotation = Quaternion.Euler(0, Tuning.ModelYawTowardCamera, 0);
                g.Sfx.Play("thunder", 0.7f);
                g.Shake(0.3f, 0.6f);
                g.Hud.Flash(Color.white, 0.5f);
                float t = 0;
                Action<float> withClock = dt =>
                {
                    drift(dt);
                    t += dt;
                    clock.position = new Vector3(0, 0.6f + Mathf.Sin(t * 1.5f) * 0.2f, Z + 13);
                    clock.localScale = Vector3.one * Mathf.SmoothStep(0, 1, t * 1.6f);
                    clock.rotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 6, Tuning.ModelYawTowardCamera + Mathf.Sin(t * 0.7f) * 10, 0);
                };
                yield return GameRoot.Wait(1.0f, withClock);
                g.Mark("level1_clock");
                g.Hud.Message("“Find the missing pieces.\nRepair the clock to wake up.”", 5f, 60);
                yield return GameRoot.Wait(5.2f, withClock, skip);
                g.Hud.Message("", 0);
                g.Fx.Burst(clock.position, Mats.Lit(new Color(0.9f, 0.7f, 0.3f)), 24, 9, 0.35f, 1f, 0);
                g.Sfx.Play("whoosh");
                UnityEngine.Object.Destroy(clock.gameObject);
            }
            else yield return GameRoot.Wait(0.8f, drift);

            // controls card (the fall keeps drifting behind it)
            var cardDone = false;
            g.StartCoroutine(CardThen(() => cardDone = true));
            while (!cardDone) { drift(Time.deltaTime); yield return null; }

            // ---- play ----
            StartZ = Z + 40;
            Generate();
            Playing = true;
            g.Hud.ShowHud(true);
            g.Mark("level1_play");
            bool hinted = false;
            float pieceZ = StartZ + Tuning.L1Length * Tuning.L1OptionalPieceAt;
            while (Z < StartZ + Tuning.L1Length && g.Hearts > 0)
            {
                float p = Progress;
                float speed = Mathf.Lerp(Tuning.L1SpeedStart, Tuning.L1SpeedEnd, p) * (In.Fast ? Tuning.L1FastMultiplier : 1f);
                Step(Time.deltaTime, speed, true);
                Atmosphere(p, 0);
                g.Hud.SetProgress(p, g.Score);
                if (!hinted && Z > pieceZ - 150 && !g.Pieces[1]) { hinted = true; g.Hud.Toast("Something glimmers off to the side…", 3f); }
                yield return null;
            }

            if (g.Hearts <= 0)
            {
                g.Mark("level1_dead");
                float d = 0;
                yield return GameRoot.Wait(1.6f, dt => { d += dt; Step(dt, 5f, false); model.Rotate(0, 0, 500 * dt, Space.Self); g.Hud.SetFade(Color.black, Mathf.Clamp01(d / 1.4f)); });
                Completed = false;
                yield break;
            }

            // ---- into the hole ----
            g.Mark("level1_hole");
            Playing = false;
            float e = 0;
            yield return GameRoot.Wait(2.2f, dt => { e += dt; Step(dt, 18f, false); Atmosphere(1, e / 2f); g.Hud.SetFade(Color.black, Mathf.Clamp01(e / 1.8f)); });
            g.Hud.SetFade(Color.black, 1);
            g.AwardPiece(0, "Clock piece recovered  (1 of 2)");
            Completed = true;
        }

        IEnumerator CardThen(Action done)
        {
            yield return g.Hud.ControlsCard("Level 1 — The Dream", new[] { "W A S D", "SPACE", "ESC" }, new[] { "Steer as you fall", "Fall faster", "Pause" });
            done();
        }
    }

    /// <summary>Clock piece visuals: one quadrant of the art team's BrokenClock model, plus a glow.</summary>
    public static class ClockPieces
    {
        public static Transform Make(Transform parent, int index, float size)
        {
            var holder = new GameObject("ClockPiece" + index).transform;
            holder.SetParent(parent, false);
            Vector3 half;
            var whole = Models.Spawn("BrokenClock", holder, size * 2.2f, true, out half, true);
            whole.localRotation = Quaternion.Euler(0, Tuning.ModelYawTowardCamera, 0);
            // keep just one of the four quadrants and centre it
            Transform keep = null;
            foreach (var r in whole.GetComponentsInChildren<Renderer>())
            {
                bool mine = r.name.EndsWith("_" + (index + 1));
                r.gameObject.SetActive(mine);
                if (mine) keep = r.transform;
            }
            if (keep != null) whole.position += holder.position - keep.GetComponent<Renderer>().bounds.center;
            else foreach (var r in whole.GetComponentsInChildren<Renderer>(true)) r.gameObject.SetActive(true);
            Prim.Glow(holder, new Vector3(0, 0, 0.3f), size * 3.2f, new Color(1f, 0.85f, 0.45f, 0.8f));
            return holder;
        }
    }
}
