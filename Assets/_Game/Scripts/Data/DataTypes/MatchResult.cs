using System;
using System.Collections.Generic;
using UnityEngine;

namespace LEK26.DataTypes
{
    /// <summary>
    /// Represents a match result with all relevant statistics and events.
    /// </summary>
    [Serializable]
    public class MatchResult
    {
        public string homeTeamName;
        public string awayTeamName;
        public int homeGoals;
        public int awayGoals;
        public List<GoalEvent> goals = new List<GoalEvent>();
        public List<CardEvent> cards = new List<CardEvent>();
        public List<SubstitutionEvent> substitutions = new List<SubstitutionEvent>();
        public MatchStats homeStats = new MatchStats();
        public MatchStats awayStats = new MatchStats();
        public float possession;
        public int totalShots;
        public int shotsOnTarget;
        public MatchState finalState;
        public string manOfTheMatch;
        public int attendance;
        public WeatherType weather;
        public MatchTimeOfDay timeOfDay;
    }

    [Serializable]
    public class GoalEvent
    {
        public string scorerName;
        public string assistName;
        public int minute;
        public bool isOwnGoal;
        public bool isPenalty;
        public string teamName;
    }

    [Serializable]
    public class CardEvent
    {
        public string playerName;
        public string teamName;
        public CardType cardType;
        public int minute;
    }

    [Serializable]
    public class SubstitutionEvent
    {
        public string playerOff;
        public string playerOn;
        public string teamName;
        public int minute;
    }

    [Serializable]
    public class MatchStats
    {
        public int goals;
        public int shots;
        public int shotsOnTarget;
        public int possession; // percentage
        public int passAccuracy; // percentage
        public int tackles;
        public int fouls;
        public int yellowCards;
        public int redCards;
        public int corners;
        public int offsides;
        public int saves;
        public int passes;
    }

    [Serializable]
    public class LeagueStanding
    {
        public string teamName;
        public int played;
        public int won;
        public int drawn;
        public int lost;
        public int goalsFor;
        public int goalsAgainst;
        public int goalDifference;
        public int points;
        public int form; // recent form score
        public List<MatchResult> recentMatches = new List<MatchResult>();

        public void Calculate()
        {
            goalDifference = goalsFor - goalsAgainst;
            points = (won * 3) + drawn;
        }
    }

    [Serializable]
    public struct CareerSaveData
    {
        public string managerName;
        public string clubName;
        public int currentSeason;
        public int currentMatchWeek;
        public float budget;
        public float boardConfidence;
        public float fanHappiness;
        public bool isNewGame;
        public DateTime lastSaved;
    }

    [Serializable]
    public struct MatchEvent
    {
        public MatchEventType eventType;
        public string playerName;
        public string teamName;
        public int minute;
        public Vector3 position;
        public float matchTimeSeconds;
    }
}
