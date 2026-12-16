using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>
    /// LEVEL 2 - THE NIGHTMARE. Temple Run-style: the hero runs forward on a stone path while the floor
    /// crumbles away behind them. A/D to move, W to jump, S to slide, SPACE to run faster.
    /// Obstacles are set pieces that drop from the dark as the player gets close:
    ///   Block - a nightmare toy filling one lane: go around it
    ///   Low   - rubble across the path: jump it
    ///   High  - a hanging razor blade: slide under it
    ///   Gap   - missing floor: jump it
    /// Getting hit slows the hero so the collapse catches up; two hits in quick succession and the floor wins.
    /// </summary>
    public class Level2
    {
        public const int Block = 0, Low = 1, High = 2, Gap = 3, Pickup = 4;
        const float RowDepth = 2f;
        const int RowCount = 70;
        static readonly string[] Monsters = { "TeddyBear_nightmare", "Sheep_nightmare", "Unicorn_nightmare", "RagDoll_nightmare" };
        static readonly float[] LaneX = { -2f, 0f, 2f };

        class Row { public Transform T; public int Index; public bool Falling; public float V; public Vector3 Spin; }

        readonly GameRoot g;
        Transform root, player, model, platform;
        readonly List<Row> rows = new List<Row>();
        readonly List<Transform> scenery = new List<Transform>();
        readonly List<Spec> specs = new List<Spec>();
        public readonly List<Ob> Obs = new List<Ob>();
        readonly HashSet<int> gapRows = new HashSet<int>();
        public readonly List<float> GapStarts = new List<float>();
        Material[] stone;
        Material dust, bladeMat, bladeEdge, shadowMat, mistMat, emberMat, beaconMat;
        readonly List<Transform> mist = new List<Transform>();
        readonly List<Transform> embers = new List<Transform>();
        Transform abyss, beacon;
        Light lantern;
        HeroRig hero;
        Transform runner;          // the art team's rigged run cycle, shown while running on the ground
        Animation runAnim;
        float flailT;
        int lastHalfStep;
        float stepIn, crumbleSfxIn, snarlIn;
        int nextSpec, endRow;
        float vy, slideT, stunT, pressure, gap, crumbleIn, runBob, lift;
        bool grounded = true, inGapFall, cheering;
        public float Z, Px, Py, StartZ, EndZ, Speed;
        public bool Playing, Completed, Sliding;
        public bool Retry;   // true after a game over: skip the story beats
        public float Progress { get { return Playing ? Mathf.Clamp01((Z - StartZ) / Tuning.L2Length) : 0; } }

        public Level2(GameRoot game) { g = game; }

        public void Dispose() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); }

        void Build()
        {
            root = new GameObject("Level2_TheNightmare").transform;
            player = new GameObject("Player").transform;
            player.SetParent(root, false);
            Vector3 half;
            model = Models.Spawn("Character", player, 1.7f, false, out half);
            hero = new HeroRig(model);
            if (Models.Has("CharacterRunning"))
            {
                runner = Models.Spawn("CharacterRunning", player, 1.7f, false, out half);
                runAnim = runner.GetComponentInChildren<Animation>();
                if (runAnim == null) { UnityEngine.Object.Destroy(runner.gameObject); runner = null; }
                else { foreach (AnimationState st in runAnim) st.wrapMode = WrapMode.Loop; runAnim.Play(); }
            }
            // worn stone (texture baked by Dreamscape > Setup Project), in three tints
            var stoneBase = Resources.Load<Material>("Materials/Stone");
            Color[] tints = { new Color(0.78f, 0.78f, 0.9f), new Color(0.62f, 0.62f, 0.76f), new Color(0.9f, 0.88f, 1f) };
            stone = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                if (stoneBase != null) { stone[i] = new Material(stoneBase); stone[i].SetColor("_BaseColor", tints[i]); }
                else stone[i] = Mats.NewLit(tints[i] * 0.3f);
            }
            dust = Mats.NewLit(new Color(0.3f, 0.29f, 0.34f));
            bladeMat = Mats.NewLit(new Color(0.55f, 0.56f, 0.6f), 0.8f);
            bladeEdge = Mats.NewEmissive(new Color(0.4f, 0.02f, 0.02f), new Color(4f, 0.15f, 0.15f));
            shadowMat = Mats.NewFade(new Color(0, 0, 0, 0.55f), Tex.GlowTexture);
            mistMat = Mats.NewFade(new Color(0.5f, 0.53f, 0.66f, 0.3f), Gfx.MistTex);
            emberMat = Mats.NewAdd(new Color(1f, 0.38f, 0.14f, 0.9f), Tex.GlowTexture);
            beaconMat = Mats.NewAdd(new Color(1f, 0.82f, 0.5f, 0.5f), Tex.GlowTexture);

            StartZ = 20; EndZ = StartZ + Tuning.L2Length; endRow = Mathf.FloorToInt(EndZ / RowDepth);
            Generate();
            var rng = new System.Random(5);
            System.Func<float> rnd = () => (float)rng.NextDouble();
            for (int i = 0; i < RowCount; i++)
            {
                var row = new Row { T = new GameObject("Row").transform };
                row.T.SetParent(root, false);
                for (int k = 0; k < 3; k++)
                {
                    // uneven, slightly tilted slabs
                    var slab = Prim.Make(PrimitiveType.Cube, row.T, new Vector3(LaneX[k], -0.3f + (rnd() - 0.5f) * 0.1f, RowDepth * 0.5f),
                        new Vector3(1.95f, 0.6f, RowDepth - 0.06f), stone[rng.Next(3)], "Slab");
                    slab.localRotation = Quaternion.Euler((rnd() - 0.5f) * 3.5f, rng.Next(4) * 90, (rnd() - 0.5f) * 3.5f);
                }
                // broken stones along both edges
                for (int side = -1; side <= 1; side += 2)
                    if (rnd() < 0.7f)
                    {
                        float sz = 0.25f + rnd() * 0.45f;
                        var rock = Gfx.MeshObject(Gfx.Rock(rng.Next(5)), row.T, new Vector3(side * (3.05f + rnd() * 0.25f), -0.25f + rnd() * 0.2f, rnd() * RowDepth), new Vector3(sz, sz * 0.8f, sz * 1.2f), stone[rng.Next(3)], "EdgeRock");
                        rock.localRotation = Quaternion.Euler(rnd() * 360, rnd() * 360, 0);
                    }
                rows.Add(row);
                PlaceRow(row, i - 8);
            }
            // jagged spires rising out of the mist, stalactites above, drifting rubble
            for (int i = 0; i < 54; i++)
            {
                int kind = i % 6 == 5 ? 2 : i % 3 == 2 ? 1 : 0;     // 0 spire, 1 stalactite, 2 floating rubble
                float side = i % 2 == 0 ? -1 : 1, h = 9 + rnd() * 20, w = 2.2f + rnd() * 3.2f;
                Transform t;
                if (kind == 0)
                {
                    t = Gfx.MeshObject(Gfx.Rock(rng.Next(4), 0.3f, 0.8f), root, Vector3.zero, new Vector3(w, h, w), stone[i % 3], "Spire");
                    t.position = new Vector3(side * (9 + rnd() * 20), -6 + rnd() * 9 - h, i * 3.7f);
                    t.rotation = Quaternion.Euler((rnd() - 0.5f) * 14, rnd() * 360, (rnd() - 0.5f) * 14);
                }
                else if (kind == 1)
                {
                    t = Gfx.MeshObject(Gfx.Rock(rng.Next(4), 0.3f, 0.8f), root, Vector3.zero, new Vector3(w * 0.7f, 4 + rnd() * 6, w * 0.7f), stone[i % 3], "Stalactite");
                    t.position = new Vector3((rnd() - 0.5f) * 40, 19 + rnd() * 5, i * 3.7f);
                    t.rotation = Quaternion.Euler(180 + (rnd() - 0.5f) * 10, rnd() * 360, 0);
                }
                else
                {
                    float sz = 0.6f + rnd() * 1.0f;
                    t = Gfx.MeshObject(Gfx.Rock(rng.Next(5)), root, Vector3.zero, new Vector3(sz * 1.5f, sz * 0.6f, sz * 1.3f), stone[i % 3], "Rubble");
                    t.position = new Vector3(side * (7.5f + rnd() * 7), -3 + rnd() * 7, i * 3.7f);
                    t.rotation = Quaternion.Euler(rnd() * 40, rnd() * 360, rnd() * 40);
                }
                scenery.Add(t);
            }
            // mist banks beside and below the path
            for (int i = 0; i < 16; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                var m = Prim.Make(PrimitiveType.Quad, root, new Vector3(side * (21 + rnd() * 10), -5 + rnd() * 6, i * 11f), new Vector3(30 + rnd() * 12, 11 + rnd() * 6, 1), mistMat, "Mist");
                m.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mist.Add(m);
            }
            // a dull red glow far below, embers drifting up, and a lantern glow on the hero
            abyss = Prim.Make(PrimitiveType.Quad, root, Vector3.zero, new Vector3(150, 150, 1), Mats.NewAdd(new Color(0.55f, 0.07f, 0.05f, 0.55f), Tex.GlowTexture), "AbyssGlow");
            abyss.rotation = Quaternion.Euler(90, 0, 0);
            abyss.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 46; i++)
            {
                float sz = 0.06f + rnd() * 0.16f;
                var e = Prim.Make(PrimitiveType.Quad, root, new Vector3((rnd() - 0.5f) * 30, -6 + rnd() * 14, rnd() * 70), Vector3.one * sz, emberMat, "Ember");
                e.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                embers.Add(e);
            }
            var lg = new GameObject("Lantern", typeof(Light));
            lg.transform.SetParent(root, false);
            lantern = lg.GetComponent<Light>();
            lantern.type = LightType.Point; lantern.color = new Color(0.72f, 0.74f, 1f); lantern.range = 17; lantern.intensity = 9; lantern.shadows = LightShadows.None;
            // the clock, glowing through the dark at the end of the path
            beacon = Prim.Make(PrimitiveType.Quad, root, Vector3.zero, Vector3.one * 10, beaconMat, "ClockBeacon");
            beacon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // the final platform and the broken clock
            platform = new GameObject("FinalPlatform").transform;
            platform.SetParent(root, false);
            platform.position = new Vector3(0, 0, EndZ + 11);
            Prim.Make(PrimitiveType.Cylinder, platform, new Vector3(0, -0.3f, 0), new Vector3(20, 0.3f, 20), stone[2], "Platform");
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2, sz = 0.6f + rnd() * 0.9f;
                Gfx.MeshObject(Gfx.Rock(rng.Next(5)), platform, new Vector3(Mathf.Cos(a) * 10.2f, -0.2f, Mathf.Sin(a) * 10.2f), new Vector3(sz, sz * 0.7f, sz), stone[i % 3], "RimRock").localRotation = Quaternion.Euler(rnd() * 360, rnd() * 360, 0);
            }
            var clock = Models.Spawn("BrokenClock", platform, 7f, true, out half, true);
            clock.name = "BrokenClock";
            clock.localPosition = new Vector3(0, 4.4f, 6.5f);
            clock.localRotation = Quaternion.Euler(0, Tuning.ModelYawTowardCamera, 0);
            Prim.Glow(platform, new Vector3(0, 4.4f, 7.2f), 16, new Color(1f, 0.8f, 0.5f, 0.35f));

            g.Hud.SetBackdrop(g.CaveTexture, new Rect(0, 0, 1, 1), new Color(0.75f, 0.75f, 0.8f));
            Atmosphere();
            Z = StartZ - 6; gap = Tuning.CollapseGap;
        }

        void Atmosphere()
        {
            // lift: 0 = nightmare, 1 = the dream returning on the final platform
            g.SetAtmosphere(Color.Lerp(new Color(0.13f, 0.14f, 0.18f), new Color(0.84f, 0.73f, 0.96f), lift), Mathf.Lerp(22, 60, lift), Mathf.Lerp(95, 170, lift),
                Color.Lerp(new Color(0.34f, 0.33f, 0.45f), new Color(0.86f, 0.8f, 0.92f), lift),
                Color.Lerp(new Color(0.6f, 0.62f, 0.9f), new Color(1f, 0.95f, 0.9f), lift), Mathf.Lerp(0.7f, 1.0f, lift), new Vector3(50, -20, 0));
            g.Post.Set(Mathf.Lerp(1.1f, 0.55f, lift), Mathf.Lerp(0.46f, 0.18f, lift), Mathf.Lerp(-18, 12, lift), Mathf.Lerp(18, 4, lift), Color.Lerp(new Color(0.84f, 0.88f, 1f), Color.white, lift), 0);
            if (lantern != null) lantern.intensity = 9 * (1 - lift);
            mistMat.SetColor("_BaseColor", new Color(0.5f, 0.53f, 0.66f, 0.3f * (1 - lift)));
            emberMat.SetColor("_BaseColor", new Color(1f, 0.38f, 0.14f, 0.9f * (1 - lift)));
        }

        void AddGap(float z)
        {
            int r = Mathf.RoundToInt((StartZ + z) / RowDepth);
            gapRows.Add(r); gapRows.Add(r + 1);
            GapStarts.Add(r * RowDepth);
        }

        /// <summary>Lays out the obstacle course from a fixed seed. Lanes: 0 left, 1 middle, 2 right.</summary>
        void Generate()
        {
            var rng = new System.Random(730);
            Func<float> rnd = () => (float)rng.NextDouble();
            float L = Tuning.L2Length;
            for (float d = 45; d < L - 60;)
            {
                float p = d / L;
                int roll = rng.Next(100);
                int kind = p < 0.12f ? (roll < 60 ? Block : Low) : roll < 38 ? Block : roll < 62 ? Low : roll < 84 ? High : Gap;
                if (kind == Block)
                {
                    int lane = rng.Next(3);
                    specs.Add(new Spec { Z = d, X = LaneX[lane], Kind = Block, Model = Monsters[rng.Next(4)], Size = 3.3f, Damage = Tuning.BigDamage, Piece = -1 });
                    if (p > 0.3f && rnd() < 0.3f + 0.4f * p)
                    {
                        int other = (lane + 1 + rng.Next(2)) % 3;
                        specs.Add(new Spec { Z = d + rnd() * 1.5f, X = LaneX[other], Kind = Block, Model = Monsters[rng.Next(4)], Size = 3.3f, Damage = Tuning.BigDamage, Piece = -1 });
                    }
                }
                else if (kind == Low)
                {
                    for (int lane = 0; lane < 3; lane++) specs.Add(new Spec { Z = d, X = LaneX[lane], Kind = Low, Damage = Tuning.SmallDamage, Piece = -1 });
                }
                else if (kind == High) specs.Add(new Spec { Z = d, X = 0, Kind = High, Damage = Tuning.SmallDamage, Piece = -1 });
                else AddGap(d);
                d += Mathf.Lerp(Tuning.L2ObstacleGapStart, Tuning.L2ObstacleGapEnd, p) * (0.9f + 0.25f * rnd());
            }
            specs.Sort((a, b) => a.Z.CompareTo(b.Z));
        }

        void PlaceRow(Row row, int index)
        {
            row.Index = index; row.Falling = false; row.V = 0;
            row.T.position = new Vector3(0, 0, index * RowDepth);
            row.T.rotation = Quaternion.identity;
            row.T.gameObject.SetActive(!gapRows.Contains(index) && index <= endRow);
        }

        Ob Spawn(Spec s)
        {
            var o = new Ob { Pos = new Vector3(s.X, 0, StartZ + s.Z), Damage = s.Damage, Kind = s.Kind, Piece = s.Piece };
            Vector3 half;
            if (s.Kind == Pickup)
            {
                o.T = ClockPieces.Make(root, s.Piece, 1.5f);
                o.Pos.y = s.Y; o.Half = new Vector3(1.1f, 0.9f, 1.2f); o.Spin = 90; o.RestY = s.Y; o.Landed = true;
                o.T.position = o.Pos;
                Obs.Add(o);
                return o;
            }
            if (s.Kind == Block)
            {
                o.T = Models.Spawn(s.Model, root, s.Size, false, out half);
                o.Rig = new ToyRig(o.T, s.Z);
                o.Scary = true;
                o.Spin = Tuning.ModelYawTowardCamera + (s.Z * 31 % 30) - 15;     // resting yaw
                o.T.rotation = Quaternion.Euler(0, o.Spin, 0);
                o.Half = new Vector3(Mathf.Min(half.x, 0.95f), half.y, Mathf.Min(half.z, 0.8f));
                o.RestY = 0; o.Pos.y = 0;
            }
            else if (s.Kind == Low)
            {
                o.T = Models.Spawn("Anvil_rusty_bloody", root, 1.0f, false, out half);
                o.T.rotation = Quaternion.Euler(0, (s.Z * 47 + s.X * 60) % 360, 0);
                o.T.localScale = new Vector3(1.15f, 1f, 1.15f);
                o.Half = new Vector3(1.0f, 0.5f, 0.55f);
                o.RestY = 0;
            }
            else
            {
                // razor blade placeholder: a wide hanging blade with a glowing edge
                o.T = new GameObject("RazorBlade_placeholder").transform;
                o.T.SetParent(root, false);
                Prim.Make(PrimitiveType.Cube, o.T, new Vector3(0, 2.6f, 0), new Vector3(6.8f, 2.6f, 0.12f), bladeMat, "Blade");
                Prim.Make(PrimitiveType.Cube, o.T, new Vector3(0, 1.27f, 0), new Vector3(6.8f, 0.08f, 0.16f), bladeEdge, "Edge");
                Prim.Make(PrimitiveType.Cylinder, o.T, new Vector3(-2.6f, 12, 0), new Vector3(0.12f, 8, 0.12f), bladeMat, "Chain");
                Prim.Make(PrimitiveType.Cylinder, o.T, new Vector3(2.6f, 12, 0), new Vector3(0.12f, 8, 0.12f), bladeMat, "Chain");
                o.Half = new Vector3(3.4f, 1.3f, 0.3f);
                o.RestY = 0;
            }
            o.FallT = 0;
            o.Shadow = Prim.Make(PrimitiveType.Quad, root, new Vector3(o.Pos.x, 0.03f, o.Pos.z), Vector3.zero, shadowMat, "Shadow");
            o.Shadow.rotation = Quaternion.Euler(90, 0, 0);
            o.Shadow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            o.T.position = o.Pos + Vector3.up * 30;
            Obs.Add(o);
            return o;
        }

        Vector3 Center(Ob o)
        {
            float cy = o.Kind == High ? 2.55f : o.Kind == Pickup ? 0 : o.Half.y;
            return new Vector3(o.Pos.x, o.Pos.y + cy, o.Pos.z);
        }

        public float NextGapStart(float fromZ)
        {
            foreach (var s in GapStarts) if (s + 2 * RowDepth > fromZ) return s;
            return float.MaxValue;
        }

        void Step(float dt, float speed, bool control)
        {
            Speed = speed;
            float prevZ = Z;
            Z += speed * dt;
            if (control)
            {
                Px = Mathf.Clamp(Px + In.X * Tuning.L2StrafeSpeed * dt, -Tuning.L2HalfWidth, Tuning.L2HalfWidth);
                if (In.JumpDown && grounded) { vy = 4 * Tuning.JumpHeight / Tuning.JumpTime; grounded = false; slideT = 0; g.Sfx.Play("jump"); }
                if (In.SlideHeld)
                {
                    if (grounded && slideT <= 0) { slideT = Tuning.SlideTime; g.Sfx.Play("slide"); }
                    else if (grounded && slideT < 0.15f) slideT = 0.15f;    // keep sliding while the key is held
                    else if (!grounded) vy = Mathf.Min(vy, -16);             // slam down out of a jump
                }
            }
            if (!grounded)
            {
                vy -= 8 * Tuning.JumpHeight / (Tuning.JumpTime * Tuning.JumpTime) * dt;
                Py += vy * dt;
                if (Py <= 0)
                {
                    if (!inGapFall && !OverGap(Z)) { Py = 0; vy = 0; grounded = true; }   // landed on stone
                    else inGapFall = true;                                               // came down over a hole
                }
            }
            if (slideT > 0) slideT -= dt;
            Sliding = grounded && slideT > 0;
            if (stunT > 0) stunT -= dt;
            pressure = Mathf.Max(0, pressure - dt / Tuning.PressureDecaySeconds);

            // animate the hero: run cycle with footsteps, jump tuck, slide
            runBob += dt * speed * 1.15f * (8.33f / Tuning.L2Speed);   // stride rate stays natural at the faster run speed
            player.position = new Vector3(Px, Py, Z);
            bool moving = speed > 0.5f;
            float lean = Sliding ? -62 : 0;
            model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.Euler(lean, Tuning.ModelYawTowardCamera + 180 + (control ? In.X * 12 : 0), control ? -In.X * 6 : 0), dt * 14);
            model.localPosition = new Vector3(0, grounded && !Sliding && moving ? Mathf.Abs(Mathf.Sin(runBob)) * 0.12f : (Sliding ? 0.22f : 0), 0);
            if (Sliding) hero.Slide(dt);
            else if (!grounded) hero.Jump(dt, Mathf.Clamp01(vy / 10f));
            else if (moving)
            {
                if (hero.Run(dt, runBob, speed > Tuning.L2Speed + 1 ? 1 : 0) && Playing && runner == null) g.Sfx.Play("step", 0.5f, UnityEngine.Random.Range(0.92f, 1.08f));
            }
            else if (cheering) hero.Cheer(dt);
            else hero.Idle(dt);
            // on the ground and running: show the rigged run cycle. Jumps, slides, hits and standing use the posed model.
            flailT -= dt;
            bool visible = !g.Invulnerable || Mathf.Repeat(g.InvulnLeft * 12, 1) > 0.4f;
            bool useRunner = runner != null && grounded && !Sliding && moving && flailT <= 0;
            if (runner != null)
            {
                runner.gameObject.SetActive(useRunner && visible);
                runner.localRotation = Quaternion.Euler(0, Tuning.RunnerYaw + (control ? In.X * 14 : 0), control ? -In.X * 6 : 0);
                if (useRunner)
                    foreach (AnimationState st in runAnim)
                    {
                        st.speed = Tuning.RunnerAnimSpeed * speed / Tuning.L2Speed;
                        int halfStep = Mathf.FloorToInt(st.normalizedTime * 2);
                        if (halfStep != lastHalfStep) { lastHalfStep = halfStep; if (Playing) g.Sfx.Play("step", 0.5f, UnityEngine.Random.Range(0.92f, 1.08f)); }
                        break;
                    }
            }
            model.gameObject.SetActive(!useRunner && visible);
            lantern.transform.position = new Vector3(Px, 2.9f + Py, Z - 0.8f);

            // fixed camera angle; it only shakes
            g.Cam.transform.position = new Vector3(Px * 0.35f, 3.3f + Py * 0.15f, Z - 6.6f);
            g.Cam.transform.rotation = Quaternion.Euler(10.5f, 0, 0);
            g.Cam.fieldOfView = Mathf.Lerp(g.Cam.fieldOfView, In.Fast && control ? 68 : 60, dt * 4);
            if (Playing && gap < 3f) g.Shake(0.05f + (3f - gap) * 0.06f, 0.1f);
            g.ApplyShake();

            // the floor: recycle rows ahead, drop rows behind the collapse line
            float target = pressure > 0.02f ? Tuning.CollapseGapStunned : Tuning.CollapseGap;
            gap = Mathf.MoveTowards(gap, target, (target < gap ? 3.2f : 1.3f) * dt);
            float collapseZ = Playing ? Z - gap : float.MinValue;
            foreach (var row in rows)
            {
                float rz = row.Index * RowDepth;
                if (rz + RowDepth < Z - 14) { PlaceRow(row, row.Index + RowCount); continue; }
                if (!row.Falling && rz + RowDepth < collapseZ)
                {
                    row.Falling = true;
                    row.Spin = UnityEngine.Random.onUnitSphere * 120;
                    if (row.T.gameObject.activeSelf && UnityEngine.Random.value < 0.6f) g.Fx.Burst(row.T.position + new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0, 1), dust, 3, 3, 0.3f, 0.7f);
                    if (crumbleSfxIn <= 0 && row.T.gameObject.activeSelf)
                    {
                        // real rock-fall recordings, louder the closer the edge is
                        crumbleSfxIn = UnityEngine.Random.Range(0.28f, 0.6f);
                        g.Sfx.Play("crumble", gap < 2.5f ? 0.85f : 0.4f, UnityEngine.Random.Range(0.8f, 1.15f));
                    }
                }
                if (row.Falling) { row.V += 30 * dt; row.T.position += Vector3.down * row.V * dt; row.T.Rotate(row.Spin * dt); }
            }
            crumbleSfxIn -= dt;
            g.Sfx.LoopB(Playing ? "rumble" : null, Playing ? Mathf.Lerp(0.95f, 0.4f, Mathf.InverseLerp(1.4f, 3.2f, gap)) : 0);
            // scenery, mist, embers, the abyss glow and the clock beacon travel with the player
            foreach (var m in mist)
            {
                if (m.position.z < Z - 12) m.position += new Vector3(0, 0, 16 * 11f);
                m.position += new Vector3(Mathf.Sin(Time.time * 0.2f + m.position.z) * 0.4f * dt, 0, 0);
            }
            foreach (var e in embers)
            {
                e.position += new Vector3(Mathf.Sin(Time.time * 1.3f + e.position.z) * 0.5f, 1.1f, 0) * dt;
                if (e.position.z < Z - 6 || e.position.y > 9) e.position = new Vector3(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(-7f, -1f), Z + UnityEngine.Random.Range(4f, 70f));
            }
            abyss.position = new Vector3(0, -24, Z + 35);
            float near = Mathf.InverseLerp(0, 1, Progress);
            beacon.position = new Vector3(0, 5.5f, Mathf.Min(Z + 58, EndZ + 17));
            beacon.localScale = Vector3.one * Mathf.Lerp(7, 26, near);
            beaconMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.5f, Mathf.Lerp(0.35f, 0.8f, near) * (0.85f + 0.15f * Mathf.Sin(Time.time * 2)) * (1 - lift)));
            foreach (var t in scenery) if (t.position.z < Z - 20) t.position += new Vector3(0, 0, 54 * 3.7f);

            if (!Playing) return;
            while (nextSpec < specs.Count && StartZ + specs[nextSpec].Z < Z + Tuning.L2SpawnAhead) Spawn(specs[nextSpec++]);
            float pcy = Py + (Sliding ? 0.42f : 0.88f), phy = Sliding ? 0.42f : 0.85f;
            for (int i = Obs.Count - 1; i >= 0; i--)
            {
                var o = Obs[i];
                if (o.FallT >= 0 && !o.Landed)
                {
                    o.FallT += dt / 0.85f;
                    float k = Mathf.Clamp01(o.FallT);
                    o.T.position = new Vector3(o.Pos.x, o.RestY + (o.Kind == High ? 14 : 30) * (1 - k * k), o.Pos.z);
                    o.Shadow.localScale = Vector3.one * (o.Kind == High ? 0 : 1.2f + 2.6f * k);
                    if (k >= 1)
                    {
                        o.Landed = true;
                        float dist = o.Pos.z - Z;
                        g.Sfx.Play(o.Kind == High ? "blade" : "land", Mathf.Clamp01(1.2f - dist / 50f) * 0.8f, UnityEngine.Random.Range(0.8f, 1.1f));
                        o.Squash = 1;
                        if (o.Kind != High) { g.Fx.Burst(o.Pos, dust, 7, 5, 0.3f, 0.8f); g.Shake(0.12f, 0.2f); }
                    }
                }
                if (o.Kind == Pickup) { o.T.Rotate(0, o.Spin * dt, 0, Space.World); o.T.position = o.Pos + Vector3.up * Mathf.Sin(Time.time * 2) * 0.15f; }
                if (o.Landed && o.Kind == Block)
                {
                    // monsters: squash on landing, sway, twitch their heads, lean at the hero as they get close
                    float dzm = o.Pos.z - Z, alert = Mathf.Clamp01(1 - dzm / 22f);
                    o.Squash = Mathf.MoveTowards(o.Squash, 0, dt * 3);
                    float sq = 1 - 0.28f * o.Squash * Mathf.Cos(o.Squash * 9);
                    o.T.localScale = new Vector3(2 - sq, sq, 2 - sq);
                    float tt = Time.time + o.Pos.z;
                    o.T.rotation = Quaternion.Euler(-16 * alert * alert + Mathf.Sin(tt * 1.7f) * 2, 0, Mathf.Sin(tt * 1.1f) * 5) * Quaternion.Euler(0, o.Spin + Mathf.Clamp((Px - o.Pos.x) * -9, -30, 30) * alert, 0);
                    if (o.Rig != null) o.Rig.Tick(dt, true, alert);
                    if (alert > 0.45f && !o.Passed && dzm > 0) { o.Passed = true; g.Sfx.Play("monster", 0.7f, UnityEngine.Random.Range(0.85f, 1.1f)); }
                }
                if (o.Landed && o.Kind == High) o.T.rotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 2.2f + o.Pos.z) * 2.5f);
                if (o.Pos.z < Z - 12)
                {
                    if (o.Shadow != null) UnityEngine.Object.Destroy(o.Shadow.gameObject);
                    UnityEngine.Object.Destroy(o.T.gameObject); Obs.RemoveAt(i); continue;
                }
                if (o.Dead) continue;
                Vector3 c = Center(o);
                bool zHit = c.z + o.Half.z + 0.35f >= prevZ && c.z - o.Half.z - 0.35f <= Z;
                if (zHit && Mathf.Abs(c.x - Px) < o.Half.x + 0.36f && Mathf.Abs(c.y - pcy) < o.Half.y + phy)
                {
                    if (o.Kind == Pickup)
                    {
                        o.Dead = true; o.T.gameObject.SetActive(false);
                        g.Sparks.Burst(o.Pos, g.Gold, 22, 7, 0.5f, 0.9f, 0);
                        g.AwardPiece(o.Piece, "Clock piece recovered");
                    }
                    else if (g.Damage(o.Damage, o.T.name)) { o.Dead = true; Stun(); }
                }
            }
            // missing floor
            if (grounded && OverGap(Z) && g.Hearts > 0)
            {
                grounded = false; vy = -2;
            }
            if (Py < -3f && g.Hearts > 0)
            {
                // fell through a gap: lose hearts, get set back on the far side
                g.Damage(Tuning.BigDamage, "gap");
                Stun();
                float s = NextGapStart(Z - 2 * RowDepth);
                if (s != float.MaxValue) Z = Mathf.Max(Z, s + 2 * RowDepth + 0.6f);
                Py = 0; vy = 0; grounded = true; inGapFall = false;
            }
        }

        bool OverGap(float z) { return gapRows.Contains(Mathf.FloorToInt(z / RowDepth)); }

        void Stun()
        {
            stunT = Tuning.StunSeconds;
            pressure += 1f;
            hero.Hit();
            flailT = 0.5f;
            g.Hud.Toast(Caught ? "" : "The floor is catching up!", 1.5f);
        }

        public bool Caught { get { return pressure >= Tuning.CaughtPressure; } }

        public IEnumerator Play()
        {
            Build();
            g.Mark("level2_intro");
            g.Sfx.Loop("nightmare", 0.55f);
            g.Hud.ShowHud(false);
            Func<bool> skip = () => In.ConfirmDown || In.ClickDown;
            // drop in from the hole above
            Py = 14; grounded = false; vy = -4;
            g.StartCoroutine(g.Hud.FadeTo(Color.black, 0, 1.4f));
            bool landed = false;
            yield return GameRoot.Wait(1.6f, dt => { Step(dt, 0, false); if (grounded && !landed) { landed = true; g.Sfx.Play("land"); g.Shake(0.4f, 0.4f); g.Fx.Burst(player.position, dust, 10, 5, 0.3f, 0.8f); } });
            if (!Retry)
            {
                g.Hud.Message("The dream has turned.", 3f, 58);
                yield return GameRoot.Wait(3.0f, dt => Step(dt, 0, false), skip);
                g.Hud.Message("The clock is at the end of the path.\nRun — the floor will not wait.", 4f, 52);
                g.Mark("level2_message");
                yield return GameRoot.Wait(4.0f, dt => Step(dt, 0, false), skip);
            }
            g.Hud.Message("", 0);
            var cardDone = false;
            g.StartCoroutine(CardThen(() => cardDone = true));
            while (!cardDone) { Step(Time.deltaTime, 0, false); yield return null; }

            // ---- play ----
            Playing = true;
            g.Hud.ShowHud(true);
            g.Mark("level2_play");
            while (Z < EndZ && g.Hearts > 0 && !Caught)
            {
                float speed = (In.Fast ? Tuning.L2SprintSpeed : Tuning.L2Speed) * (stunT > 0 ? Tuning.StunSpeedFactor : 1f);
                Step(Time.deltaTime, speed, true);
                g.Hud.SetProgress(Progress);
                if (!g.Pieces[2] && Progress >= Tuning.PieceAtProgress)
                {
                    // halfway: the first clock piece of the level is awarded automatically
                    g.Sparks.Burst(player.position + Vector3.up, g.Gold, 28, 8, 0.6f, 1f, 0);
                    g.AwardPiece(2, "Clock piece recovered  (3 of 4)");
                }
                yield return null;
            }

            if (g.Hearts <= 0 || Caught)
            {
                g.Mark(Caught ? "level2_caught" : "level2_dead");
                if (Caught) { g.Hearts = 0; g.Hud.SetHearts(0); g.Hud.Toast("The floor gave way beneath you.", 2f); }
                float d = 0; gap = 0;
                grounded = false; vy = 0; inGapFall = true;
                yield return GameRoot.Wait(1.7f, dt =>
                {
                    d += dt; pressure = 5;
                    foreach (var row in rows) if (row.Index * RowDepth < Z + 6) row.Falling = true;
                    Step(dt, 3f, false);
                    Py -= 9 * d * dt; player.position = new Vector3(Px, Py, Z); model.Rotate(260 * dt, 0, 90 * dt, Space.Self);
                    g.Hud.SetFade(Color.black, Mathf.Clamp01(d / 1.5f));
                });
                Completed = false;
                yield break;
            }

            // ---- the final platform ----
            Playing = false;
            g.Mark("level2_platform");
            g.Hud.SetProgress(1);
            foreach (var o in Obs) { if (o.Shadow != null) o.Shadow.gameObject.SetActive(false); }
            float runTo = EndZ + 8.5f;
            while (Z < runTo) { Px = Mathf.MoveTowards(Px, 0, 4 * Time.deltaTime); Step(Time.deltaTime, Mathf.Max(2.5f, (runTo - Z) * 1.6f), false); yield return null; }
            foreach (var row in rows) if (row.Index * RowDepth < EndZ - 4) row.Falling = true;
            g.Sfx.Play("crumble", 0.9f, 0.7f);
            g.Hud.Message("You made it. You are safe.", 3.5f, 58);
            g.Sfx.Loop("dream", 0.5f);
            g.Hud.SetBackdrop(g.SkyTexture, GameRoot.SkyUv, Color.white, 3.5f);
            yield return GameRoot.Wait(3.6f, dt =>
            {
                lift = Mathf.MoveTowards(lift, 1, dt / 3.2f); Atmosphere(); Step(dt, 0, false);
                foreach (var rock in scenery) rock.position += (rock.position.y > 8 ? Vector3.up : Vector3.down) * 16 * dt;   // the cave melts away
            });
            g.Mark("level2_lifted");
            g.AwardPiece(3, "The last clock piece!  (4 of 4)");
            yield return GameRoot.Wait(1.6f, dt => Step(dt, 0, false));

            // ---- repair the clock ----
            var broken = platform.Find("BrokenClock");
            Vector3 clockPos = broken.position;
            for (int i = 0; i < 4; i++)
            {
                if (!g.Pieces[i]) continue;
                var piece = ClockPieces.Make(root, i, 1.2f);
                Vector3 from = player.position + new Vector3(0, 1.6f, 0);
                float t = 0;
                yield return GameRoot.Wait(0.9f, dt =>
                {
                    t += dt / 0.9f;
                    piece.position = Vector3.Lerp(from, clockPos, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 3f;
                    piece.Rotate(0, 400 * dt, 0);
                    Step(dt, 0, false);
                });
                UnityEngine.Object.Destroy(piece.gameObject);
                g.Sfx.Play("pickup", 0.8f, 0.9f + i * 0.1f);
                g.Sparks.Burst(clockPos, g.Gold, 16, 7, 0.5f, 0.8f, 0);
            }
            g.Hud.Flash(Color.white, 0.8f);
            UnityEngine.Object.Destroy(broken.gameObject);
            Vector3 half;
            var whole = Models.Spawn("Clock", platform, 7f, true, out half, true);
            whole.position = clockPos;
            whole.localRotation = Quaternion.Euler(0, Tuning.ModelYawTowardCamera, 0);
            // placeholder hands until the clock model has separate ones
            var hands = new GameObject("Hands_placeholder").transform;
            hands.SetParent(platform, false);
            hands.position = clockPos + new Vector3(0, 0, -0.75f);
            var minute = new GameObject("Minute").transform; minute.SetParent(hands, false);
            Prim.Make(PrimitiveType.Cube, minute, new Vector3(0, 1.25f, 0), new Vector3(0.14f, 2.5f, 0.06f), Mats.NewEmissive(Color.black, new Color(1.6f, 1.2f, 0.5f)), "MinuteHand");
            var hour = new GameObject("Hour").transform; hour.SetParent(hands, false);
            Prim.Make(PrimitiveType.Cube, hour, new Vector3(0, 0.8f, 0), new Vector3(0.2f, 1.6f, 0.06f), Mats.NewEmissive(Color.black, new Color(1.6f, 1.2f, 0.5f)), "HourHand");
            cheering = true;
            g.Sparks.Burst(clockPos, g.Gold, 40, 11, 0.8f, 1.2f, 0);
            g.Hud.Message("The clock is whole again.", 3.5f, 58);
            g.Mark("level2_clock_repaired");
            float spin = 0, tick = 0;
            g.StartCoroutine(FadeWhiteLate());
            yield return GameRoot.Wait(4.6f, dt =>
            {
                spin += dt;
                minute.localRotation = Quaternion.Euler(0, 0, -spin * 180 - 180);     // racing round to 7:30
                hour.localRotation = Quaternion.Euler(0, 0, -225 + Mathf.Sin(spin) * 2);
                tick -= dt; if (tick <= 0) { tick = 0.33f; g.Sfx.Play("tick", 0.9f); }
                Step(dt, 0, false);
            });
            g.Hud.SetFade(Color.white, 1);
            Completed = true;
        }

        IEnumerator FadeWhiteLate()
        {
            yield return GameRoot.Wait(2.2f);
            yield return g.Hud.FadeTo(Color.white, 1, 2.2f);
        }

        IEnumerator CardThen(Action done)
        {
            yield return g.Hud.ControlsCard("Level 2 — The Nightmare", new[] { "A  D", "W", "S", "SPACE", "ESC" },
                new[] { "Move left / right", "Jump", "Crouch and slide", "Run faster", "Pause" },
                new[] { "Go around monsters, jump rubble and gaps, slide under blades.", "A hit costs hearts and lets the crumbling floor catch up.", "You collect a clock piece halfway and the last one at the clock." });
            done();
        }
    }
}
