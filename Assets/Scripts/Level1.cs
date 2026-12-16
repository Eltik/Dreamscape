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
        public ToyRig Rig;
        public bool Scary, Passed;
        public float Squash;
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
    /// steering with WASD and holding SHIFT to fall faster. Friendly dream objects drift past; as the fall
    /// goes on the sky turns to storm and the nightmare versions take over. Ends in the dark hole.
    /// The level is built along +Z: "down" in the story is "forward" in the scene.
    /// </summary>
    public class Level1
    {
        static readonly string[] Friendly = { "Sheep", "TeddyBear", "Unicorn", "RagDoll", "Cat", "Anvil", "Pillow" };
        static readonly string[] Nightmare = { "Sheep_nightmare", "TeddyBear_nightmare", "Unicorn_nightmare", "RagDoll_nightmare", "Anvil_rusty_bloody" };
        const float RingStep = 9f;
        const int RingCount = 20;

        readonly GameRoot g;
        Transform root, player, model;
        readonly Material[] puffMats = new Material[Gfx.CloudVariants];
        Material wispMat;
        readonly List<Transform> wisps = new List<Transform>();
        readonly List<Transform> streaks = new List<Transform>();
        Material streakMat;
        HeroRig hero;
        readonly List<Transform> rings = new List<Transform>();
        readonly List<Spec> specs = new List<Spec>();
        public readonly List<Ob> Obs = new List<Ob>();
        int nextSpec;
        float vx, vy, lightningIn = 4f, bob;
        public float Z, Px, Py, StartZ, Speed;
        float fastK;               // 0-1, eases in while SHIFT (fall faster) is held
        public bool Playing, Completed;
        public bool Retry;   // true after a game over: skip the story beats
        public float Progress { get { return Playing ? Mathf.Clamp01((Z - StartZ) / Tuning.L1Length) : 0; } }

        public Level1(GameRoot game) { g = game; }

        public void Dispose() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); g.Hud.ShowPieces(true); }

        void Build()
        {
            root = new GameObject("Level1_TheDream").transform;
            player = new GameObject("Player").transform;
            player.SetParent(root, false);
            Vector3 half;
            model = Models.Spawn("Character", player, 1.5f, true, out half);
            hero = new HeroRig(model);
            // the cloud tunnel: painted cumulus sprites with their fluffy side facing the middle
            for (int i = 0; i < puffMats.Length; i++) puffMats[i] = Mats.NewFade(Color.white, Gfx.CloudTex(i));
            var rng = new System.Random(77);
            for (int r = 0; r < RingCount; r++)
            {
                var ring = new GameObject("CloudRing").transform;
                ring.SetParent(root, false);
                ring.position = new Vector3(0, 0, (r - 2) * RingStep);
                ring.rotation = Quaternion.Euler(0, 0, (float)rng.NextDouble() * 360);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * 2 / 8f + (float)rng.NextDouble() * 0.4f, rad = 14.5f + (float)rng.NextDouble() * 8f;
                    var pos = new Vector3(Mathf.Cos(a) * rad * 1.3f, Mathf.Sin(a) * rad, ((float)rng.NextDouble() - 0.5f) * RingStep);
                    float size = 15f + (float)rng.NextDouble() * 9f;
                    var cloud = Prim.Make(PrimitiveType.Quad, ring, pos, new Vector3(size, size, 1), puffMats[rng.Next(puffMats.Length)], "Cloud");
                    cloud.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-pos.y, -pos.x) * Mathf.Rad2Deg - 90 + ((float)rng.NextDouble() - 0.5f) * 50);
                    cloud.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                rings.Add(ring);
            }
            // thin wisps that streak through the play area to sell the speed
            wispMat = Mats.NewFade(new Color(1, 1, 1, 0.22f), Gfx.CloudTex(1));
            for (int i = 0; i < 30; i++)
            {
                float sz = 3f + (float)rng.NextDouble() * 4f;
                var w = Prim.Make(PrimitiveType.Quad, root, new Vector3(((float)rng.NextDouble() - 0.5f) * 30, ((float)rng.NextDouble() - 0.5f) * 20, i * 6.5f), new Vector3(sz, sz, 1), wispMat, "Wisp");
                w.localRotation = Quaternion.Euler(0, 0, (float)rng.NextDouble() * 360);
                w.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wisps.Add(w);
            }
            // wind streaks: thin lines of light running down the tunnel, brighter the faster you fall
            streakMat = Mats.NewAdd(new Color(1, 1, 1, 0.1f), Tex.GlowTexture);
            for (int i = 0; i < 44; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, rad = 4.5f + (float)rng.NextDouble() * 9f;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                var st = Prim.Make(PrimitiveType.Quad, root, radial * rad + new Vector3(0, 0, i * 4.5f), new Vector3(0.09f, 5f + (float)rng.NextDouble() * 6f, 1), streakMat, "WindStreak");
                st.rotation = Quaternion.LookRotation(radial, Vector3.forward);
                st.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                streaks.Add(st);
            }
            g.Hud.SetBackdrop(g.SkyTexture, GameRoot.SkyUv, Color.white);
            g.Hud.StartBackdropZoom(new Vector2(0.725f, 0.515f));     // the dark hole in the sky painting
            g.Hud.StartBackdropOverlay(g.StormTexture, new Rect(0, 0.04f, 1, 0.56f), new Vector2(0.58f, 0.265f));   // the storm painting and its hole
            Atmosphere(0, 0);
        }

        /// <summary>Lays out every obstacle wave from a fixed seed, so the level is the same on every play.</summary>
        void Generate()
        {
            var rng = new System.Random(1207);
            Func<float> rnd = () => (float)rng.NextDouble();
            float L = Tuning.L1Length;
            specs.Clear();
            for (float d = 90; d < L - 80;)
            {
                float p = d / L;
                if (!Retry && d > L * Tuning.L1RevealAt - 30 && d < L * Tuning.L1RevealAt + 120) { d += 12; continue; }   // room for the clock to appear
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
                o.Rig = new ToyRig(o.T, s.Z);
                o.Scary = s.Model.Contains("nightmare");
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
            if (g.StormTexture != null)
            {
                // cross-fade from the dream sky painting to the storm sky painting
                g.Hud.SetOverlayBlend(s);
                g.Hud.TintBackdrop(Color.Lerp(Color.white, Color.black, hole));
            }
            else g.Hud.TintBackdrop(Color.Lerp(Color.Lerp(Color.white, new Color(0.3f, 0.28f, 0.44f), s), Color.black, hole));
            Color tint = Color.Lerp(Color.Lerp(Color.white, new Color(0.3f, 0.29f, 0.43f), s), Color.black, hole * 0.9f);
            for (int i = 0; i < puffMats.Length; i++) puffMats[i].SetColor("_BaseColor", tint);
            wispMat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 0.22f));
            g.Post.Set(Mathf.Lerp(0.55f, 0.9f, s), Mathf.Lerp(0.18f, 0.42f, s), Mathf.Lerp(12, -22, s), Mathf.Lerp(4, 16, s), Color.Lerp(new Color(1f, 0.98f, 0.96f), new Color(0.86f, 0.9f, 1f), s), 0);
            g.Sfx.LoopB("wind", Mathf.Clamp01(0.25f + Speed / (Tuning.L1SpeedEnd * 1.73f)) * (1 - hole));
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
            model.localRotation = Quaternion.Euler(10 - vy * 2.2f, 0, -vx * 3.5f + Mathf.Sin(bob * 1.3f) * 4) * Quaternion.Euler(0, Tuning.ModelYawTowardCamera + 180, 0);
            hero.Skydive(dt, vx / Tuning.L1MoveSpeed, vy / Tuning.L1MoveSpeed);
            model.gameObject.SetActive(!g.Invulnerable || Mathf.Repeat(g.InvulnLeft * 12, 1) > 0.4f);

            g.Cam.transform.position = new Vector3(Px * 0.55f, Py * 0.55f + 0.9f, Z - 7.5f);
            g.Cam.transform.rotation = Quaternion.Euler(3 - vy * 0.25f, vx * 0.3f, -vx * 0.5f);
            float rush = Mathf.InverseLerp(Tuning.L1SpeedStart, Tuning.L1SpeedEnd, speed);
            g.Cam.fieldOfView = Mathf.Lerp(g.Cam.fieldOfView, Mathf.Lerp(58, 74, rush) + 8 * fastK, dt * 3);
            g.Hud.TickBackdropZoom(dt, speed / 48f);
            streakMat.SetColor("_BaseColor", new Color(1, 1, 1, Mathf.Lerp(0.06f, 0.32f, rush) + 0.2f * fastK));
            g.ApplyShake();

            foreach (var w in wisps)
                if (w.position.z < Z - 9) w.position = new Vector3(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(-10f, 10f), Z + 150 + UnityEngine.Random.Range(0f, 45f));
            foreach (var st in streaks)
                if (st.position.z < Z - 8) st.position += new Vector3(0, 0, 44 * 4.5f);
            for (int i = 0; i < rings.Count; i++) rings[i].Rotate(0, 0, (i % 2 == 0 ? 5f : -4f) * dt);   // the tunnel slowly churns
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
                if (o.Rig != null) o.Rig.Tick(dt, o.Scary, Mathf.Clamp01(1 - (o.Pos.z - Z) / 30f));
                if (!o.Passed && o.Pos.z < Z)
                {
                    o.Passed = true;   // near miss
                    if (o.Piece < 0 && !o.Dead && Mathf.Abs(o.Pos.x - Px) < o.Half.x + 3 && Mathf.Abs(o.Pos.y - Py) < o.Half.y + 3) g.Sfx.Play("whoosh", 0.5f, UnityEngine.Random.Range(0.6f, 0.9f));
                }
                if (o.Pos.z < Z - 14) { UnityEngine.Object.Destroy(o.T.gameObject); Obs.RemoveAt(i); continue; }
                if (o.Dead) continue;
                bool zHit = o.Pos.z + o.Half.z + ph.z >= prevZ && o.Pos.z - o.Half.z - ph.z <= Z;
                if (zHit && Mathf.Abs(o.Pos.x - Px) < o.Half.x + ph.x && Mathf.Abs(o.Pos.y - Py) < o.Half.y + ph.y)
                {
                    if (o.Piece >= 0)
                    {
                        o.Dead = true;
                        g.Sparks.Burst(o.Pos, g.Gold, 22, 7, 0.5f, 0.9f, 0);
                        o.T.gameObject.SetActive(false);
                        g.AwardPiece(o.Piece, "Clock piece recovered");
                    }
                    else if (g.Damage(o.Damage, o.T.name))
                    {
                        o.Dead = true;
                        o.Vel += new Vector3((o.Pos.x - Px) * 3, (o.Pos.y - Py) * 3, 6);
                        o.Spin = 260;
                        hero.Hit();
                        g.Sparks.Burst(player.position, g.Gold, 10, 6, 0.4f, 0.5f, 0);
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
            Action<float> drift = dt => { Step(dt, Tuning.L1SpeedStart * 0.8f, true); Atmosphere(0, 0); };
            g.StartCoroutine(g.Hud.FadeTo(Color.black, 0, 1.5f));
            yield return GameRoot.Wait(1.0f, drift);

            // controls first (the fall keeps drifting behind the card)
            var cardDone = false;
            g.StartCoroutine(CardThen(() => cardDone = true));
            while (!cardDone) { drift(Time.deltaTime); yield return null; }

            // ---- play: starts gentle, with only the friendly dream objects and no stated goal ----
            StartZ = Z + 45;
            Generate();
            Playing = true;
            g.Hud.ShowHud(true);
            g.Hud.ShowPieces(Retry);        // the clock-piece bar appears when the story reveals it
            if (!Retry) g.Hud.Message("You are falling… slowly. Weightless.", 7.5f, 54);
            g.Mark("level1_play");
            bool revealed = Retry;
            Transform clock = null;
            float clockT = 0;
            while (Z < StartZ + Tuning.L1Length && g.Hearts > 0)
            {
                float p = Progress, dt = Time.deltaTime;
                // speeds up by itself; holding SHIFT falls faster still
                fastK = Mathf.MoveTowards(fastK, In.FallFast ? 1 : 0, dt * 3);
                Step(dt, Mathf.Lerp(Tuning.L1SpeedStart, Tuning.L1SpeedEnd, p) * Mathf.Lerp(1, Tuning.L1FastFactor, fastK), true);
                Atmosphere(p, 0);
                g.Hud.SetProgress(p);

                if (!revealed && p >= Tuning.L1RevealAt)
                {
                    // the sky starts to turn: the broken alarm clock appears and the objective is given
                    revealed = true;
                    Vector3 half;
                    clock = Models.Spawn("BrokenClock", root, 6.5f, true, out half, true);
                    clock.localScale = Vector3.zero;
                    clockT = 0;
                    g.Sfx.Play("thunder", 0.8f);
                    g.Shake(0.35f, 0.7f);
                    g.Hud.Flash(Color.white, 0.55f);
                    g.Hud.Message("“Collect the four pieces.\nRepair the clock to wake up.”", 5.5f, 60);
                    g.Hud.ShowPieces(true);
                    g.Mark("level1_clock");
                }
                if (clock != null)
                {
                    clockT += dt;
                    clock.position = new Vector3(0, 0.6f + Mathf.Sin(clockT * 1.5f) * 0.2f, Z + 13);
                    clock.localScale = Vector3.one * Mathf.SmoothStep(0, 1, clockT * 1.6f);
                    clock.rotation = Quaternion.Euler(Mathf.Sin(clockT * 0.9f) * 6, Tuning.ModelYawTowardCamera + Mathf.Sin(clockT * 0.7f) * 10, 0);
                    if (clockT > 6f)
                    {
                        g.Sparks.Burst(clock.position, g.Gold, 30, 10, 0.7f, 1f, 0);
                        g.Sfx.Play("whoosh");
                        UnityEngine.Object.Destroy(clock.gameObject);
                        clock = null;
                    }
                }
                if (!g.Pieces[0] && p >= Tuning.PieceAtProgress)
                {
                    // halfway: the first clock piece of the level is awarded automatically
                    g.Sparks.Burst(player.position, g.Gold, 28, 8, 0.6f, 1f, 0);
                    g.AwardPiece(0, "Clock piece recovered  (1 of 4)");
                }
                yield return null;
            }
            if (clock != null) UnityEngine.Object.Destroy(clock.gameObject);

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
            yield return GameRoot.Wait(2.2f, dt => { e += dt; Step(dt, Tuning.L1SpeedEnd * 1.2f, false); Atmosphere(1, e / 2f); g.Hud.SetFade(Color.black, Mathf.Clamp01(e / 1.8f)); });
            g.Hud.SetFade(Color.black, 1);
            g.AwardPiece(1, "Clock piece recovered  (2 of 4)");
            Completed = true;
        }

        IEnumerator CardThen(Action done)
        {
            yield return g.Hud.ControlsCard("Level 1 — The Dream", new[] { "W A S D", "SHIFT", "ESC" }, new[] { "Move up, left, down, right", "Fall faster", "Pause" },
                new[] { "Avoid everything in your way. Bigger things cost more hearts.", "Lose all five hearts and the level starts over.", "You fall faster and faster the deeper you go." });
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
