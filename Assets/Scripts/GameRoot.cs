using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Dreamscape
{
    /// <summary>
    /// The whole game flow: title -> falling asleep -> Level 1 (the fall) -> Level 2 (the run) -> waking up.
    /// One of these sits in Assets/Scenes/Main.unity; everything else is created at runtime.
    /// Clock pieces: [0] finish Level 1, [1] Level 1 bonus pickup, [2] Level 2 bonus pickup, [3] finish Level 2.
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
        [NonSerialized] public Fx Fx;
        [NonSerialized] public Light Sun;
        [NonSerialized] public int Hearts;
        [NonSerialized] public bool[] Pieces = new bool[4];
        [NonSerialized] public int Score;
        [NonSerialized] public float RunSeconds;
        [NonSerialized] public int Hits;
        [NonSerialized] public Level1 L1;
        [NonSerialized] public Level2 L2;
        [NonSerialized] public string State = "boot";

        float invuln, shakeT, shakeAmp;
        bool gameplay, paused, pauseOpen;
        Texture2D texTitle, texSky, texCave, texEnd;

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
            Hud = new Hud(transform, Cam);
            texTitle = Resources.Load<Texture2D>("Art/TitleScreen");
            texSky = Resources.Load<Texture2D>("Art/Level1Sky");
            texCave = Resources.Load<Texture2D>("Art/Level2Cave");
            texEnd = Resources.Load<Texture2D>("Art/EndScreen");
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
            if (invuln > 0) invuln -= Time.deltaTime;
            if (gameplay && !paused) RunSeconds += Time.deltaTime;
            if (gameplay && !pauseOpen && In.CancelDown) StartCoroutine(PauseMenu());
        }

        // ---------- shared services for the levels ----------
        public void Mark(string label)
        {
            State = label;
            Debug.Log("[DS] " + label + " hearts=" + Hearts + " pieces=" + PieceCount() + " score=" + Score + " t=" + RunSeconds.ToString("0.0") + " fps=" + (Time.timeScale / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0"));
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
            Shake(0.35f + 0.15f * amount, 0.35f);
            Debug.Log("[DS] hit by " + what + " -" + amount + " hearts=" + Hearts);
            return true;
        }

        public void AwardPiece(int index, string toast)
        {
            if (Pieces[index]) return;
            Pieces[index] = true;
            if (index == 1 || index == 2) Score += Tuning.ScoreOptionalPiece;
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
        }

        public Texture2D SkyTexture { get { return texSky; } }
        public Texture2D CaveTexture { get { return texCave; } }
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
                yield return Title();
                Pieces = new bool[4]; Score = 0; RunSeconds = 0; Hits = 0;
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
                        Fx.Clear();
                        if (completed)
                        {
                            Score += Tuning.ScoreLevelClear + Hearts * Tuning.ScorePerHeart;
                            break;
                        }
                        Mark("gameover_level" + level);
                        Sfx.Loop(null, 0);
                        int pick = 0;
                        yield return Hud.Choice("The dream pulls you back", "You ran out of hearts.\nThe clock is still broken.", "Try again", "Quit to title", r => pick = r);
                        if (pick == 1) { quit = true; break; }
                        retry = true;
                        // the bonus piece of the failed level has to be found again
                        if (level == 1) Pieces[1] = false; else Pieces[2] = false;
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

        IEnumerator FallingAsleep()
        {
            Mark("intro_bedroom");
            var room = Bedroom.Build(transform, true);
            Bedroom.Frame(this, true);
            Sfx.Loop("dream", 0.25f);
            yield return Hud.FadeTo(Color.black, 0, 1.2f);
            Func<bool> skip = () => In.ConfirmDown || In.ClickDown;
            Hud.Message("You set your alarm for 7:30 AM…", 3.5f, 56);
            Sfx.Play("tick");
            yield return WaitReal(3.6f, skip);
            Hud.Message("…and drift off to sleep.", 3f, 56);
            yield return WaitReal(2.6f, skip);
            Hud.Message("", 0);
            yield return Hud.FadeTo(Color.black, 1, 1.4f);
            Destroy(room.gameObject);
        }

        IEnumerator WakingUp()
        {
            // arrives with the screen already white (end of Level 2)
            Mark("ending_eyes");
            Hud.ShowHud(false);
            RenderSettings.fog = false;
            Sfx.Loop(null, 0);
            Hud.SetBackdrop(texEnd, new Rect(0, 0, 1, 1), Color.white);
            StartCoroutine(Hud.FadeTo(Color.white, 0, 1.5f));
            Sfx.Play("alarm");
            yield return Hud.Eyelids(1.3f, 0.02f, 0.3f);
            Sfx.Play("alarm");
            yield return Hud.Eyelids(0.5f, 0.3f, 0.06f);
            yield return Hud.Eyelids(1.4f, 0.06f, 1.1f);
            Mark("ending_eyes_open");
            yield return Hud.FadeTo(Color.white, 1, 0.9f);

            Hud.SetBackdrop(null, new Rect(), Color.white);
            var room = Bedroom.Build(transform, false);
            Bedroom.Frame(this, false);
            Sfx.Play("alarm");
            yield return Hud.FadeTo(Color.white, 0, 1.2f);
            var clockText = Hud.BigLabel("7:30 AM", 120, new Vector2(0.5f, 0.8f), Color.white);
            Hud.Message("It was only a dream.", 4f, 54);
            Mark("ending_bedroom");
            yield return WaitReal(4.2f, () => In.ConfirmDown || In.ClickDown);
            Destroy(clockText.gameObject);
            int total = Score;
            string body = "You repaired the clock and woke up.\n\nClock pieces: " + PieceCount() + " / 4\nScore: " + total.ToString("N0") +
                          "\nTime: " + Mathf.FloorToInt(RunSeconds / 60) + ":" + Mathf.FloorToInt(RunSeconds % 60).ToString("00") + "    Hits taken: " + Hits;
            Mark("game_complete");
            int pick = 0;
            yield return Hud.Choice("GAME COMPLETE", body, "Play again", "Quit", r => pick = r);
            yield return Hud.FadeTo(Color.black, 1, 0.8f);
            Destroy(room.gameObject);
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

    /// <summary>Placeholder bedroom for the opening and ending (the art team has not designed this yet).</summary>
    public static class Bedroom
    {
        public static Transform Build(Transform parent, bool night)
        {
            var r = new GameObject("Bedroom").transform;
            r.SetParent(parent, false);
            r.position = new Vector3(0, -500, 0);
            Color wall = night ? new Color(0.2f, 0.22f, 0.38f) : new Color(0.96f, 0.88f, 0.78f);
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0, -0.05f, 0), new Vector3(9, 0.1f, 7), Mats.NewLit(night ? new Color(0.22f, 0.18f, 0.2f) : new Color(0.72f, 0.55f, 0.4f)), "Floor");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0, 2, 3.5f), new Vector3(9, 4, 0.1f), Mats.NewLit(wall), "WallBack");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-4.5f, 2, 0), new Vector3(0.1f, 4, 7), Mats.NewLit(wall), "WallLeft");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(1.6f, 2.3f, 3.42f), new Vector3(1.8f, 1.4f, 0.06f),
                Mats.NewEmissive(Color.black, night ? new Color(0.25f, 0.35f, 0.9f) : new Color(2.2f, 1.8f, 1.2f)), "Window");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-1.8f, 0.3f, 1.9f), new Vector3(2.2f, 0.6f, 3.0f), Mats.NewLit(new Color(0.55f, 0.4f, 0.3f)), "BedFrame");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-1.8f, 0.68f, 1.75f), new Vector3(2.1f, 0.22f, 2.6f), Mats.NewLit(new Color(0.6f, 0.72f, 0.95f)), "Blanket");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(-1.8f, 0.78f, 3.0f), new Vector3(1.3f, 0.22f, 0.6f), Mats.NewLit(Color.white), "Pillow");
            Prim.Make(PrimitiveType.Cube, r, new Vector3(0.2f, 0.4f, 2.9f), new Vector3(0.9f, 0.8f, 0.8f), Mats.NewLit(new Color(0.5f, 0.36f, 0.27f)), "Nightstand");
            Vector3 half;
            var clock = Models.Spawn("Clock", r, 0.75f, false, out half, true);
            clock.localPosition = new Vector3(0.2f, 0.8f + 0.37f, 2.75f);
            clock.localRotation = Quaternion.Euler(0, Tuning.ModelYawTowardCamera, 0);
            var hero = Models.Spawn("Character", r, 1.2f, false, out half);
            hero.localPosition = night ? new Vector3(-0.6f, 0, 1.6f) : new Vector3(-1.8f, 0.75f, 2.2f);
            hero.localRotation = Quaternion.Euler(0, night ? 110 : 0, 0) * Quaternion.Euler(0, Tuning.ModelYawTowardCamera, 0);
            return r;
        }

        public static void Frame(GameRoot g, bool night)
        {
            g.Cam.transform.position = new Vector3(-0.3f, -500 + 1.7f, -3.4f);
            g.Cam.transform.rotation = Quaternion.Euler(9, 0, 0);
            RenderSettings.fog = false;
            g.Cam.backgroundColor = night ? new Color(0.05f, 0.05f, 0.1f) : new Color(0.9f, 0.85f, 0.8f);
            RenderSettings.ambientLight = night ? new Color(0.36f, 0.38f, 0.6f) : new Color(0.8f, 0.75f, 0.7f);
            g.Sun.color = night ? new Color(0.55f, 0.6f, 1f) : new Color(1f, 0.93f, 0.8f);
            g.Sun.intensity = night ? 0.5f : 1.3f;
            g.Sun.transform.rotation = Quaternion.Euler(40, -35, 0);
        }
    }
}
