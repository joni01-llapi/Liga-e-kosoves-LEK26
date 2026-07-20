using System;
using System.Collections.Generic;
using UnityEngine;
using LEK26.Core;
using LEK26.DataTypes;
using LEK26.Data.ScriptableObjects;

namespace LEK26.Managers
{
    /// <summary>
    /// Manages the complete flow of a football match including state transitions,
    /// timing, scoring, and match events. Operates as a state machine driven by
    /// the MatchState enum and communicates match events via a rich delegate system.
    /// Implements the Singleton pattern for global access within a match scene.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MatchManager : MonoBehaviour
    {
        #region Singleton

        private static MatchManager _instance;
        public static MatchManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = GameObject.Find("[MatchManager]");
                    if (go == null)
                    {
                        go = new GameObject("[MatchManager]");
                        _instance = go.AddComponent<MatchManager>();
                    }
                    else
                    {
                        _instance = go.GetComponent<MatchManager>();
                    }
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            gameObject.name = "[MatchManager]";
        }

        #endregion

        #region State & Properties

        [Header("Match State")]
        [SerializeField] private MatchState _currentState = MatchState.PreMatch;
        public MatchState CurrentState => _currentState;

        [Header("Score")]
        [SerializeField] private int _homeScore;
        [SerializeField] private int _awayScore;
        public int HomeScore => _homeScore;
        public int AwayScore => _awayScore;

        [Header("Timing")]
        [SerializeField] private float _matchTimeSeconds;
        [SerializeField] private int _matchMinute;
        [SerializeField] private int _halfNumber = 1;
        [SerializeField] private float _injuryTimeSeconds;
        [SerializeField] private bool _isPaused;

        public float MatchTimeSeconds => _matchTimeSeconds;
        public int MatchMinute => _matchMinute;
        public int HalfNumber => _halfNumber;
        public bool IsPaused => _isPaused;
        public float InjuryTimeSeconds => _injuryTimeSeconds;

        [Header("Teams")]
        [SerializeField] private ClubDataSO _homeTeam;
        [SerializeField] private ClubDataSO _awayTeam;
        public ClubDataSO HomeTeam => _homeTeam;
        public ClubDataSO AwayTeam => _awayTeam;

        [Header("Configuration")]
        [SerializeField] private MatchConfigSO _config;

        [Header("Match Events Log")]
        [SerializeField] private List<MatchEvent> _matchEvents = new List<MatchEvent>();
        public IReadOnlyList<MatchEvent> MatchEvents => _matchEvents.AsReadOnly();

        // Internal timing
        private float _halfDurationSeconds;
        private float _extraTimeHalfDurationSeconds;
        private float _injuryTimeAccumulator;
        private bool _isGoldenGoal;
        private bool _penaltyShootoutActive;
        private int _penaltyHomeScore;
        private int _penaltyAwayScore;
        private int _penaltyRound;
        private const int MaxPenaltyRounds = 5;

        #endregion

        #region Events

        /// <summary>
        /// Fired when the match state changes. Provides previous and new state.
        /// </summary>
        public static event Action<MatchState, MatchState> OnMatchStateChanged;

        /// <summary>
        /// Fired when a goal is scored. Provides team name, scorer, and minute.
        /// </summary>
        public static event Action<string, string, int> OnGoalScored;

        /// <summary>
        /// Fired when the match reaches its final conclusion (after full time, extra time, or penalties).
        /// Provides the final MatchResult.
        /// </summary>
        public static event Action<MatchResult> OnMatchEnd;

        /// <summary>
        /// Fired when a card is shown. Provides player name, team name, card type, and minute.
        /// </summary>
        public static event Action<string, string, CardType, int> OnCardShown;

        /// <summary>
        /// Fired when a foul is committed.
        /// </summary>
        public static event Action<string, string, FoulType, int> OnFoulCommitted;

        /// <summary>
        /// Fired when the match is paused or resumed.
        /// </summary>
        public static event Action<bool> OnPauseStateChanged;

        /// <summary>
        /// Fired on every match minute tick (for UI updates).
        /// </summary>
        public static event Action<int, int> OnMinuteTick;

        /// <summary>
        /// Fired when half time or full time whistle should be played.
        /// </summary>
        public static event Action<bool> OnHalfTimeWhistle; // true = half time, false = full time

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            _config = ServiceLocator.Get<MatchConfigSO>();
            if (_config == null)
            {
                _config = GameManager.Instance.MatchConfig;
            }

            _halfDurationSeconds = _config != null ? _config.halfDurationMinutes * 60f : 360f;
            _extraTimeHalfDurationSeconds = _config != null ? _config.extraTimeHalfDuration * 60f : 180f;

            ServiceLocator.Register<MatchManager>(this);
        }

        private void Update()
        {
            if (_isPaused) return;
            if (!IsMatchInProgress()) return;

            // Advance match time
            float delta = Time.deltaTime * (_config != null ? _config.timeScale : 1f);
            _matchTimeSeconds += delta;

            // Update match minute
            int newMinute = Mathf.FloorToInt(_matchTimeSeconds / 60f) + 1;
            if (newMinute != _matchMinute)
            {
                _matchMinute = newMinute;
                OnMinuteTick?.Invoke(_matchMinute, _halfNumber);
            }

            // Check for half / match end
            CheckTiming();
        }

        #endregion

        #region Public API

        /// <summary>
        /// Begins a match with the specified home and away clubs.
        /// Resets all match state and transitions to KickOff.
        /// </summary>
        public void StartMatch(ClubDataSO home, ClubDataSO away)
        {
            _homeTeam = home;
            _awayTeam = away;
            _homeScore = 0;
            _awayScore = 0;
            _matchTimeSeconds = 0f;
            _matchMinute = 0;
            _halfNumber = 1;
            _injuryTimeSeconds = 0f;
            _injuryTimeAccumulator = 0f;
            _isPaused = false;
            _isGoldenGoal = false;
            _penaltyShootoutActive = false;
            _penaltyHomeScore = 0;
            _penaltyAwayScore = 0;
            _penaltyRound = 0;
            _matchEvents.Clear();

            TransitionState(MatchState.KickOff);
            Debug.Log($"[MatchManager] Match started: {home.clubName} vs {away.clubName}");
        }

        /// <summary>
        /// Pauses the match timer and gameplay.
        /// </summary>
        public void PauseMatch()
        {
            if (!IsMatchInProgress()) return;
            _isPaused = true;
            OnPauseStateChanged?.Invoke(true);
        }

        /// <summary>
        /// Resumes the match timer and gameplay.
        /// </summary>
        public void ResumeMatch()
        {
            if (!_isPaused) return;
            _isPaused = false;
            OnPauseStateChanged?.Invoke(false);
        }

        /// <summary>
        /// Ends the current half, calculating injury time and transitioning to the appropriate next state.
        /// </summary>
        public void EndHalf()
        {
            switch (_currentState)
            {
                case MatchState.FirstHalf:
                    RecordInjuryTime();
                    TransitionState(MatchState.HalfTime);
                    OnHalfTimeWhistle?.Invoke(true);
                    break;

                case MatchState.SecondHalf:
                    RecordInjuryTime();
                    TransitionState(MatchState.FullTime);
                    OnHalfTimeWhistle?.Invoke(false);
                    break;

                case MatchState.ExtraTimeFirst:
                    TransitionState(MatchState.ExtraTimeHalf);
                    OnHalfTimeWhistle?.Invoke(true);
                    break;

                case MatchState.ExtraTimeSecond:
                    RecordInjuryTime();
                    TransitionState(MatchState.FullTime);
                    OnHalfTimeWhistle?.Invoke(false);
                    break;

                default:
                    Debug.LogWarning($"[MatchManager] EndHalf called in invalid state: {_currentState}");
                    break;
            }
        }

        /// <summary>
        /// Transitions the match into extra time when scores are level after full time.
        /// Only valid if both teams agree and competition rules allow it.
        /// </summary>
        public void StartExtraTime()
        {
            if (_currentState != MatchState.FullTime)
            {
                Debug.LogWarning("[MatchManager] Cannot start extra time: not in FullTime state.");
                return;
            }

            _halfNumber = 3;
            _matchTimeSeconds = 0f;
            _matchMinute = 0;
            _injuryTimeSeconds = 0f;
            _isGoldenGoal = false;
            TransitionState(MatchState.ExtraTimeFirst);
        }

        /// <summary>
        /// Begins the penalty shootout after extra time ends with scores level.
        /// </summary>
        public void StartPenaltyShootout()
        {
            if (_currentState != MatchState.FullTime && _currentState != MatchState.ExtraTimeSecond)
            {
                Debug.LogWarning("[MatchManager] Cannot start penalty shootout: match not at FullTime.");
                return;
            }

            _penaltyShootoutActive = true;
            _penaltyHomeScore = 0;
            _penaltyAwayScore = 0;
            _penaltyRound = 0;
            TransitionState(MatchState.PenaltyShootout);
        }

        /// <summary>
        /// Records a goal scored by the specified team and player at the current match minute.
        /// </summary>
        public void RegisterGoal(string teamName, string scorerName, string assistName, bool isOwnGoal, bool isPenalty)
        {
            bool isHome = teamName == _homeTeam.clubName;

            if (isHome) _homeScore++;
            else _awayScore++;

            GoalEvent goalEvent = new GoalEvent
            {
                scorerName = scorerName,
                assistName = assistName,
                minute = _matchMinute,
                isOwnGoal = isOwnGoal,
                isPenalty = isPenalty,
                teamName = teamName
            };

            MatchEvent matchEvent = new MatchEvent
            {
                eventType = MatchEventType.Goal,
                playerName = scorerName,
                teamName = teamName,
                minute = _matchMinute,
                matchTimeSeconds = _matchTimeSeconds
            };

            _matchEvents.Add(matchEvent);
            OnGoalScored?.Invoke(teamName, scorerName, _matchMinute);

            Debug.Log($"[MatchManager] GOAL! {scorerName} ({teamName}) - Minute {_matchMinute}");
        }

        /// <summary>
        /// Records a card event during the match.
        /// </summary>
        public void RegisterCard(string playerName, string teamName, CardType cardType)
        {
            CardEvent cardEvent = new CardEvent
            {
                playerName = playerName,
                teamName = teamName,
                cardType = cardType,
                minute = _matchMinute
            };

            MatchEvent matchEvent = new MatchEvent
            {
                eventType = cardType == CardType.Red || cardType == CardType.SecondYellow
                    ? MatchEventType.RedCard
                    : MatchEventType.YellowCard,
                playerName = playerName,
                teamName = teamName,
                minute = _matchMinute,
                matchTimeSeconds = _matchTimeSeconds
            };

            _matchEvents.Add(matchEvent);
            OnCardShown?.Invoke(playerName, teamName, cardType, _matchMinute);
        }

        /// <summary>
        /// Records a foul committed during play.
        /// </summary>
        public void RegisterFoul(string playerName, string teamName, FoulType foulType)
        {
            MatchEvent matchEvent = new MatchEvent
            {
                eventType = MatchEventType.Foul,
                playerName = playerName,
                teamName = teamName,
                minute = _matchMinute,
                matchTimeSeconds = _matchTimeSeconds
            };

            _matchEvents.Add(matchEvent);
            OnFoulCommitted?.Invoke(playerName, teamName, foulType, _matchMinute);
        }

        /// <summary>
        /// Records a general match event (shot, save, corner, etc.).
        /// </summary>
        public void RegisterEvent(MatchEventType eventType, string playerName, string teamName, Vector3 position)
        {
            MatchEvent matchEvent = new MatchEvent
            {
                eventType = eventType,
                playerName = playerName,
                teamName = teamName,
                minute = _matchMinute,
                position = position,
                matchTimeSeconds = _matchTimeSeconds
            };

            _matchEvents.Add(matchEvent);
        }

        /// <summary>
        /// Advances the penalty shootout by one kick. Returns true if the shootout has ended.
        /// </summary>
        public bool RegisterPenaltyKick(bool isHome, bool scored)
        {
            if (!_penaltyShootoutActive) return false;

            if (isHome && scored) _penaltyHomeScore++;
            if (!isHome && scored) _penaltyAwayScore++;

            _penaltyRound++;

            // Check if shootout is over
            int homeRemaining = MaxPenaltyRounds - (_penaltyRound + 1) / 2 + (_penaltyRound % 2 == 0 ? 0 : 0);
            int awayRemaining = MaxPenaltyRounds - _penaltyRound / 2;

            // Simplified check: after both have taken 5, or if one cannot catch up
            if (_penaltyRound >= MaxPenaltyRounds * 2)
            {
                // Sudden death rounds
                if (_penaltyRound % 2 == 0 && _penaltyHomeScore != _penaltyAwayScore)
                {
                    EndMatchFromPenalties();
                    return true;
                }
            }
            else
            {
                int shotsHome = (_penaltyRound + 1) / 2;
                int shotsAway = _penaltyRound / 2;

                if (shotsHome >= MaxPenaltyRounds && shotsAway >= MaxPenaltyRounds)
                {
                    if (_penaltyHomeScore != _penaltyAwayScore)
                    {
                        EndMatchFromPenalties();
                        return true;
                    }
                }
                else if (shotsHome >= MaxPenaltyRounds)
                {
                    if (_penaltyHomeScore > _penaltyAwayScore + (MaxPenaltyRounds - shotsAway))
                    {
                        EndMatchFromPenalties();
                        return true;
                    }
                }
                else if (shotsAway >= MaxPenaltyRounds)
                {
                    if (_penaltyAwayScore > _penaltyHomeScore + (MaxPenaltyRounds - shotsHome))
                    {
                        EndMatchFromPenalties();
                        return true;
                    }
                }
            }

            return false;
        }

        #endregion

        #region State Machine

        /// <summary>
        /// Transitions the match to a new state with validation and side effects.
        /// </summary>
        private void TransitionState(MatchState newState)
        {
            MatchState previousState = _currentState;
            _currentState = newState;

            Debug.Log($"[MatchManager] State: {previousState} -> {newState}");
            OnMatchStateChanged?.Invoke(previousState, newState);

            // Handle side effects of state transitions
            switch (newState)
            {
                case MatchState.KickOff:
                    _matchTimeSeconds = 0f;
                    _matchMinute = 0;
                    break;

                case MatchState.FirstHalf:
                    _halfNumber = 1;
                    _matchTimeSeconds = 0f;
                    _matchMinute = 0;
                    break;

                case MatchState.SecondHalf:
                    _halfNumber = 2;
                    break;

                case MatchState.ExtraTimeFirst:
                    _halfNumber = 3;
                    break;

                case MatchState.ExtraTimeSecond:
                    _halfNumber = 4;
                    break;

                case MatchState.FullTime:
                    EvaluateFullTimeResult();
                    break;

                case MatchState.MatchEnd:
                    ConcludeMatch();
                    break;
            }
        }

        /// <summary>
        /// Checks whether the match timer has reached a half or full-time threshold.
        /// </summary>
        private void CheckTiming()
        {
            switch (_currentState)
            {
                case MatchState.FirstHalf:
                    if (_matchTimeSeconds >= _halfDurationSeconds)
                    {
                        EndHalf();
                    }
                    break;

                case MatchState.SecondHalf:
                    float secondHalfElapsed = _matchTimeSeconds - _halfDurationSeconds;
                    if (secondHalfElapsed >= _halfDurationSeconds + _injuryTimeSeconds)
                    {
                        EndHalf();
                    }
                    break;

                case MatchState.ExtraTimeFirst:
                    if (_matchTimeSeconds >= _extraTimeHalfDurationSeconds)
                    {
                        EndHalf();
                    }
                    break;

                case MatchState.ExtraTimeSecond:
                    float etSecondElapsed = _matchTimeSeconds;
                    if (etSecondElapsed >= _extraTimeHalfDurationSeconds + _injuryTimeSeconds)
                    {
                        EndHalf();
                    }
                    break;
            }
        }

        /// <summary>
        /// Records accumulated injury/stoppage time based on events during the half.
        /// </summary>
        private void RecordInjuryTime()
        {
            float baseInjury = _config != null ? _config.injuryTimeBase : 60f;
            // Calculate from events: each substitution ~30s, each goal ~45s, each card ~20s, each injury ~60s
            int halfStartEventIndex = _matchEvents.Count;
            // Simple calculation: base + events * small multiplier
            _injuryTimeSeconds = Mathf.Min(baseInjury / 60f, 5f);
            _injuryTimeAccumulator = _injuryTimeSeconds;
        }

        /// <summary>
        /// Called when full time is reached. Decides whether to end match or go to extra time / penalties.
        /// </summary>
        private void EvaluateFullTimeResult()
        {
            // If scores are level and we haven't done extra time yet, signal for extra time decision
            if (_homeScore == _awayScore)
            {
                // Competition rules would decide here; for now we let external code call StartExtraTime or StartPenaltyShootout
                Debug.Log("[MatchManager] Full time: Scores level. Awaiting extra time / penalty decision.");
            }
            else
            {
                EndMatchComplete();
            }
        }

        /// <summary>
        /// Ends the match and builds the final MatchResult.
        /// </summary>
        private void EndMatchComplete()
        {
            TransitionState(MatchState.MatchEnd);
        }

        /// <summary>
        /// Ends the match after a penalty shootout decision.
        /// </summary>
        private void EndMatchFromPenalties()
        {
            _penaltyShootoutActive = false;
            TransitionState(MatchState.MatchEnd);
        }

        /// <summary>
        /// Concludes the match, builds the result, and fires the OnMatchEnd event.
        /// </summary>
        private void ConcludeMatch()
        {
            MatchResult result = BuildMatchResult();
            OnMatchEnd?.Invoke(result);
            Debug.Log($"[MatchManager] Match concluded: {_homeTeam.clubName} {_homeScore} - {_awayScore} {_awayTeam.clubName}");
        }

        /// <summary>
        /// Builds a complete MatchResult from all recorded events and final state.
        /// </summary>
        private MatchResult BuildMatchResult()
        {
            MatchResult result = new MatchResult
            {
                homeTeamName = _homeTeam != null ? _homeTeam.clubName : "Home",
                awayTeamName = _awayTeam != null ? _awayTeam.clubName : "Away",
                homeGoals = _homeScore,
                awayGoals = _awayScore,
                finalState = _currentState,
                attendance = _homeTeam != null ? _homeTeam.averageAttendance : 0,
                goals = new List<GoalEvent>(),
                cards = new List<CardEvent>(),
                substitutions = new List<SubstitutionEvent>()
            };

            // Populate from match events log
            foreach (var evt in _matchEvents)
            {
                if (evt.eventType == MatchEventType.Goal)
                {
                    result.goals.Add(new GoalEvent
                    {
                        scorerName = evt.playerName,
                        teamName = evt.teamName,
                        minute = evt.minute,
                        isOwnGoal = false,
                        isPenalty = false
                    });
                }
            }

            return result;
        }

        /// <summary>
        /// Returns true if the match is currently in a playing state (not paused, not in menus).
        /// </summary>
        private bool IsMatchInProgress()
        {
            return _currentState == MatchState.FirstHalf
                || _currentState == MatchState.SecondHalf
                || _currentState == MatchState.ExtraTimeFirst
                || _currentState == MatchState.ExtraTimeSecond
                || _currentState == MatchState.PenaltyShootout
                || _currentState == MatchState.KickOff;
        }

        #endregion

        #region Utility

        /// <summary>
        /// Converts match time in seconds to a formatted MM:SS string.
        /// </summary>
        public string GetFormattedTime()
        {
            int totalSeconds = Mathf.FloorToInt(_matchTimeSeconds);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes:00}:{seconds:00}";
        }

        /// <summary>
        /// Gets the display minute for HUD (clamped to 45/90/105/120 with injury time display).
        /// </summary>
        public string GetDisplayMinute()
        {
            string baseMinute = _matchMinute.ToString();
            if (_injuryTimeSeconds > 0f)
            {
                int addedMinutes = Mathf.CeilToInt(_injuryTimeSeconds / 60f);
                baseMinute = $"{_matchMinute}+{addedMinutes}";
            }
            return baseMinute;
        }

        /// <summary>
        /// Returns the current scoreline as a formatted string.
        /// </summary>
        public string GetScoreline()
        {
            string homeName = _homeTeam != null ? _homeTeam.shortName : "HOM";
            string awayName = _awayTeam != null ? _awayTeam.shortName : "AWY";
            return $"{homeName} {_homeScore} - {_awayScore} {awayName}";
        }

        #endregion
    }
}
