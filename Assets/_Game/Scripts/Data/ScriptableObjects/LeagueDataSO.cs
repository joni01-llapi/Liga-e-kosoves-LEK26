using System.Collections.Generic;
using UnityEngine;
using LEK26.DataTypes;

namespace LEK26.Data.ScriptableObjects
{
    /// <summary>
    /// ScriptableObject containing the full Kosovo Super League data.
    /// Includes all clubs, league rules, and season configuration.
    /// </summary>
    [CreateAssetMenu(fileName = "NewLeague", menuName = "LEK26/League Data", order = 3)]
    public class LeagueDataSO : ScriptableObject
    {
        [Header("League Info")]
        public string leagueName = "Kosovo Super League";
        public string shortName = "IPKO Superliga";
        public string country = "Kosovo";
        public int tier = 1;
        public int numberOfClubs = 10;
        public int matchesPerSeason = 36; // double round-robin

        [Header("Clubs")]
        public List<ClubDataSO> clubs = new List<ClubDataSO>();

        [Header("Rules")]
        public int maxSubstitutions = 5;
        public int maxSquadSize = 30;
        public int minimumHomegrownPlayers = 4;
        public int pointsForWin = 3;
        public int pointsForDraw = 1;
        public int pointsForLoss = 0;
        public int relegationSpots = 2;
        public int championsLeagueSpots = 1;
        public int europaLeagueSpots = 1;
        public int conferenceLeagueSpots = 1;

        [Header("Season")]
        public int seasonStartMonth = 8;
        public int seasonEndMonth = 5;
        public int transferWindowWinterStart = 1;
        public int transferWindowWinterEnd = 31;
        public int transferWindowSummerStart = 1;
        public int transferWindowSummerEnd = 31;

        [Header("Financial")]
        public float leaguePrizePool = 10000000f;
        public float championBonus = 2000000f;
        public float tvRevenuePerClub = 500000f;
        public float relegationCompensation = 1000000f;

        /// <summary>
        /// Returns a club by name (case-insensitive).
        /// </summary>
        public ClubDataSO GetClub(string name)
        {
            return clubs.Find(c => c.clubName.ToLower() == name.ToLower());
        }

        /// <summary>
        /// Initializes league with default Kosovo Super League clubs if empty.
        /// </summary>
        public void InitializeKosovoLeague()
        {
            if (clubs.Count > 0) return;

            // All 10 Kosovo Super League clubs
            clubs.Clear();

            // 1. FC Prishtina
            ClubDataSO pristina = CreateClub("FC Prishtina", "PRI", "Prishtina", Color.Blue, Color.White, Color.Black,
                "Fadil Vokrri Stadium", 13800, 75, 72, 70, 73, 9000000f);
            clubs.Add(pristina);

            // 2. KF Drita
            ClubDataSO drita = CreateClub("KF Drita", "DRI", "Gjilan", Color.Blue, Color.White, Color.White,
                "Gjilan City Stadium", 9000, 74, 71, 72, 72, 7000000f);
            clubs.Add(drita);

            // 3. KF Ballkani
            ClubDataSO ballkani = CreateClub("KF Ballkani", "BAL", "Suva Reka", Color.Orange, Color.Black, Color.White,
                "Suva Reka Stadium", 6000, 76, 73, 71, 74, 8000000f);
            clubs.Add(ballkani);

            // 4. KF Gjilani
            ClubDataSO gjilani = CreateClub("KF Gjilani", "GJI", "Gjilan", Color.Red, Color.White, Color.Black,
                "Gjilan City Stadium", 9000, 70, 68, 69, 69, 5000000f);
            clubs.Add(gjilani);

            // 5. KF Malisheva
            ClubDataSO malisheva = CreateClub("KF Malisheva", "MAL", "Malisheva", Color.Green, Color.White, Color.Green,
                "Malisheva Stadium", 5000, 68, 67, 65, 67, 4000000f);
            clubs.Add(malisheva);

            // 6. KF Dukagjini
            ClubDataSO dukagjini = CreateClub("KF Dukagjini", "DUK", "Klinë", Color.Blue, Color.Yellow, Color.White,
                "Klinë Stadium", 4000, 66, 68, 67, 67, 3500000f);
            clubs.Add(dukagjini);

            // 7. KF Llapi
            ClubDataSO llapi = CreateClub("KF Llapi", "LLA", "Podujevë", Color.White, Color.Blue, Color.Blue,
                "Zahir Pajaziti Stadium", 8000, 71, 69, 68, 69, 5500000f);
            clubs.Add(llapi);

            // 8. KF Ferizaj
            ClubDataSO ferizaj = CreateClub("KF Ferizaj", "FER", "Ferizaj", Color.White, Color.Green, Color.Green,
                "Ferizaj Stadium", 7000, 65, 64, 63, 64, 3000000f);
            clubs.Add(ferizaj);

            // 9. KF Trepça'89
            ClubDataSO trepca89 = CreateClub("KF Trepça'89", "T89", "Mitrovicë", Color.Green, Color.Black, Color.White,
                "Adem Jashari Stadium", 15000, 67, 66, 65, 66, 3800000f);
            clubs.Add(trepca89);

            // 10. KF Prishtina e Re
            ClubDataSO pristinaRe = CreateClub("KF Prishtina e Re", "PRE", "Prishtina", Color.Black, Color.White, Color.Gold,
                "Prishtina e Re Stadium", 3500, 62, 60, 58, 60, 2000000f);
            clubs.Add(pristinaRe);

            // Recalculate all ratings
            foreach (var club in clubs)
            {
                club.RecalculateRatings();
            }
        }

        private ClubDataSO CreateClub(string name, string shortName, string city, Color primary, Color secondary, Color accent,
            string stadium, int capacity, int attack, int midfield, int defense, int overall, float budget)
        {
            ClubDataSO club = CreateInstance<ClubDataSO>();
            club.clubName = name;
            club.shortName = shortName;
            club.city = city;
            club.primaryColor = primary;
            club.secondaryColor = secondary;
            club.accentColor = accent;
            club.stadiumName = stadium;
            club.stadiumCapacity = capacity;
            club.averageAttendance = Mathf.RoundToInt(capacity * 0.7f);
            club.attackRating = attack;
            club.midfieldRating = midfield;
            club.defenseRating = defense;
            club.overallRating = overall;
            club.budget = budget;
            club.transferBudget = budget * 0.4f;
            club.wageBudget = budget * 0.3f;
            club.squad = new List<PlayerDataSO>();
            return club;
        }

        /// <summary>
        /// Returns the club standings sorted by points.
        /// </summary>
        public List<ClubDataSO> GetStandings()
        {
            List<ClubDataSO> sorted = new List<ClubDataSO>(clubs);
            sorted.Sort((a, b) => b.overallRating.CompareTo(a.overallRating));
            return sorted;
        }
    }
}
