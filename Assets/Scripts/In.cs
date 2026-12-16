using UnityEngine;
using UnityEngine.InputSystem;

namespace Dreamscape
{
    /// <summary>All player input in one place. The test bot drives the same switches.</summary>
    public static class In
    {
        public static bool Bot;
        public static float BotX, BotY;
        public static bool BotJump, BotSlide, BotFast, BotConfirm, BotCancel;

        static bool Held(Key a) { var k = Keyboard.current; return k != null && k[a].isPressed; }
        static bool Down(Key a) { var k = Keyboard.current; return k != null && k[a].wasPressedThisFrame; }

        public static float X
        {
            get
            {
                if (Bot) return BotX;
                float v = 0;
                if (Held(Key.A) || Held(Key.LeftArrow)) v -= 1;
                if (Held(Key.D) || Held(Key.RightArrow)) v += 1;
                return v;
            }
        }

        public static float Y
        {
            get
            {
                if (Bot) return BotY;
                float v = 0;
                if (Held(Key.S) || Held(Key.DownArrow)) v -= 1;
                if (Held(Key.W) || Held(Key.UpArrow)) v += 1;
                return v;
            }
        }

        public static bool JumpDown { get { return Bot ? BotJump : Down(Key.W) || Down(Key.UpArrow); } }
        public static bool SlideHeld { get { return Bot ? BotSlide : Held(Key.S) || Held(Key.DownArrow); } }
        public static bool Fast { get { return Bot ? BotFast : Held(Key.Space); } }
        /// <summary>Level 1: hold SHIFT to fall faster.</summary>
        public static bool FallFast { get { return Bot ? BotFast : Held(Key.LeftShift) || Held(Key.RightShift); } }

        public static bool ClickDown
        {
            get { var m = Mouse.current; return !Bot && m != null && m.leftButton.wasPressedThisFrame; }
        }

        public static bool ConfirmDown
        {
            get
            {
                if (Bot) { bool b = BotConfirm; BotConfirm = false; return b; }
                return Down(Key.Enter) || Down(Key.NumpadEnter) || Down(Key.Space);
            }
        }

        public static bool CancelDown
        {
            get
            {
                if (Bot) { bool b = BotCancel; BotCancel = false; return b; }
                return Down(Key.Escape);
            }
        }
    }
}
