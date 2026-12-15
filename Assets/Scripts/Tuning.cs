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
        public const float L1Length = 1300f;          // metres fallen during play
        public const float L1SpeedStart = 7f;         // fall speed at the top
        public const float L1SpeedEnd = 14f;          // fall speed at the bottom
        public const float L1FastMultiplier = 1.6f;   // while SPACE is held
        public const float L1MoveSpeed = 9f;          // WASD speed
        public const float L1HalfWidth = 7f;          // play area half-size
        public const float L1HalfHeight = 4.2f;
        public const float L1WaveGapStart = 30f;      // metres between obstacle waves, start
        public const float L1WaveGapEnd = 13f;        // ...and end
        public const float L1OptionalPieceAt = 0.56f; // where the bonus clock piece sits (0-1)

        // ---- Level 2: the run ----
        public const float L2Length = 1500f;          // design doc: 1.5 km
        public const float L2Speed = 10f;             // 150 s at normal speed
        public const float L2SprintSpeed = 15f;       // 100 s holding SPACE
        public const float L2StrafeSpeed = 8f;
        public const float L2HalfWidth = 2.6f;        // how far the player can move sideways
        public const float JumpHeight = 2.1f;
        public const float JumpTime = 0.78f;
        public const float SlideTime = 0.85f;
        public const float L2ObstacleGapStart = 28f;  // metres between obstacles, start
        public const float L2ObstacleGapEnd = 13f;    // ...and end
        public const float L2OptionalPieceAt = 0.6f;
        public const float CollapseGap = 3.2f;          // how far behind the floor crumbles normally
        public const float CollapseGapStunned = 1.4f; // ...right after a hit
        public const float StunSeconds = 1.1f;
        public const float StunSpeedFactor = 0.6f;
        public const float PressureDecaySeconds = 4f; // how long the floor stays close after a hit
        public const float CaughtPressure = 1.5f;     // a second hit within ~2 s of the first and the floor catches you

        // ---- Score ----
        public const int ScorePerHeart = 100;
        public const int ScoreOptionalPiece = 500;
        public const int ScoreLevelClear = 1000;

        // Models exported from Blender face this way in Unity (degrees around Y) so they look at the camera.
        public const float ModelYawTowardCamera = 180f;
    }
}
