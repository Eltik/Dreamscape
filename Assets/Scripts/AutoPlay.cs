using System;
using System.IO;
using UnityEngine;

namespace Dreamscape
{
    /// <summary>
    /// Self-test bot. Launch the built game with:
    ///   Dreamscape -autotest full|idle|idle2|nobonus  [-shots &lt;folder&gt;] [-speed 3]
    ///   (idle = never touches the controls; idle2 = plays Level 1, then stands still in Level 2; ending = only the waking-up scene)
    /// It plays both levels by itself, saves screenshots, logs "[DS] ..." lines and quits at the end.
    /// Does nothing in a normal launch.
    /// </summary>
    public class AutoPlay : MonoBehaviour
    {
        static AutoPlay I;
        public static string Mode { get { return I != null ? I.mode : null; } }
        GameRoot g;
        string mode, shotDir;
        int shotIndex, deaths;
        float nextShot = 3f, confirmIn = 0.5f, slideHold;

        public static void Boot(GameRoot game)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-autotest");
            if (at < 0) return;
            I = game.gameObject.AddComponent<AutoPlay>();
            I.g = game;
            I.mode = at + 1 < args.Length ? args[at + 1] : "full";
            int si = Array.IndexOf(args, "-shots");
            if (si >= 0 && si + 1 < args.Length) { I.shotDir = args[si + 1]; Directory.CreateDirectory(I.shotDir); }
            int sp = Array.IndexOf(args, "-speed");
            if (sp >= 0 && sp + 1 < args.Length) GameRoot.TestSpeed = float.Parse(args[sp + 1], System.Globalization.CultureInfo.InvariantCulture);
            Time.timeScale = GameRoot.TestSpeed;
            In.Bot = true;
            Debug.Log("[DS] autotest mode=" + I.mode + " speed=" + GameRoot.TestSpeed);
        }

        public static void Shot(string label)
        {
            if (I == null || I.shotDir == null) return;
            ScreenCapture.CaptureScreenshot(Path.Combine(I.shotDir, (I.shotIndex++).ToString("000") + "_" + label + ".png"));
        }

        public static void Finished()
        {
            if (I == null) return;
            Debug.Log("[DS] autotest finished OK");
            Application.Quit();
        }

        void Update()
        {
            In.BotJump = false; In.BotX = In.BotY = 0; In.BotFast = false;
            float udt = Time.unscaledDeltaTime;
            nextShot -= udt;
            if (nextShot <= 0) { nextShot = 5f; Shot("t_" + g.State); }

            // press ENTER through menus, cards and cut-scenes
            confirmIn -= udt;
            bool inPlay = (g.L1 != null && g.L1.Playing) || (g.L2 != null && g.L2.Playing);
            if (!inPlay && confirmIn <= 0)
            {
                confirmIn = 1.2f;
                if (g.State.StartsWith("gameover"))
                {
                    deaths++;
                    if (mode == "idle" || mode == "idle2" || deaths > 6) { Debug.Log("[DS] autotest stopping after game over, deaths=" + deaths); Application.Quit(); return; }
                }
                In.BotConfirm = true;
            }
            if (mode == "idle" || !inPlay || (mode == "idle2" && g.L2 != null)) { In.BotSlide = false; return; }
            if (g.L1 != null) PlayLevel1(g.L1); else PlayLevel2(g.L2);
        }

        void PlayLevel1(Level1 l)
        {
            // pick the spot in the play area that stays furthest from everything coming up
            Vector2 best = new Vector2(l.Px, l.Py);
            float bestScore = float.MinValue;
            Ob piece = null;
            foreach (var o in l.Obs) if (o.Piece >= 0 && !o.Dead && o.Pos.z > l.Z && o.Pos.z - l.Z < 110) piece = o;
            for (int ix = -4; ix <= 4; ix++)
                for (int iy = -3; iy <= 3; iy++)
                {
                    var c = new Vector2(ix * Tuning.L1HalfWidth / 4f, iy * Tuning.L1HalfHeight / 3f);
                    float clear = 6f;
                    foreach (var o in l.Obs)
                    {
                        float dz = o.Pos.z - l.Z;
                        if (o.Dead || o.Piece >= 0 || dz < -1.5f || dz > Mathf.Max(34f, l.Speed * 2.4f)) continue;
                        float tt = dz / Mathf.Max(1f, l.Speed);
                        Vector3 pos = o.Pos + o.Vel * tt;
                        float k = Mathf.Max(Mathf.Abs(pos.x - c.x) - o.Half.x - 0.5f, Mathf.Abs(pos.y - c.y) - o.Half.y - 0.5f);
                        clear = Mathf.Min(clear, k + dz * 0.04f);
                    }
                    Vector2 want = piece != null && mode != "nobonus" ? new Vector2(piece.Pos.x, piece.Pos.y) : Vector2.zero;
                    float score = Mathf.Min(clear, 1.6f) * 3 - (c - new Vector2(l.Px, l.Py)).magnitude * 0.12f - (c - want).magnitude * (piece != null ? 0.5f : 0.05f);
                    if (score > bestScore) { bestScore = score; best = c; }
                }
            Vector2 d = best - new Vector2(l.Px, l.Py);
            In.BotX = Mathf.Abs(d.x) > 0.25f ? Mathf.Sign(d.x) : 0;
            In.BotY = Mathf.Abs(d.y) > 0.25f ? Mathf.Sign(d.y) : 0;
            In.BotFast = l.Progress > 0.15f && l.Progress < 0.3f;   // exercise "fall faster" for a stretch
        }

        void PlayLevel2(Level2 l)
        {
            float speed = Mathf.Max(4f, l.Speed);
            // choose the lane with the most room ahead
            float bestX = l.Px, bestClear = -1;
            Ob piece = null;
            foreach (var o in l.Obs) if (o.Kind == Level2.Pickup && !o.Dead && o.Pos.z > l.Z - 1) piece = o;
            foreach (float lane in new[] { -2f, 0f, 2f })
            {
                float clear = 40;
                foreach (var o in l.Obs)
                {
                    float dz = o.Pos.z - l.Z;
                    if (o.Dead || o.Kind != Level2.Block || dz < -1.5f || dz > 40) continue;
                    if (Mathf.Abs(o.Pos.x - lane) < o.Half.x + 0.6f) clear = Mathf.Min(clear, dz);
                }
                if (Mathf.Abs(lane - l.Px) < 0.6f) clear += 4;                 // prefer staying put
                if (piece != null && mode != "nobonus" && piece.Pos.z - l.Z < 14 && Mathf.Abs(lane - piece.Pos.x) < 1f) clear += 100;
                if (clear > bestClear) { bestClear = clear; bestX = lane; }
            }
            float dx = bestX - l.Px;
            In.BotX = Mathf.Abs(dx) > 0.12f ? Mathf.Sign(dx) : 0;

            bool slide = false;
            foreach (var o in l.Obs)
            {
                float dz = o.Pos.z - l.Z;
                if (o.Dead || dz < -2f || dz > 12) continue;
                bool inMyWay = Mathf.Abs(o.Pos.x - l.Px) < o.Half.x + 0.45f;
                if (o.Kind == Level2.Low && inMyWay && dz < speed * 0.36f + 0.4f && dz > 0.5f) In.BotJump = true;
                if (o.Kind == Level2.Pickup && mode != "nobonus" && inMyWay && dz < speed * 0.36f + 0.4f) In.BotJump = true;
                if (o.Kind == Level2.High && dz < speed * 0.5f && dz > -1.2f) slide = true;
            }
            float gs = l.NextGapStart(l.Z);
            if (gs - l.Z < Mathf.Max(1.3f, speed * 0.12f) && gs - l.Z > -0.5f) In.BotJump = true;
            slideHold = slide ? 0.1f : slideHold - Time.deltaTime;
            In.BotSlide = slideHold > 0;
            if (In.BotSlide) In.BotJump = false;
            In.BotFast = l.Progress > 0.1f && l.Progress < 0.2f;       // exercise "run faster" for a stretch
        }
    }
}
