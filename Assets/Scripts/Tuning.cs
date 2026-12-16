namespace Dreamscape
{
    /// <summary>Every number a designer is likely to want to change lives here.</summary>
    public static class Tuning
    {
        // ---- Health ----
        public const int MaxHearts = 5;
        public const float InvulnSeconds = 1.2f;      // grace period after a hit
        public const int SmallDamage = 1;             // small object
        public const int BigDamage = 2;               // big object ("the bigger the object, the more damage")

        // ---- Level 1: the fall ----
        public const float L1Length = 2080f;          // metres fallen during play (was 1300 at the old, slower speeds)
        public const float L1SpeedStart = 8f;          // fall speed at the top (was 5: playtest said the game felt slow)
        public const float L1SpeedEnd = 24f;           // fall speed at the bottom (was 15). Still about 2:20 in total without SHIFT
        public const float L1FastFactor = 1.5f;        // fall-speed multiplier while SHIFT is held (about 1:35 if held all the way)
        public const float L1RevealAt = 0.4f;          // where the sky starts to darken and the broken clock appears (0-1)
        public const float L1MoveSpeed = 10.5f;       // WASD speed
        public const float L1HalfWidth = 7f;          // play area half-size
        public const float L1HalfHeight = 4.2f;
        public const float L1WaveGapStart = 42f;      // metres between obstacle waves, start
        public const float L1WaveGapEnd = 19f;        // ...and end

        // ---- Level 2: the run ----
        public const float L2Length = 1690f;          // 2:15 at normal speed, about 1:35 sprinting (longer in metres because the run is faster)
        public const float L2Speed = 12.5f;           // metres per second (was 8.33)
        public const float L2SprintSpeed = 18f;       // while SPACE is held (was 12.5)
        public const float L2StrafeSpeed = 9.5f;
        public const float L2HalfWidth = 2.6f;        // how far the player can move sideways
        public const float JumpHeight = 2.1f;
        public const float JumpTime = 0.78f;
        public const float SlideTime = 0.85f;
        public const float L2ObstacleGapStart = 38f;  // metres between obstacles, start
        public const float L2ObstacleGapEnd = 18f;    // ...and end
        public const float L2SpawnAhead = 92f;        // how far ahead obstacles drop in (keeps the same reaction time at the faster speed)
        public const float CollapseGap = 3.2f;          // how far behind the floor crumbles normally
        public const float CollapseGapStunned = 1.4f; // ...right after a hit
        public const float StunSeconds = 1.1f;
        public const float StunSpeedFactor = 0.8f;
        public const float PressureDecaySeconds = 4f; // how long the floor stays close after a hit
        public const float CaughtPressure = 1.5f;     // a second hit within ~2 s of the first and the floor catches you

        // ---- Clock pieces ----
        public const float PieceAtProgress = 0.5f;    // first piece of each level is awarded here; the second at the end

        // Models exported from Blender face this way in Unity (degrees around Y) so they look at the camera.
        public const float ModelYawTowardCamera = 180f;

        // The art team's rigged run cycle (CharacterRunning.blend): which way it faces, and how fast it plays at normal run speed.
        public const float RunnerYaw = 180f;
        public const float RunnerAnimSpeed = 1.5f;
    }
}
