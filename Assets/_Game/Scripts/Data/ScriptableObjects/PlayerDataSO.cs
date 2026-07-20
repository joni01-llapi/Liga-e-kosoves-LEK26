using UnityEngine;
using LEK26.DataTypes;

namespace LEK26.Data.ScriptableObjects
{
    /// <summary>
    /// ScriptableObject containing all player data for a football player.
    /// Used for squad management, career mode progression, and match simulation.
    /// </summary>
    [CreateAssetMenu(fileName = "NewPlayer", menuName = "LEK26/Player Data", order = 1)]
    public class PlayerDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string playerName = "New Player";
        public int shirtNumber = 1;
        public int age = 22;
        public string nationality = "Kosovo";
        public PlayerPosition position = PlayerPosition.CentralMidfielder;
        public PlayerPosition secondaryPosition = PlayerPosition.CentralMidfielder;

        [Header("Physical Profile")]
        public float height = 1.80f;    // meters
        public float weight = 75f;      // kg
        public int weakFootAbility = 3; // 1-5
        public int skillMoves = 3;      // 1-5

        [Header("Statistics")]
        public PlayerStats stats = PlayerStats.CreateDefault(50);

        [Header("Contract")]
        public int contractYears = 3;
        public float wage = 5000f;      // weekly wage
        public int squadNumber;

        [Header("Morale & Form")]
        [Range(0, 100)] public int morale = 75;
        [Range(0, 100)] public int fitness = 100;
        [Range(0, 100)] public int form = 70;
        public int goalsThisSeason;
        public int assistsThisSeason;
        public int appearances;
        public int yellowCards;
        public int redCards;

        [Header("Development")]
        public int potential = 85;       // max potential rating
        public int experience = 0;       // accumulated XP for growth
        public bool isInjured;
        public int injuryWeeksRemaining;
        public bool isSuspended;
        public int suspensionMatchesRemaining;

        /// <summary>
        /// Returns the player's current overall rating.
        /// </summary>
        public int OverallRating => stats.GetOverallRating(position);

        /// <summary>
        /// Calculates potential based on age and current ability.
        /// </summary>
        public int PotentialRating => Mathf.Max(OverallRating, potential);

        /// <summary>
        /// Creates a deep copy of this player data.
        /// </summary>
        public PlayerDataSO Clone()
        {
            PlayerDataSO clone = CreateInstance<PlayerDataSO>();
            clone.playerName = playerName;
            clone.shirtNumber = shirtNumber;
            clone.age = age;
            clone.nationality = nationality;
            clone.position = position;
            clone.secondaryPosition = secondaryPosition;
            clone.height = height;
            clone.weight = weight;
            clone.weakFootAbility = weakFootAbility;
            clone.skillMoves = skillMoves;
            clone.stats = stats;
            clone.contractYears = contractYears;
            clone.wage = wage;
            clone.squadNumber = squadNumber;
            clone.morale = morale;
            clone.fitness = fitness;
            clone.form = form;
            clone.goalsThisSeason = goalsThisSeason;
            clone.assistsThisSeason = assistsThisSeason;
            clone.appearances = appearances;
            clone.yellowCards = yellowCards;
            clone.redCards = redCards;
            clone.potential = potential;
            clone.experience = experience;
            clone.isInjured = isInjured;
            clone.injuryWeeksRemaining = injuryWeeksRemaining;
            clone.isSuspended = isSuspended;
            clone.suspensionMatchesRemaining = suspensionMatchesRemaining;
            return clone;
        }
    }
}
