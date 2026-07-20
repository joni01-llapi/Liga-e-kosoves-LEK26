using System;
using UnityEngine;

namespace LEK26.DataTypes
{
    /// <summary>
    /// Core player statistics used for match simulation and career progression.
    /// Each stat ranges from 0-100 and influences gameplay behavior.
    /// </summary>
    [Serializable]
    public struct PlayerStats
    {
        [Header("Physical")]
        [Range(0, 100)] public int pace;
        [Range(0, 100)] public int stamina;
        [Range(0, 100)] public int strength;
        [Range(0, 100)] public int jumping;

        [Header("Technical")]
        [Range(0, 100)] public int shooting;
        [Range(0, 100)] public int passing;
        [Range(0, 100)] public int dribbling;
        [Range(0, 100)] public int ballControl;

        [Header("Defense")]
        [Range(0, 100)] public int defending;
        [Range(0, 100)] public int heading;
        [Range(0, 100)] public int marking;
        [Range(0, 100)] public int slidingTackle;

        [Header("Goalkeeping")]
        [Range(0, 100)] public int diving;
        [Range(0, 100)] public int handling;
        [Range(0, 100)] public int kicking;
        [Range(0, 100)] public int reflexes;
        [Range(0, 100)] public int positioning;
        [Range(0, 100)] public int crossClaiming;

        [Header("Mental")]
        [Range(0, 100)] public int composure;
        [Range(0, 100)] public int aggression;
        [Range(0, 100)] public int vision;
        [Range(0, 100)] public int decisionMaking;

        public int GetOverallRating(PlayerPosition position)
        {
            return position switch
            {
                PlayerPosition.Goalkeeper => Mathf.RoundToInt((diving + handling + kicking + reflexes + positioning + crossClaiming) / 6f),
                PlayerPosition.CenterBack or PlayerPosition.RightBack or PlayerPosition.LeftBack =>
                    Mathf.RoundToInt((defending + marking + heading + slidingTackle + strength + stamina) / 6f),
                PlayerPosition.DefensiveMidfielder or PlayerPosition.CentralMidfielder =>
                    Mathf.RoundToInt((passing + stamina + vision + ballControl + dribbling + defending) / 6f),
                PlayerPosition.AttackingMidfielder or PlayerPosition.RightMidfielder or PlayerPosition.LeftMidfielder =>
                    Mathf.RoundToInt((dribbling + passing + vision + shooting + pace + ballControl) / 6f),
                PlayerPosition.Striker or PlayerPosition.CenterForward =>
                    Mathf.RoundToInt((shooting + pace + dribbling + heading + strength + composure) / 6f),
                _ => Mathf.RoundToInt((shooting + passing + dribbling + pace + stamina + strength) / 6f)
            };
        }

        public static PlayerStats CreateDefault(int baseValue = 50)
        {
            PlayerStats stats = new PlayerStats();
            stats.pace = baseValue; stats.stamina = baseValue; stats.strength = baseValue;
            stats.jumping = baseValue; stats.shooting = baseValue; stats.passing = baseValue;
            stats.dribbling = baseValue; stats.ballControl = baseValue; stats.defending = baseValue;
            stats.heading = baseValue; stats.marking = baseValue; stats.slidingTackle = baseValue;
            stats.diving = baseValue; stats.handling = baseValue; stats.kicking = baseValue;
            stats.reflexes = baseValue; stats.positioning = baseValue; stats.crossClaiming = baseValue;
            stats.composure = baseValue; stats.aggression = baseValue; stats.vision = baseValue;
            stats.decisionMaking = baseValue;
            return stats;
        }
    }

    [Serializable]
    public enum PlayerPosition
    {
        Goalkeeper, RightBack, LeftBack, CenterBack,
        DefensiveMidfielder, CentralMidfielder, AttackingMidfielder,
        RightMidfielder, LeftMidfielder, Striker, CenterForward
    }

    [Serializable]
    public enum SkillMove { None, StepOver, Roulette, FakeShot, Rainbow, BallRoll, BodyFeint, HeelFlick, Rabona, Elastic }

    [Serializable]
    public enum WeatherType { Clear, Cloudy, Rain, HeavyRain, Storm, Snow }

    [Serializable]
    public enum MatchTimeOfDay { Day, Evening, Night }

    [Serializable]
    public enum MatchState { PreMatch, KickOff, FirstHalf, HalfTime, SecondHalf, FullTime, ExtraTimeFirst, ExtraTimeHalf, ExtraTimeSecond, PenaltyShootout, MatchEnd }

    [Serializable]
    public enum FoulType { None, SlidingTackle, Push, Trip, Handball, Offside, DangerousPlay }

    [Serializable]
    public enum CardType { None, Yellow, Red, SecondYellow }

    [Serializable]
    public enum MatchEventType { Shot, Goal, Save, Corner, FreeKick, ThrowIn, GoalKick, Foul, YellowCard, RedCard, Substitution, Injury, Offside, PenaltyKick, HalfTime, FullTime }
}
