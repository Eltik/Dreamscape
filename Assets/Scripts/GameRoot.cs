using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Dreamscape
{
    /// <summary>
    /// The whole game flow: title -> falling asleep -> Level 1 (the fall) -> Level 2 (the run) -> waking up.
    /// One of these sits in Assets/Scenes/Main.unity; everything else is created at runtime.
    /// Clock pieces (story mode, no score): [0] halfway through Level 1, [1] end of Level 1, [2] halfway through Level 2, [3] end of Level 2.
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot I;
        public static float TestSpeed = 1f;   // >1 only when the test bot is fast-forwarding

        // Keeps CreatePrimitive working in builds (Unity strips unused collider types otherwise).
#pragma warning disable 0649, 0169
        BoxCollider keepBox; SphereCollider keepSphere; CapsuleCollider keepCapsule; MeshCollider keepMesh;
#pragma warning restore 0649, 0169

        [NonSerialized] public Camera Cam;
        [NonSerialized] public Hud Hud;
        [NonSerialized] public Sfx Sfx;
        [NonSerialized] public Fx Fx, Sparks;
        [NonSerialized] public Post Post;
        [NonSerialized] public Material Gold;
        [NonSerialized] public Light Sun;
        [NonSerialized] public int Hearts;
        [NonSerialized] public bool[] Pieces = new bool[4];
        [NonSerialized] public float RunSeconds;
        [NonSerialized] public int Hits;
        [NonSerialized] public Level1 L1;
        [NonSerialized] public Level2 L2;
        [NonSerialized] public string State = "boot";

        float invuln, shakeT, shakeAmp, heartIn;
        bool gameplay, paused, pauseOpen;
        Texture2D texTitle, texSky, texCave, texEnd, texStorm, texBedroom;

        public bool Invulnerable { get { return invuln > 0; } }
        public float InvulnLeft { get { return invuln; } }
        public bool Paused { get { return paused; } }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 120;
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(transform, false);
            Cam = camGo.GetComponent<Camera>();
            Cam.fieldOfView = 60; Cam.nearClipPlane = 0.2f; Cam.farClipPlane = 420f;
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = Color.black;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;

            var sunGo = new GameObject("Sun", typeof(Light));
            sunGo.transform.SetParent(transform, false);
            Sun = sunGo.GetComponent<Light>();
            Sun.type = LightType.Directional; Sun.shadows = LightShadows.Soft; Sun.shadowStrength = 0.6f;

            Sfx = new Sfx(gameObject);
            Fx = new Fx(transform);
            Sparks = new Fx(transform, true);
            Post = new Post(gameObject);
            Gold = Mats.NewAdd(new Color(1f, 0.82f, 0.4f, 0.9f), Tex.GlowTexture);
            Hud = new Hud(transform, Cam);
            texTitle = Resources.Load<Texture2D>("Art/TitleScreen");
            texSky = Resources.Load<Texture2D>("Art/Level1Sky");
            texCave = Resources.Load<Texture2D>("Art/Level2Cave");
            texEnd = Resources.Load<Texture2D>("Art/EndScreen");
            texStorm = Resources.Load<Texture2D>("Art/Level1Storm");
            texBedroom = Resources.Load<Texture2D>("Art/Bedroom");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            AutoPlay.Boot(this);
        }

        void Start() { StartCoroutine(Run()); }

        void Update()
        {
            float udt = Time.unscaledDeltaTime * TestSpeed;
            Hud.Tick(udt);
            Sfx.Tick(udt);
            Fx.Tick(Time.deltaTime);
            Sparks.Tick(Time.deltaTime);
            Post.Tick(udt);
            if (gameplay && !paused && Hearts == 1)
            {
                heartIn -= Time.deltaTime;
                if (heartIn <= 0) { heartIn = 1.9f; Sfx.Play("heartbeat", 0.9f); }
            }
            if (invuln > 0) invuln -= Time.deltaTime;
            if (gameplay && !paused) RunSeconds += Time.deltaTime;
            if (gameplay && !pauseOpen && In.CancelDown) StartCoroutine(PauseMenu());
        }

        // ---------- shared services for the levels ----------
        public void Mark(string label)
        {
            State = label;
            Debug.Log("[DS] " + label + " hearts=" + Hearts + " pieces=" + PieceCount() + " t=" + RunSeconds.ToString("0.0") + " fps=" + (Time.timeScale / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0"));
            AutoPlay.Shot(label);
        }

        public int PieceCount() { int n = 0; foreach (var p in Pieces) if (p) n++; return n; }

        public void Shake(float amp, float seconds) { if (amp >= shakeAmp || shakeT <= 0) { shakeAmp = amp; shakeT = seconds; } }

        /// <summary>Levels call this after placing the camera each frame.</summary>
        public void ApplyShake()
        {
            if (shakeT <= 0) return;
            shakeT -= Time.deltaTime;
            Cam.transform.position += UnityEngine.Random.insideUnitSphere * shakeAmp * Mathf.Clamp01(shakeT * 4);
            if (shakeT <= 0) shakeAmp = 0;
        }

        /// <summary>Returns true if the hit landed (false while the player is still flashing from the last one).</summary>
        public bool Damage(int amount, string what)
        {
            if (invuln > 0 || Hearts <= 0) return false;
            Hearts = Mathf.Max(0, Hearts - amount);
            Hits++;
            invuln = Tuning.InvulnSeconds;
            Hud.SetHearts(Hearts);
            Hud.Flash(new Color(0.9f, 0.1f, 0.15f), 0.35f);
            Sfx.Play("hit");
            Post.Kick();
            Shake(0.35f + 0.15f * amount, 0.35f);
            Debug.Log("[DS] hit by " + what + " -" + amount + " hearts=" + Hearts);
            return true;
        }

        public void AwardPiece(int index, string toast)
        {
            if (Pieces[index]) return;
            Pieces[index] = true;
            Hud.SetPieces(Pieces);
            Hud.Toast(toast, 3.5f);
            Sfx.Play("pickup");
            Mark("piece" + index);
        }

        public void SetAtmosphere(Color fog, float fogStart, float fogEnd, Color ambient, Color sun, float sunIntensity, Vector3 sunEuler)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientLight = ambient;
            Cam.backgroundColor = fog;
            Sun.color = sun; Sun.intensity = sunIntensity; Sun.transform.rotation = Quaternion.Euler(sunEuler);
            Sun.shadows = LightShadows.Soft;
        }

        public Texture2D SkyTexture { get { return texSky; } }
        public Texture2D CaveTexture { get { return texCave; } }
        public Texture2D StormTexture { get { return texStorm; } }
        // The Level 1 mockup has HUD pills painted in its top corners; this crop leaves them out.
        public static readonly Rect SkyUv = new Rect(0.04f, 0f, 0.92f, 0.87f);

        /// <summary>Waits in game time (pauses with the game); returns early if skip() is true.</summary>
        public static IEnumerator Wait(float seconds, Action<float> step = null, Func<bool> skip = null)
        {
            while (seconds > 0 && (skip == null || !skip()))
            {
                float dt = Time.deltaTime;
                if (step != null) step(dt);
                seconds -= dt;
                yield return null;
            }
        }

        static IEnumerator WaitReal(float seconds, Func<bool> skip = null)
        {
            while (seconds > 0 && (skip == null || !skip())) { seconds -= Time.unscaledDeltaTime * TestSpeed; yield return null; }
        }

        // ---------- flow ----------
        IEnumerator Run()
        {
            while (true)
            {
                if (AutoPlay.Mode == "ending")
                {
                    // test shortcut: jump straight to the waking-up scene
                    Pieces = new[] { true, true, true, true };
                    Hud.SetFade(Color.white, 1);
                    yield return WakingUp();
                    continue;
                }
                yield return Title();
                Pieces = new bool[4]; RunSeconds = 0; Hits = 0;
                Hud.SetPieces(Pieces);
                yield return FallingAsleep();

                bool quit = false;
                for (int level = 1; level <= 2 && !quit; level++)
                {
                    bool retry = false;
                    while (true)
                    {
                        Hearts = Tuning.MaxHearts; invuln = 0;
                        Hud.SetHearts(Hearts);
                        bool completed;
                        gameplay = true;
                        if (level == 1) { L1 = new Level1(this) { Retry = retry }; yield return L1.Play(); completed = L1.Completed; L1.Dispose(); L1 = null; }
                        else { L2 = new Level2(this) { Retry = retry }; yield return L2.Play(); completed = L2.Completed; L2.Dispose(); L2 = null; }
                        gameplay = false;
                        Hud.ShowHud(false);
                        Fx.Clear(); Sparks.Clear();
                        Sfx.LoopB(null, 0);
                        Post.Set(0.5f, 0.2f, 5, 5, Color.white, 0);
                        if (completed)
                        {
                            break;
                        }
                        Mark("gameover_level" + level);
                        Sfx.Loop(null, 0);
                        int pick = 0;
                        yield return Hud.Choice("The dream pulls you back", "You ran out of hearts.\nThe clock is still broken.", "Try again", "Quit to title", r => pick = r);
                        if (pick == 1) { quit = true; break; }
                        retry = true;
                        // restarting a level gives back the pieces earned in it
                        if (level == 1) Pieces[0] = Pieces[1] = false; else Pieces[2] = Pieces[3] = false;
                        Hud.SetPieces(Pieces);
                    }
                    if (quit) break;
                    if (level == 1)
                    {
                        Mark("level1_complete");
                        int pick = 0;
                        yield return Hud.Choice("Level 1 complete", "You fell through the storm into a dark hole.\nClock pieces: " + PieceCount() + " / 4\n\nContinue to Level 2?", "Continue", "Quit to title", r => pick = r);
                        if (pick == 1) quit = true;
                    }
                }
                if (quit) { Hud.SetFade(Color.black, 1); continue; }
                yield return WakingUp();
            }
        }

        IEnumerator Title()
        {
            Mark("title");
            Time.timeScale = TestSpeed;
            Hud.ShowHud(false);
            RenderSettings.fog = false;
            Hud.SetBackdrop(texTitle, new Rect(0, 0, 1, 1), Color.white);
            Sfx.Loop("dream", 0.5f);
            // the painted play button sits at (0.474, 0.545) of the title painting
            Rect uv = Hud.BackdropUv;
            var pulse = Hud.Pulse(new Vector2((0.474f - uv.x) / uv.width, (0.545f - uv.y) / uv.height), 300);
            var quitHint = Hud.BigLabel("ENTER or click to play      ESC to quit", 26, new Vector2(0.5f, 0.045f), new Color(1, 1, 1, 0.85f));
            yield return Hud.FadeTo(Color.black, 0, 1.2f);
            float t = 0, flashIn = 3;
            while (true)
            {
                t += Time.unscaledDeltaTime;
                pulse.color = new Color(1, 1, 1, 0.25f + 0.2f * Mathf.Sin(t * 3));
                pulse.rectTransform.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(t * 3));
                flashIn -= Time.unscaledDeltaTime;
                if (flashIn <= 0) { flashIn = UnityEngine.Random.Range(4f, 9f); Hud.Flash(new Color(0.85f, 0.88f, 1f), 0.22f); Sfx.Play("thunder", 0.35f); }
                if (In.ConfirmDown || In.ClickDown) break;
                if (In.CancelDown) { Debug.Log("[DS] quit from title"); Application.Quit(); }
                yield return null;
            }
            Sfx.Play("click");
            yield return Hud.FadeTo(Color.black, 1, 0.8f);
            Destroy(pulse.gameObject); Destroy(quitHint.gameObject);
            Hud.SetBackdrop(null, new Rect(), Color.white);
        }

        IEnumerator Look(Quaternion to, float seconds)
        {
            Quaternion from = Cam.transform.rotation;
            float t = 0;
            while (t < 1)
            {
                t += Time.unscaledDeltaTime * TestSpeed / seconds;
                Cam.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
        }

        /// <summary>
        /// Opening shot: the design team's bedroom painting with a slow push toward the bed, then eyelids
        /// closing as you fall asleep (story team). Falls back to the 3D placeholder room if the painting is missing.
        /// </summary>
        IEnumerator FallingAsleep()
        {
            Mark("intro_bedroom");
            Transform room = null;
            Vector2 face = new Vector2(0.75f, 0.42f);      // the hero in bed, in the painting
            if (texBedroom != null)
            {
                RenderSettings.fog = false;
                Cam.transform.position = new Vector3(0, -900, 0);
                Hud.SetBackdrop(texBedroom, new Rect(0, 0, 1, 1), Color.white);
                Post.Set(0.6f, 0.4f, 0, 5, Color.white, 0);
            }
            else
            {
                room = Bedroom.Build(transform, true);
                Bedroom.Frame(this, true);
                Cam.transform.rotation = Bedroom.LookUp;
            }
            Sfx.Loop("dream", 0.25f);
            Func<bool> skip = () => In.ConfirmDown || In.ClickDown;
            var pushing = StartCoroutine(PushIn(face, 11f));
            yield return Hud.FadeTo(Color.black, 0, 1.2f);
            Hud.Message("You set your alarm for 7:30 AM…", 3.5f, 56);
            Sfx.Play("tick");
            yield return WaitReal(3.4f, skip);
            Hud.Message("…and drift off to sleep.", 4.5f, 56);
            Mark("intro_eyes_closing");
            yield return Hud.Eyelids(1.3f, 1.1f, 0.42f);      // heavy eyelids
            yield return Hud.Eyelids(0.6f, 0.42f, 0.8f);
            yield return Hud.Eyelids(1.2f, 0.8f, 0.25f);
            yield return Hud.Eyelids(0.5f, 0.25f, 0.5f);
            yield return Hud.Eyelids(1.8f, 0.5f, 0f);          // asleep
            Hud.SetFade(Color.black, 1);
            Hud.Message("", 0);
            StopCoroutine(pushing);
            Hud.SetBackdrop(null, new Rect(), Color.white);
            if (room != null) Destroy(room.gameObject);
        }

        IEnumerator PushIn(Vector2 center, float seconds)
        {
            float t = 0;
            while (t < 1)
            {
                t += Time.unscaledDeltaTime * TestSpeed / seconds;
                Hud.PushBackdrop(center, Mathf.Lerp(1f, 1.3f, Mathf.SmoothStep(0, 1, t)));
                yield return null;
            }
        }

        /// <summary>Ending shot (story team): first person, eyes opening, then turning to the alarm clock going off.</summary>
        IEnumerator WakingUp()
        {
            // arrives with the screen already white (end of Level 2)
            Mark("ending_eyes");
            Hud.ShowHud(false);
            Sfx.Loop(null, 0);
            Hud.SetBackdrop(null, new Rect(), Color.white);
            var room = Bedroom.Build(transform, false);
            Bedroom.Frame(this, false);
            Cam.transform.rotation = Bedroom.LookUp;
            Sfx.Play("alarm");
            StartCoroutine(Hud.FadeTo(Color.white, 0, 1.4f));
            yield return Hud.Eyelids(1.3f, 0.02f, 0.3f);
            Sfx.Play("alarm");
            yield return Hud.Eyelids(0.5f, 0.3f, 0.06f);
            Sfx.Play("alarm");
            yield return Hud.Eyelids(1.4f, 0.06f, 1.1f);
            Mark("ending_eyes_open");
            yield return Look(Bedroom.LookAtClock, 1.0f);
            var clockText = Hud.BigLabel("7:30 AM", 120, new Vector2(0.5f, 0.84f), Color.white);
            Mark("ending_alarm");
            var clock = room.Find("AlarmClock");
            Quaternion rest = clock.localRotation;
            float ring = 0, next = 0;
            while (ring < 4.2f && !(ring > 1f && (In.ConfirmDown || In.ClickDown)))
            {
                ring += Time.unscaledDeltaTime * TestSpeed;
                next -= Time.unscaledDeltaTime * TestSpeed;
                if (next <= 0) { next = 1.3f; Sfx.Play("alarm"); }
                clock.localRotation = rest * Quaternion.Euler(0, 0, Mathf.Sin(ring * 46) * 7);     // the alarm rattles
                if (ring > 1.6f && ring < 1.7f) Hud.Message("It was only a dream.", 3f, 54);
                yield return null;
            }
            Destroy(clockText.gameObject);
            Hud.Message("", 0);
            // the design team's end-screen painting sits behind the final card
            yield return Hud.FadeTo(Color.white, 1, 0.8f);
            Destroy(room.gameObject);
            RenderSettings.fog = false;
            Hud.SetBackdrop(texEnd, new Rect(0, 0, 1, 1), Color.white);
            yield return Hud.FadeTo(Color.white, 0, 1.0f);
            string body = "You repaired the clock and woke up.\n\nClock pieces: " + PieceCount() + " / 4\nTime: " +
                          Mathf.FloorToInt(RunSeconds / 60) + ":" + Mathf.FloorToInt(RunSeconds % 60).ToString("00");
            Mark("game_complete");
            int pick = 0;
            yield return Hud.Choice("GAME COMPLETE", body, "Play again", "Quit", r => pick = r);
            yield return Hud.FadeTo(Color.black, 1, 0.8f);
            Hud.SetBackdrop(null, new Rect(), Color.white);
            AutoPlay.Finished();
            if (pick == 1) { Debug.Log("[DS] quit after ending"); Application.Quit(); }
        }

        IEnumerator PauseMenu()
        {
            pauseOpen = true; paused = true;
            float prev = Time.timeScale;
            Time.timeScale = 0;
            int pick = 0;
            yield return Hud.Choice("Paused", "A/D or arrows to move.  ENTER resumes.", "Resume", "Quit game", r => pick = r);
            if (pick == 1) { Debug.Log("[DS] quit from pause"); Application.Quit(); }
            Time.timeScale = prev;
            paused = false; pauseOpen = false;
        }
    }

    /// <summary>
    /// Placeholder bedroom for the opening and ending, seen in first person from the pillow
    /// (the art team has not designed this yet). The alarm clock is the team's Clock model.
    /// </summary>
    public static class Bedroom
    {
        static readonly Vector3 Origin = new Vector3(0, -500, 0);
        static readonly Vector3 Head = new Vector3(-1.8f, 1.12f, 2.85f);
        static readonly Vector3 ClockPos = new Vector3(-0.35f, 1.12f, 2.85f);
        public static Quaternion LookAtClock { get { return Quaternion.LookRotation(ClockPos - Head + new Vector3(0, -0.02f, 0)); } }
        public static Quaternion LookUp { get { return Quaternion.LookRotation(new Vector3(0.25f, 0.42f, -1f)); } }

        public static Transform Build(Transform parent, bool night)
        {
            var r = new GameObject("Bedroom").transform;
            r.SetParent(parent, false);
            r.position = Origin;
            Color wall = night ? new Color(0.2f, 0.24f, 0.4f) : new Color(0.56f, 0.64f, 0.82f);      // blue wallpaper, as in the bedroom painting
            Color wood = new Color(0.5f, 0.36f, 0.27f);
            var wallMat = Mats.NewLit(wall);
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0, -0.05f, 0), new Vector3(9, 0.1f, 7), Mats.NewLit(night ? new Color(0.2f, 0.15f, 0.13f) : new Color(0.45f, 0.3f, 0.2f)), "Floor");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0, 3.55f, 0), new Vector3(9, 0.1f, 7), Mats.NewLit(night ? new Color(0.16f, 0.17f, 0.3f) : new Color(0.98f, 0.96f, 0.92f)), "Ceiling");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0, 1.75f, 3.5f), new Vector3(9, 3.6f, 0.1f), wallMat, "WallBack");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0, 1.75f, -3.5f), new Vector3(9, 3.6f, 0.1f), wallMat, "WallFront");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-4.5f, 1.75f, 0), new Vector3(0.1f, 3.6f, 7), wallMat, "WallLeft");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(4.5f, 1.75f, 0), new Vector3(0.1f, 3.6f, 7), wallMat, "WallRight");
            // window on the far wall: moonlight at night, morning sun at the end
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0.6f, 1.9f, -3.43f), new Vector3(2.2f, 1.5f, 0.06f),
                Mats.NewEmissive(Color.black, night ? new Color(0.35f, 0.5f, 1.3f) : new Color(3.2f, 2.6f, 1.7f)), "Window");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0.6f, 1.9f, -3.4f), new Vector3(0.08f, 1.5f, 0.08f), Mats.NewLit(Color.white), "WindowBar");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0.6f, 1.9f, -3.4f), new Vector3(2.2f, 0.08f, 0.08f), Mats.NewLit(Color.white), "WindowBar");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-3.2f, 1.05f, -3.42f), new Vector3(1.0f, 2.1f, 0.08f), Mats.NewLit(wood), "Door");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(3.3f, 0.55f, -2.9f), new Vector3(1.6f, 1.1f, 0.6f), Mats.NewLit(wood), "Dresser");
            Prim.Make(PrimitiveType.Sphere, r, new Vector3(0, 3.35f, 0), new Vector3(0.6f, 0.3f, 0.6f), Mats.NewEmissive(Color.white, night ? Color.black : new Color(0.6f, 0.6f, 0.5f)), "CeilingLamp");
            // glow-in-the-dark stars on the ceiling and the bedside lamp from the painting
            var starMat = Mats.NewEmissive(new Color(0.8f, 0.9f, 0.5f), night ? new Color(1.6f, 2.2f, 0.8f) : new Color(0.5f, 0.6f, 0.3f));
            Vector2[] stars = { new Vector2(-2.6f, -1.8f), new Vector2(-1.2f, -0.4f), new Vector2(0.3f, -2.2f), new Vector2(1.6f, -0.9f), new Vector2(2.8f, -2.4f), new Vector2(-0.4f, 0.9f), new Vector2(1.1f, 1.4f), new Vector2(-2.9f, 0.6f), new Vector2(3.1f, 0.4f) };
            foreach (var st in stars)
                Prim.Make(PrimitiveType.Cube, r, new Vector3(st.x, 3.49f, st.y), new Vector3(0.14f, 0.02f, 0.14f), starMat, "CeilingStar").localRotation = Quaternion.Euler(0, 45, 0);
            Prim.Make(PrimitiveType.Cylinder, r, new Vector3(-0.05f, 0.98f, 3.15f), new Vector3(0.05f, 0.18f, 0.05f), Mats.NewLit(new Color(0.75f, 0.6f, 0.3f)), "LampStand");
            Prim.Make(PrimitiveType.Cylinder, r, new Vector3(-0.05f, 1.28f, 3.15f), new Vector3(0.3f, 0.14f, 0.3f), Mats.NewEmissive(new Color(0.95f, 0.85f, 0.65f), night ? new Color(2.2f, 1.5f, 0.7f) : new Color(0.4f, 0.3f, 0.15f)), "LampShade");
            // the bed you are lying in
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-1.8f, 0.3f, 1.9f), new Vector3(2.2f, 0.6f, 3.0f), Mats.NewLit(new Color(0.55f, 0.4f, 0.3f)), "BedFrame");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-1.8f, 0.68f, 1.45f), new Vector3(2.1f, 0.24f, 2.0f), Mats.NewLit(new Color(0.6f, 0.72f, 0.95f)), "Blanket");
            Prim.Make(PrimitiveType.Sphere, r, new Vector3(-1.8f, 0.86f, 1.7f), new Vector3(1.1f, 0.42f, 1.7f), Mats.NewLit(new Color(0.6f, 0.72f, 0.95f)), "BlanketBody");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-1.8f, 0.78f, 3.0f), new Vector3(1.3f, 0.22f, 0.6f), Mats.NewLit(Color.white), "Pillow");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-0.3f, 0.4f, 2.9f), new Vector3(0.9f, 0.8f, 0.8f), Mats.NewLit(wood), "Nightstand");
            Vector3 half;
            var clock = Models.Spawn("Clock", r, 0.62f, true, out half, true);
            clock.name = "AlarmClock";
            clock.localPosition = ClockPos;
            clock.localRotation = Quaternion.Euler(0, -90, 0) * Quaternion.Euler(0, Tuning.ModelYawTowardCamera - 180, 0);   // faces the pillow
            return r;
        }

        public static void Frame(GameRoot g, bool night)
        {
            g.Cam.transform.position = Origin + Head;
            g.Cam.fieldOfView = 62;
            RenderSettings.fog = false;
            g.Cam.backgroundColor = Color.black;
            RenderSettings.ambientLight = night ? new Color(0.3f, 0.33f, 0.56f) : new Color(0.86f, 0.8f, 0.74f);
            g.Sun.shadows = LightShadows.None;      // it is indoors: the "sun" just shapes the walls
            g.Sun.color = night ? new Color(0.55f, 0.6f, 1f) : new Color(1f, 0.93f, 0.8f);
            g.Sun.intensity = night ? 0.45f : 1.1f;
            g.Sun.transform.rotation = Quaternion.Euler(35, 150, 0);
            g.Post.Set(night ? 0.9f : 0.7f, night ? 0.45f : 0.22f, night ? -10 : 8, 6, Color.white, 0);
        }
    }
}
