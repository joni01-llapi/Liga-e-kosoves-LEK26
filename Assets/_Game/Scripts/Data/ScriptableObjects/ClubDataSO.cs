using System.Collections.Generic;
using UnityEngine;
using LEK26.DataTypes;

namespace LEK26.Data.ScriptableObjects
{
    /// <summary>
    /// ScriptableObject containing all club data for a Kosovo Super League club.
    /// Manages squad, club identity, colors, stadium, and ratings.
    /// </summary>
    [CreateAssetMenu(fileName = "NewClub", menuName = "LEK26/Club Data", order = 2)]
    public class ClubDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string clubName = "New Club";
        public string shortName = "NCL";
        public string city = "Prishtina";

        [Header("Visuals")]
        public Color primaryColor = Color.red;
        public Color secondaryColor = Color.white;
        public Color accentColor = Color.black;
        public Texture clubLogo;
        public Texture clubBadge;

        [Header("Stadium")]
        public string stadiumName = "Stadiumi";
        public int stadiumCapacity = 15000;
        public int averageAttendance = 8000;

        [Header("Squad")]
        public List<PlayerDataSO> squad = new List<PlayerDataSO>();
        public List<PlayerDataSO> youthAcademy = new List<PlayerDataSO>();
        public List<PlayerDataSO> reserveTeam = new List<PlayerDataSO>();

        [Header("Starting XI (indices into squad list)")]
        public int[] startingXIIndices = new int[11];
        public int[] benchIndices = new int[7];

        [Header("Formation")]
        public Formation formation = Formation.Custom433;

        [Header("Club Ratings")]
        [Range(0, 100)] public int attackRating = 70;
        [Range(0, 100)] public int midfieldRating = 70;
        [Range(0, 100)] public int defenseRating = 70;
        [Range(0, 100)] public int overallRating = 70;

        [Header("Finances")]
        public float budget = 5000000f;
        public float wageBudget = 500000f;
        public float transferBudget = 2000000f;
        public int sponsorshipLevel = 1; // 1-5

        [Header("AI Profile")]
        [Range(0, 100)] public int aggression = 50;
        [Range(0, 100)] public int possessionStyle = 50;  // 0=direct, 100=possession
        [Range(0, 100)] public int pressingIntensity = 50;
        public bool prefersCounterAttack;

        /// <summary>
        /// Gets the starting XI players.
        /// </summary>
        public List<PlayerDataSO> GetStartingXI()
        {
            List<PlayerDataSO> xi = new List<PlayerDataSO>();
            foreach (int idx in startingXIIndices)
            {
                if (idx >= 0 && idx < squad.Count)
                    xi.Add(squad[idx]);
            }
            return xi;
        }

        /// <summary>
        /// Gets the bench players.
        /// </summary>
        public List<PlayerDataSO> GetBench()
        {
            List<PlayerDataSO> bench = new List<PlayerDataSO>();
            foreach (int idx in benchIndices)
            {
                if (idx >= 0 && idx < squad.Count)
                    bench.Add(squad[idx]);
            }
            return bench;
        }

        /// <summary>
        /// Recalculates club ratings based on squad average.
        /// </summary>
        public void RecalculateRatings()
        {
            if (squad.Count == 0) return;

            int totalAttack = 0, totalMidfield = 0, totalDefense = 0, totalOverall = 0;
            int attackCount = 0, midfieldCount = 0, defenseCount = 0;

            foreach (var player in squad)
            {
                int ovr = player.OverallRating;
                totalOverall += ovr;

                switch (player.position)
                {
                    case PlayerPosition.Striker:
                    case PlayerPosition.CenterForward:
                    case PlayerPosition.AttackingMidfielder:
                    case PlayerPosition.LeftMidfielder:
                    case PlayerPosition.RightMidfielder:
                        totalAttack += ovr; attackCount++; break;
                    case PlayerPosition.CentralMidfielder:
                    case PlayerPosition.DefensiveMidfielder:
                        totalMidfield += ovr; midfieldCount++; break;
                    case PlayerPosition.Goalkeeper:
                    case PlayerPosition.CenterBack:
                    case PlayerPosition.RightBack:
                    case PlayerPosition.LeftBack:
                        totalDefense += ovr; defenseCount++; break;
                }
            }

            attackRating = attackCount > 0 ? totalAttack / attackCount : 50;
            midfieldRating = midfieldCount > 0 ? totalMidfield / midfieldCount : 50;
            defenseRating = defenseCount > 0 ? totalDefense / defenseCount : 50;
            overallRating = totalOverall / squad.Count;
        }
    }

    /// <summary>
    /// Supported formations with player positioning.
    /// </summary>
    public enum Formation
    {
        Custom442,  // 4-4-2
        Custom433,  // 4-3-3
        Custom4231, // 4-2-3-1
        Custom352,  // 3-5-2
        Custom343,  // 3-4-3
        Custom451,  // 4-5-1
        Custom532,  // 5-3-2
        Custom4141, // 4-1-4-1
        Custom41212,// 4-1-2-1-2
        Custom5212  // 5-2-1-2
    }
}
