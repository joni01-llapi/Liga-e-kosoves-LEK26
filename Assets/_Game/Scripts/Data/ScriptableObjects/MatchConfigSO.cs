using UnityEngine;
using LEK26.DataTypes;

namespace LEK26.Data.ScriptableObjects
{
    /// <summary>
    /// Match configuration settings controlling gameplay parameters, timing, and difficulty.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchConfig", menuName = "LEK26/Match Config", order = 10)]
    public class MatchConfigSO : ScriptableObject
    {
        [Header("Match Timing")]
        public int halfDurationMinutes = 6;         // Real-time minutes per half (6 = ~6 min halves)
        public int injuryTimeBase = 60;             // Base injury time in seconds
        public int extraTimeHalfDuration = 3;       // Extra time half duration
        public float timeScale = 1f;                // Game speed multiplier

        [Header("Difficulty")]
        [Range(1, 5)] public int difficultyLevel = 2; // 1=Easy, 2=Normal, 3=Hard, 4=Expert, 5=Legendary
        public float aiErrorMultiplier = 1f;         // Lower = more AI errors
        public float playerShotAccuracyModifier = 0f;
        public float aiShotAccuracyModifier = 0f;
        public float playerPassAccuracyModifier = 0f;
        public float aiPassAccuracyModifier = 0f;
        public float goalkeeperAbilityMultiplier = 1f;

        [Header("Physics")]
        public float ballFriction = 0.985f;
        public float ballBounceFactor = 0.7f;
        public float passSpeed = 25f;
        public float shotPowerMultiplier = 1.2f;
        public float lobPassFactor = 1.5f;
        public float throughBallSpeedMultiplier = 1.3f;
        public float headerPower = 15f;

        [Header("Player Movement")]
        public float walkSpeed = 4f;
        public float jogSpeed = 7f;
        public float sprintSpeed = 12f;
        public float acceleration = 8f;
        public float deceleration = 12f;
        public float rotationSpeed = 10f;
        public float sprintStaminaDrain = 0.5f;     // Per second
        public float staminaRecoveryRate = 0.3f;    // Per second when not sprinting

        [Header("AI Behavior")]
        public float teammateRunDistance = 15f;
        public float defensiveLineDepth = 30f;
        public float pressingRange = 10f;
        public float markingRange = 5f;
        public float goalkeeperAggression = 0.5f;

        [Header("Foul & Discipline")]
        public float slideTackleFoulChance = 0.3f;
        public float standingTackleFoulChance = 0.1f;
        public float yellowCardThreshold = 0.6f;
        public float redCardThreshold = 0.9f;
        public int foulsForSuspension = 5;

        [Header("Offside")]
        public bool enableOffside = true;
        public float offsideTolerance = 0.3f;       // Meters tolerance

        [Header("VAR")]
        public bool enableVAR = true;
        public float varReviewTime = 3f;             // Seconds for VAR check

        [Header("Weather")]
        public bool enableWeatherEffects = true;
        public float rainBallFrictionMultiplier = 1.1f;
        public float rainPassSpeedMultiplier = 0.9f;
        public float rainPlayerSpeedMultiplier = 0.95f;

        [Header("Camera")]
        public float broadcastCameraHeight = 15f;
        public float broadcastCameraDistance = 25f;
        public float dynamicFollowSmoothTime = 0.3f;
        public float replayCameraOrbitSpeed = 30f;

        /// <summary>
        /// Applies difficulty modifiers to stats.
        /// </summary>
        public void ApplyDifficultyModifiers(ref PlayerStats stats, bool isPlayerTeam)
        {
            float modifier = isPlayerTeam ? GetPlayerDifficultyModifier() : GetAIDifficultyModifier();

            stats.pace = Mathf.RoundToInt(stats.pace * modifier);
            stats.shooting = Mathf.RoundToInt(stats.shooting * modifier);
            stats.passing = Mathf.RoundToInt(stats.passing * modifier);
            stats.defending = Mathf.RoundToInt(stats.defending * modifier);
            stats.dribbling = Mathf.RoundToInt(stats.dribbling * modifier);
            stats.stamina = Mathf.RoundToInt(stats.stamina * modifier);
        }

        private float GetPlayerDifficultyModifier()
        {
            return difficultyLevel switch
            {
                1 => 1.15f,  // Easy: player buff
                2 => 1.0f,   // Normal
                3 => 0.95f,  // Hard: slight debuff
                4 => 0.90f,  // Expert
                5 => 0.85f,  // Legendary
                _ => 1.0f
            };
        }

        private float GetAIDifficultyModifier()
        {
            return difficultyLevel switch
            {
                1 => 0.85f,
                2 => 1.0f,
                3 => 1.10f,
                4 => 1.20f,
                5 => 1.30f,
                _ => 1.0f
            };
        }
    }
}
