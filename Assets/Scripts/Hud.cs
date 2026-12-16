using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Dreamscape
{
    /// <summary>
    /// All 2D interface, built in code: backdrop paintings, HUD (hearts + clock pieces, as in the Level 1 mockup),
    /// messages, fades and menus. Colours and layout are placeholders for the UI team to restyle.
    /// </summary>
    public class Hud
    {
        public static Font Font;
        static readonly Color Ink = new Color(0.25f, 0.2f, 0.36f);
        static readonly Color HeartRed = new Color(0.93f, 0.33f, 0.37f);
        static readonly Color PiecePurple = new Color(0.55f, 0.45f, 0.72f);

        readonly Camera cam;
        readonly Transform root;
        Canvas bgCanvas, hudCanvas, topCanvas, menuCanvas;
        RawImage bgA, bgB, bgC, bgD;      // A/B: main painting (two zooming copies). C/D: a second painting blended over it
        bool overlayOn; Vector2 overlayCenter; Rect overlayBase; float overlayBlend;
        float bgFade = 1, bgFadeSpeed;
        GameObject hudGroup, piecesPill;
        bool zoomOn; Vector2 zoomCenter; Rect zoomBase; float zoomPhase;
        readonly Image[] hearts = new Image[Tuning.MaxHearts];
        readonly Image[] segs = new Image[4];
        RectTransform progFill;
        Text score, msg, toast;
        Image fade, flash;
        float msgT, toastT, flashA;
        GameObject card;

        public Hud(Transform parent, Camera camera)
        {
            cam = camera;
            root = new GameObject("UI").transform;
            root.SetParent(parent, false);
            if (Font == null)
            {
                Font = Font.CreateDynamicFontFromOSFont(new[] { "Arial Rounded MT Bold", "Avenir Next", "Helvetica Neue", "Arial" }, 48);
                if (Font == null) Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(root, false);
            try { es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions(); } catch (Exception e) { Debug.Log("[DS] UI default actions: " + e.Message); }

            bgCanvas = MakeCanvas("Backdrop", -100, false);
            bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            bgCanvas.worldCamera = cam;
            bgCanvas.planeDistance = cam.farClipPlane * 0.92f;
            bgB = MakeRaw(bgCanvas.transform, "BackdropB");
            bgA = MakeRaw(bgCanvas.transform, "BackdropA");
            bgD = MakeRaw(bgCanvas.transform, "OverlayD");
            bgC = MakeRaw(bgCanvas.transform, "OverlayC");
            bgA.enabled = bgB.enabled = bgC.enabled = bgD.enabled = false;

            hudCanvas = MakeCanvas("HUD", 10, false);
            topCanvas = MakeCanvas("Overlay", 100, false);
            menuCanvas = MakeCanvas("Menus", 200, true);
            BuildHud();

            flash = MakeImage(topCanvas.transform, "Flash", null, new Color(1, 0, 0, 0));
            Stretch(flash.rectTransform);
            fade = MakeImage(topCanvas.transform, "Fade", null, new Color(0, 0, 0, 0));
            Stretch(fade.rectTransform);

            msg = MakeText(menuCanvas.transform, "", 64, Color.white, TextAnchor.MiddleCenter);
            Place(msg.rectTransform, new Vector2(0.5f, 0.8f), new Vector2(1500, 320));
            AddOutline(msg, new Color(0.12f, 0.08f, 0.2f, 0.9f), 3);
            toast = MakeText(menuCanvas.transform, "", 40, Color.white, TextAnchor.MiddleCenter);
            Place(toast.rectTransform, new Vector2(0.5f, 0.2f), new Vector2(1500, 120));
            AddOutline(toast, new Color(0.12f, 0.08f, 0.2f, 0.9f), 2);
            msg.color = toast.color = new Color(1, 1, 1, 0);
        }

        // ---------- builders ----------
        Canvas MakeCanvas(string name, int order, bool raycast)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(root, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            if (raycast) go.AddComponent<GraphicRaycaster>();
            return c;
        }

        static RawImage MakeRaw(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RawImage));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RawImage>();
            r.raycastTarget = false;
            Stretch(r.rectTransform);
            return r;
        }

        static Image MakeImage(Transform parent, string name, Sprite s, Color c)
        {
            var go = new GameObject(name, typeof(Image));
            go.transform.SetParent(parent, false);
            var i = go.GetComponent<Image>();
            i.sprite = s; i.color = c; i.raycastTarget = false;
            if (s != null && s.border.sqrMagnitude > 0) i.type = Image.Type.Sliced;
            return i;
        }

        static Text MakeText(Transform parent, string text, int size, Color c, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = size; t.color = c; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.supportRichText = true;
            return t;
        }

        static void AddOutline(Text t, Color c, float d)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = c; o.effectDistance = new Vector2(d, -d);
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2? offset = null, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset ?? Vector2.zero;
        }

        void BuildHud()
        {
            hudGroup = new GameObject("HudGroup", typeof(RectTransform));
            hudGroup.transform.SetParent(hudCanvas.transform, false);
            Stretch((RectTransform)hudGroup.transform);

            // hearts pill, top-left (matches the Level 1 mockup)
            var hp = MakeImage(hudGroup.transform, "Hearts", Tex.Pill, Color.white);
            Place(hp.rectTransform, new Vector2(0, 1), new Vector2(54 * Tuning.MaxHearts + 40, 76), new Vector2(40, -40), new Vector2(0, 1));
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i] = MakeImage(hp.transform, "Heart" + i, Tex.Heart, HeartRed);
                Place(hearts[i].rectTransform, new Vector2(0, 0.5f), new Vector2(44, 44), new Vector2(47 + i * 54, 0));
            }

            // clock pieces pill, top-right
            var cp = MakeImage(hudGroup.transform, "ClockPieces", Tex.Pill, Color.white);
            piecesPill = cp.gameObject;
            Place(cp.rectTransform, new Vector2(1, 1), new Vector2(372, 76), new Vector2(-40, -40), new Vector2(1, 1));
            var icon = MakeImage(cp.transform, "ClockIcon", Tex.ClockIcon, Ink);
            Place(icon.rectTransform, new Vector2(0, 0.5f), new Vector2(46, 46), new Vector2(44, 0));
            for (int i = 0; i < 4; i++)
            {
                segs[i] = MakeImage(cp.transform, "Piece" + i, Tex.Pill, PiecePurple);
                Place(segs[i].rectTransform, new Vector2(0, 0.5f), new Vector2(62, 22), new Vector2(112 + i * 70, 0));
            }

            // progress bar, top-centre
            var bar = MakeImage(hudGroup.transform, "Progress", Tex.Pill, new Color(1, 1, 1, 0.45f));
            Place(bar.rectTransform, new Vector2(0.5f, 1), new Vector2(520, 18), new Vector2(0, -68));
            var fill = MakeImage(bar.transform, "Fill", Tex.Pill, new Color(1, 1, 1, 0.95f));
            progFill = fill.rectTransform;
            progFill.anchorMin = new Vector2(0, 0); progFill.anchorMax = new Vector2(0, 1); progFill.pivot = new Vector2(0, 0.5f);
            progFill.offsetMin = Vector2.zero; progFill.offsetMax = Vector2.zero;

            score = MakeText(hudGroup.transform, "", 30, Color.white, TextAnchor.UpperCenter);
            Place(score.rectTransform, new Vector2(0.5f, 1), new Vector2(520, 40), new Vector2(0, -104));
            AddOutline(score, new Color(0.12f, 0.08f, 0.2f, 0.8f), 2);
            hudGroup.SetActive(false);
        }

        // ---------- HUD state ----------
        public void ShowHud(bool on) { hudGroup.SetActive(on); if (on) piecesPill.SetActive(true); }
        /// <summary>Hides the clock-piece bar until the story reveals the objective.</summary>
        public void ShowPieces(bool on) { piecesPill.SetActive(on); }

        public void SetHearts(int n)
        {
            for (int i = 0; i < hearts.Length; i++) hearts[i].color = i < n ? HeartRed : new Color(0.75f, 0.72f, 0.8f, 0.45f);
        }

        public void SetPieces(bool[] p)
        {
            for (int i = 0; i < 4; i++) segs[i].color = p[i] ? PiecePurple : new Color(0.55f, 0.45f, 0.72f, 0.22f);
        }

        public void SetProgress(float p)
        {
            progFill.sizeDelta = new Vector2(520 * Mathf.Clamp01(p), 0);
        }

        public void Message(string text, float seconds, int size = 64) { msg.text = text; msg.fontSize = size; msgT = seconds; }
        public void Toast(string text, float seconds) { toast.text = text; toastT = seconds; }
        public void Flash(Color c, float alpha) { flash.color = new Color(c.r, c.g, c.b, alpha); flashA = alpha; }
        public void SetFade(Color c, float a) { fade.color = new Color(c.r, c.g, c.b, a); }
        public float FadeAlpha { get { return fade.color.a; } }

        public IEnumerator FadeTo(Color c, float target, float seconds)
        {
            float from = fade.color.a, t = 0;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime * GameRoot.TestSpeed;
                SetFade(c, Mathf.Lerp(from, target, t / seconds));
                yield return null;
            }
            SetFade(c, target);
        }

        public void Tick(float udt)
        {
            msgT -= udt; toastT -= udt;
            SetAlpha(msg, Mathf.Clamp01(msgT * 2));
            SetAlpha(toast, Mathf.Clamp01(toastT * 2));
            if (flashA > 0) { flashA = Mathf.MoveTowards(flashA, 0, udt * 1.5f); var c = flash.color; c.a = flashA; flash.color = c; }
            if (bgFade < 1)
            {
                bgFade = Mathf.MoveTowards(bgFade, 1, udt * bgFadeSpeed);
                var c = bgA.color; c.a = bgFade; bgA.color = c;
                if (bgFade >= 1) bgB.enabled = false;
            }
        }

        static void SetAlpha(Graphic g, float a) { var c = g.color; c.a = a; g.color = c; }

        // ---------- backdrop paintings ----------
        /// <summary>Shows a painting behind the 3D scene. uv = the part of the image to use; it is cropped to fill the screen.</summary>
        public void SetBackdrop(Texture tex, Rect uv, Color tint, float fadeSeconds = 0)
        {
            zoomOn = false; overlayOn = false;
            bgC.enabled = bgD.enabled = false;
            if (tex == null) { bgA.enabled = bgB.enabled = false; return; }
            if (bgA.enabled && fadeSeconds > 0)
            {
                bgB.texture = bgA.texture; bgB.uvRect = bgA.uvRect; bgB.color = new Color(bgA.color.r, bgA.color.g, bgA.color.b, 1); bgB.enabled = true;
                bgFade = 0; bgFadeSpeed = 1f / fadeSeconds;
            }
            else { bgFade = 1; bgB.enabled = false; }
            float regionAspect = (uv.width * tex.width) / (uv.height * tex.height);
            float screenAspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            if (regionAspect > screenAspect) { float w = uv.width * screenAspect / regionAspect; uv = new Rect(uv.x + (uv.width - w) * 0.5f, uv.y, w, uv.height); }
            else { float h = uv.height * regionAspect / screenAspect; uv = new Rect(uv.x, uv.y + (uv.height - h) * 0.5f, uv.width, h); }
            bgA.texture = tex; bgA.uvRect = uv; bgA.enabled = true;
            zoomBase = uv;
            bgA.color = new Color(tint.r, tint.g, tint.b, bgFade);
        }

        public Rect BackdropUv { get { return bgA.uvRect; } }
        public void TintBackdrop(Color tint)
        {
            bgA.color = new Color(tint.r, tint.g, tint.b, bgA.color.a);
            if (zoomOn) bgB.color = new Color(tint.r, tint.g, tint.b, 1);
            if (overlayOn) { bgC.color = new Color(tint.r, tint.g, tint.b, bgC.color.a); bgD.color = new Color(tint.r, tint.g, tint.b, bgD.color.a); }
        }

        /// <summary>One-way camera push on a still painting: scale 1 = as set, 1.2 = 20% closer to the given point.</summary>
        public void PushBackdrop(Vector2 centerUv, float scale)
        {
            if (!bgA.enabled || zoomOn) return;
            bgA.uvRect = new Rect(centerUv.x - (centerUv.x - zoomBase.x) / scale, centerUv.y - (centerUv.y - zoomBase.y) / scale, zoomBase.width / scale, zoomBase.height / scale);
        }

        /// <summary>
        /// A second painting that zooms the same way and is blended over the first with SetOverlayBlend
        /// (Level 1 uses it to turn the dream sky into the storm sky).
        /// </summary>
        public void StartBackdropOverlay(Texture tex, Rect uv, Vector2 centerUv)
        {
            if (tex == null || !zoomOn) return;
            float regionAspect = (uv.width * tex.width) / (uv.height * tex.height);
            float screenAspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            if (regionAspect > screenAspect) { float w = uv.width * screenAspect / regionAspect; uv = new Rect(Mathf.Clamp(centerUv.x - w * 0.5f, uv.x, uv.xMax - w), uv.y, w, uv.height); }
            else { float h = uv.height * regionAspect / screenAspect; uv = new Rect(uv.x, Mathf.Clamp(centerUv.y - h * 0.5f, uv.y, uv.yMax - h), uv.width, h); }
            overlayOn = true; overlayBase = uv; overlayCenter = centerUv; overlayBlend = 0;
            bgC.texture = bgD.texture = tex;
            bgC.color = bgD.color = new Color(1, 1, 1, 0);
        }

        public void SetOverlayBlend(float blend) { overlayBlend = Mathf.Clamp01(blend); }

        /// <summary>
        /// Makes the backdrop painting flow outward from a point (uv of the whole image), as if falling into it.
        /// Two copies zoom from 1x to 2x half a cycle apart and cross-fade, so the motion never ends or pops.
        /// </summary>
        public void StartBackdropZoom(Vector2 centerUv)
        {
            if (!bgA.enabled) return;
            zoomOn = true; zoomCenter = centerUv; zoomBase = bgA.uvRect; zoomPhase = 0;
            bgFade = 1;
            bgB.texture = bgA.texture; bgB.enabled = true;
            bgB.color = new Color(bgA.color.r, bgA.color.g, bgA.color.b, 1);
        }

        /// <summary>Call every frame while zooming; cyclesPerSecond sets how fast the sky rushes past.</summary>
        public void TickBackdropZoom(float dt, float cyclesPerSecond)
        {
            if (!zoomOn) return;
            zoomPhase = Mathf.Repeat(zoomPhase + dt * cyclesPerSecond, 1);
            float fa = zoomPhase, fb = Mathf.Repeat(zoomPhase + 0.5f, 1);
            bgA.uvRect = Zoomed(Mathf.Pow(2, fa));
            bgB.uvRect = Zoomed(Mathf.Pow(2, fb));
            var c = bgA.color; c.a = 1 - Mathf.Abs(2 * fa - 1); bgA.color = c;     // top copy fades in, then out
            if (!overlayOn) return;
            bool show = overlayBlend > 0.002f;
            bgC.enabled = bgD.enabled = show;
            if (!show) return;
            float fc = Mathf.Repeat(zoomPhase + 0.25f, 1), fd = Mathf.Repeat(zoomPhase + 0.75f, 1);
            bgC.uvRect = ZoomedAround(overlayBase, overlayCenter, Mathf.Pow(2, fc));
            bgD.uvRect = ZoomedAround(overlayBase, overlayCenter, Mathf.Pow(2, fd));
            var d = bgD.color; d.a = overlayBlend; bgD.color = d;
            var e = bgC.color; e.a = overlayBlend * (1 - Mathf.Abs(2 * fc - 1)); bgC.color = e;
        }

        static Rect ZoomedAround(Rect b, Vector2 c, float scale)
        {
            return new Rect(c.x - (c.x - b.x) / scale, c.y - (c.y - b.y) / scale, b.width / scale, b.height / scale);
        }

        Rect Zoomed(float scale)
        {
            return new Rect(zoomCenter.x - (zoomCenter.x - zoomBase.x) / scale, zoomCenter.y - (zoomCenter.y - zoomBase.y) / scale, zoomBase.width / scale, zoomBase.height / scale);
        }

        // ---------- cards and menus ----------
        RectTransform MakeCard(Vector2 size)
        {
            ClearCard();
            card = new GameObject("Card", typeof(RectTransform));
            card.transform.SetParent(menuCanvas.transform, false);
            Stretch((RectTransform)card.transform);
            var dim = MakeImage(card.transform, "Dim", null, new Color(0.08f, 0.05f, 0.15f, 0.55f));
            Stretch(dim.rectTransform);
            var panel = MakeImage(card.transform, "Panel", Tex.Card, new Color(1, 1, 1, 0.96f));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), size);
            return panel.rectTransform;
        }

        public void ClearCard() { if (card != null) UnityEngine.Object.Destroy(card); card = null; }

        Button MakeButton(Transform parent, string label, Vector2 pos, bool primary, Action onClick)
        {
            var img = MakeImage(parent, "Button_" + label, Tex.Pill, primary ? PiecePurple : new Color(0.86f, 0.83f, 0.92f));
            img.raycastTarget = true;
            Place(img.rectTransform, new Vector2(0.5f, 0), new Vector2(380, 84), pos);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            var t = MakeText(img.transform, label, 34, primary ? Color.white : Ink, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            return b;
        }

        /// <summary>Modal card with one or two buttons. ENTER/SPACE picks the first, ESC the second. result: 0 or 1.</summary>
        public IEnumerator Choice(string title, string body, string primary, string secondary, Action<int> result)
        {
            var panel = MakeCard(new Vector2(1040, 620));
            var tt = MakeText(panel, title, 62, Ink, TextAnchor.UpperCenter);
            Place(tt.rectTransform, new Vector2(0.5f, 1), new Vector2(940, 90), new Vector2(0, -80));
            var bt = MakeText(panel, body, 34, new Color(0.35f, 0.3f, 0.45f), TextAnchor.UpperCenter);
            Place(bt.rectTransform, new Vector2(0.5f, 1), new Vector2(900, 300), new Vector2(0, -310));
            bt.lineSpacing = 1.25f;
            int picked = -1;
            if (secondary == null) MakeButton(panel, primary, new Vector2(0, 92), true, () => picked = 0);
            else
            {
                MakeButton(panel, primary, new Vector2(-210, 92), true, () => picked = 0);
                MakeButton(panel, secondary, new Vector2(210, 92), false, () => picked = 1);
            }
            var hint = MakeText(panel, secondary == null ? "ENTER" : "ENTER                                              ESC", 20, new Color(0.6f, 0.56f, 0.7f), TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(900, 30), new Vector2(0, 30));
            yield return null;
            while (picked < 0)
            {
                if (In.ConfirmDown) picked = 0;
                else if (secondary != null && In.CancelDown) picked = 1;
                yield return null;
            }
            GameRoot.I.Sfx.Play("click");
            ClearCard();
            result(picked);
        }

        /// <summary>"Controls should display on screen before the level starts."</summary>
        public IEnumerator ControlsCard(string title, string[] keys, string[] actions, string[] rules)
        {
            var panel = MakeCard(new Vector2(1080, 270 + keys.Length * 86 + rules.Length * 50));
            var tt = MakeText(panel, title, 54, Ink, TextAnchor.UpperCenter);
            Place(tt.rectTransform, new Vector2(0.5f, 1), new Vector2(900, 80), new Vector2(0, -70));
            for (int i = 0; i < keys.Length; i++)
            {
                var key = MakeImage(panel, "Key", Tex.Pill, new Color(0.9f, 0.87f, 0.96f));
                Place(key.rectTransform, new Vector2(0.5f, 1), new Vector2(250, 64), new Vector2(-250, -180 - i * 86));
                var kt = MakeText(key.transform, keys[i], 32, Ink, TextAnchor.MiddleCenter);
                Stretch(kt.rectTransform);
                var at = MakeText(panel, actions[i], 34, new Color(0.35f, 0.3f, 0.45f), TextAnchor.MiddleLeft);
                Place(at.rectTransform, new Vector2(0.5f, 1), new Vector2(520, 64), new Vector2(170, -180 - i * 86));
            }
            for (int i = 0; i < rules.Length; i++)
            {
                var rt = MakeText(panel, rules[i], 26, Ink, TextAnchor.MiddleCenter);
                Place(rt.rectTransform, new Vector2(0.5f, 1), new Vector2(1000, 46), new Vector2(0, -170 - keys.Length * 86 - i * 50));
            }
            var hint = MakeText(panel, "Press ENTER to begin", 30, PiecePurple, TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(900, 50), new Vector2(0, 56));
            yield return null;
            GameRoot.I.Mark("controls_card");
            while (!In.ConfirmDown && !In.ClickDown) yield return null;
            GameRoot.I.Sfx.Play("click");
            ClearCard();
        }

        /// <summary>Full-screen black bars that open like eyelids (ending).</summary>
        public IEnumerator Eyelids(float seconds, float fromOpen, float toOpen)
        {
            var top = MakeImage(topCanvas.transform, "LidTop", null, Color.black);
            var bot = MakeImage(topCanvas.transform, "LidBottom", null, Color.black);
            float t = 0;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime * GameRoot.TestSpeed;
                float open = Mathf.Lerp(fromOpen, toOpen, Mathf.SmoothStep(0, 1, t / seconds)) * 0.5f;
                top.rectTransform.anchorMin = new Vector2(0, 0.5f + open); top.rectTransform.anchorMax = Vector2.one;
                bot.rectTransform.anchorMin = Vector2.zero; bot.rectTransform.anchorMax = new Vector2(1, 0.5f - open);
                top.rectTransform.offsetMin = top.rectTransform.offsetMax = bot.rectTransform.offsetMin = bot.rectTransform.offsetMax = Vector2.zero;
                yield return null;
            }
            UnityEngine.Object.Destroy(top.gameObject);
            UnityEngine.Object.Destroy(bot.gameObject);
        }

        /// <summary>A pulsing ring, used over the painted play button on the title screen.</summary>
        public Image Pulse(Vector2 screen01, float size)
        {
            var i = MakeImage(hudCanvas.transform, "Pulse", Tex.Glow, new Color(1, 1, 1, 0.5f));
            Place(i.rectTransform, screen01, new Vector2(size, size));
            return i;
        }

        public Text BigLabel(string text, int size, Vector2 anchor, Color c)
        {
            var t = MakeText(hudCanvas.transform, text, size, c, TextAnchor.MiddleCenter);
            Place(t.rectTransform, anchor, new Vector2(1700, size * 2.5f));
            AddOutline(t, new Color(0.12f, 0.08f, 0.2f, 0.85f), 3);
            return t;
        }
    }
}
