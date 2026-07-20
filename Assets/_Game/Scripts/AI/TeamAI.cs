using System;
using System.Collections.Generic;
using UnityEngine;
using LEK26.Core;
using LEK26.DataTypes;
using LEK26.Data.ScriptableObjects;
using LEK26.Gameplay;
using LEK26.Managers;

namespace LEK26.AI
{
    /// <summary>
    /// Controls team-level AI behavior including formation positioning, tactical phases,
    /// player movement coordination, marking assignments, and set-play execution.
    /// Manages all AI-controlled players on one team during a match.
    /// </summary>
    public class TeamAI : MonoBehaviour
    {
        #region Enums

        /// <summary>
        /// Tactical mode defining the team's general approach.
        /// </summary>
        public enum TacticalMode
        {
            Defend,
            Balanced,
            Attack
        }

        /// <summary>
        /// Defensive strategy for the team.
        /// </summary>
        public enum DefensiveStrategy
        {
            DeepDefense,
            Standard,
            HighPress,
            Gegenpress
        }

        /// <summary>
        /// Attacking strategy for the team.
        /// </summary>
        public enum AttackingStrategy
        {
            Possession,
            Balanced,
            Direct,
            CounterAttack,
            LongBall
        }

        #endregion

        #region Properties

        [Header("Team Identity")]
        [SerializeField] private ClubDataSO _clubData;
        [SerializeField] private bool _isHomeTeam;

        [Header("Formation")]
        [SerializeField] private Formation _currentFormation = Formation.Custom433;
        [SerializeField] private FormationDataSO _formationData;

        [Header("Tactics")]
        [SerializeField] private TacticalMode _tacticalMode = TacticalMode.Balanced;
        [SerializeField] private DefensiveStrategy _defensiveStrategy = DefensiveStrategy.Standard;
        [SerializeField] private AttackingStrategy _attackingStrategy = AttackingStrategy.Balanced;
        [Range(0f, 1f)] [SerializeField] private float _defensiveLineHeight = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float _width = 0.5f;

        [Header("AI Behaviour")]
        [SerializeField] private float _teammateRunDistance = 15f;
        [SerializeField] private float _defensiveLineDepth = 30f;
        [SerializeField] private float _pressingRange = 10f;
        [SerializeField] private float _markingRange = 5f;
        [SerializeField] private float _supportRange = 12f;
        [SerializeField] private bool _enableAutoOffsideTrap;
        [SerializeField] private float _offsideTrapThreshold = 0.6f;

        [Header("Set Pieces")]
        [SerializeField] private float _cornerKickMinX = -0.3f;
        [SerializeField] private float _cornerKickMaxX = 0.3f;
        [SerializeField] private float _freeKickDistance = 22f;

        // Internal state
        private List<PlayerController> _players = new List<PlayerController>();
        private List<PlayerAI> _playerAIs = new List<PlayerAI>();
        private List<PlayerDataSO> _squadData = new List<PlayerDataSO>();
        private TeamAI _opposingTeamAI;
        private Vector3 _attackDirection;
        private Vector3 _defendDirection;
        private float _pitchHalfLength = 52.5f;
        private float _pitchHalfWidth = 34f;
        private bool _isInPossession;
        private PlayerController _possessionHolder;
        private PlayerController _primaryAttacker;
        private Dictionary<PlayerController, PlayerController> _markingAssignments = new Dictionary<PlayerController, PlayerController>();
        private MatchConfigSO _config;
        private MatchManager _matchManager;
        private BallController _ball;

        /// <summary>
        /// The club data this AI is controlling.
        /// </summary>
        public ClubDataSO ClubData => _clubData;

        /// <summary>
        /// Whether this is the home team.
        /// </summary>
        public bool IsHomeTeam => _isHomeTeam;

        /// <summary>
        /// Current tactical mode.
        /// </summary>
        public TacticalMode CurrentTacticalMode => _tacticalMode;

        /// <summary>
        /// Current formation.
        /// </summary>
        public Formation CurrentFormation => _currentFormation;

        /// <summary>
        /// List of AI players managed by this team.
        /// </summary>
        public IReadOnlyList<PlayerAI> PlayerAIs => _playerAIs.AsReadOnly();

        /// <summary>
        /// Whether the team currently has possession of the ball.
        /// </summary>
        public bool IsInPossession => _isInPossession;

        /// <summary>
        /// Attack direction (toward opponent's goal).
        /// </summary>
        public Vector3 AttackDirection => _attackDirection;

        /// <summary>
        /// Defend direction (toward own goal).
        /// </summary>
        public Vector3 DefendDirection => _defendDirection;

        /// <summary>
        /// Reference to the opposing team AI.
        /// </summary>
        public TeamAI OpposingTeamAI
        {
            get => _opposingTeamAI;
            set => _opposingTeamAI = value;
        }

        #endregion

        #region Events

        /// <summary>
        /// Fired when the team changes tactical mode.
        /// </summary>
        public static event Action<TeamAI, TacticalMode> OnTacticalModeChanged;

        /// <summary>
        /// Fired when the team changes formation.
        /// </summary>
        public static event Action<TeamAI, Formation> OnFormationChanged;

        /// <summary>
        /// Fired when the team gains or loses possession.
        /// </summary>
        public static event Action<TeamAI, bool> OnPossessionChanged;

        /// <summary>
        /// Fired when a set play is being executed.
        /// </summary>
        public static event Action<TeamAI, SetPieceType> OnSetPlayInitiated;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _matchManager = MatchManager.Instance;
            _config = ServiceLocator.Get<MatchConfigSO>();
            if (_config == null && GameManager.Instance != null)
                _config = GameManager.Instance.MatchConfig;

            // Apply config values
            if (_config != null)
            {
                _teammateRunDistance = _config.teammateRunDistance;
                _defensiveLineDepth = _config.defensiveLineDepth;
                _pressingRange = _config.pressingRange;
                _markingRange = _config.markingRange;
            }
        }

        private void Start()
        {
            _ball = FindObjectOfType<BallController>();
            InitializeFromClubData();
        }

        private void Update()
        {
            if (_matchManager != null && _matchManager.IsPaused) return;

            UpdatePossessionStatus();
            UpdateTacticalMode();
            UpdatePositions();
        }

        private void FixedUpdate()
        {
            if (_matchManager != null && _matchManager.IsPaused) return;

            CoordinateMovement();
        }

        #endregion

        #region Initialization

        /// <summary>
        /// Initialises the team AI from the club data: loads squad, sets formation,
        /// creates PlayerAI components for each player, and sets initial positions.
        /// </summary>
        public void InitializeFromClubData()
        {
            if (_clubData == null) return;

            _currentFormation = _clubData.formation;
            _squadData = _clubData.GetStartingXI();

            // Load formation data
            _formationData = FormationDataSO.GetFormation(_currentFormation);

            // Set attack direction based on team side
            _attackDirection = _isHomeTeam ? Vector3.forward : Vector3.back;
            _defendDirection = _isHomeTeam ? Vector3.back : Vector3.forward;

            // Gather existing PlayerControllers and attach PlayerAI components
            PlayerController[] allPlayers = FindObjectsOfType<PlayerController>();
            foreach (var player in allPlayers)
            {
                if (player.CompareTag(_isHomeTeam ? "HomeTeam" : "AwayTeam"))
                {
                    _players.Add(player);
                    PlayerAI playerAI = player.GetComponent<PlayerAI>();
                    if (playerAI == null)
                        playerAI = player.gameObject.AddComponent<PlayerAI>();
                    playerAI.Initialize(player, this);
                    _playerAIs.Add(playerAI);
                }
            }

            // Apply initial formation positions
            ApplyFormationPositions();

            Debug.Log($"[TeamAI] Initialized {(_isHomeTeam ? "Home" : "Away")} team: {_clubData.clubName}, Formation: {_currentFormation}, Players: {_players.Count}");
        }

        /// <summary>
        /// Registers a player reference directly (useful when players are spawned at runtime).
        /// </summary>
        public void RegisterPlayer(PlayerController player, PlayerAI playerAI)
        {
            if (player == null || playerAI == null) return;
            if (!_players.Contains(player))
            {
                _players.Add(player);
                _playerAIs.Add(playerAI);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Sets the team's formation and repositions all players accordingly.
        /// </summary>
        /// <param name="formation">The formation to switch to.</param>
        public void SetFormation(Formation formation)
        {
            if (_currentFormation == formation) return;

            Formation previous = _currentFormation;
            _currentFormation = formation;
            _formationData = FormationDataSO.GetFormation(formation);

            ApplyFormationPositions();
            OnFormationChanged?.Invoke(this, formation);

            Debug.Log($"[TeamAI] Formation changed: {previous} -> {formation}");
        }

        /// <summary>
        /// Sets the tactical mode (attack/defend/balanced) and updates all player behaviours.
        /// </summary>
        /// <param name="mode">The tactical mode to adopt.</param>
        public void SetTacticalMode(TacticalMode mode)
        {
            if (_tacticalMode == mode) return;

            TacticalMode previous = _tacticalMode;
            _tacticalMode = mode;
            OnTacticalModeChanged?.Invoke(this, mode);

            // Notify all PlayerAI components of tactical change
            foreach (var playerAI in _playerAIs)
            {
                playerAI.OnTacticalModeChanged(mode);
            }

            Debug.Log($"[TeamAI] Tactical mode changed: {previous} -> {mode}");
        }

        /// <summary>
        /// Updates all player positions based on formation, tactical mode, and ball position.
        /// Called every frame to maintain shape while the match is active.
        /// </summary>
        public void UpdatePositions()
        {
            if (_formationData == null || _players.Count == 0) return;

            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;

            // Calculate base positions from formation with tactical offsets
            for (int i = 0; i < _playerAIs.Count && i < _players.Count; i++)
            {
                PlayerAI playerAI = _playerAIs[i];
                PlayerController player = _players[i];

                Vector3 targetPosition = CalculateTargetPosition(playerAI, ballPos);
                playerAI.SetTargetPosition(targetPosition);
            }
        }

        /// <summary>
        /// Assigns marking responsibilities for defensive players against opposing attackers.
        /// Updates based on proximity, danger level, and tactical mode.
        /// </summary>
        public void AssignMarking()
        {
            if (_opposingTeamAI == null || _tacticalMode == TacticalMode.Attack) return;

            _markingAssignments.Clear();

            // Get opposing attackers
            List<PlayerAI> opponents = new List<PlayerAI>(_opposingTeamAI._playerAIs);
            opponents.Sort((a, b) => b.GetThreatLevel().CompareTo(a.GetThreatLevel()));

            // Get our defenders
            List<PlayerAI> defenders = new List<PlayerAI>();
            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition pos = playerAI.PlayerPosition;
                if (pos == PlayerPosition.CenterBack || pos == PlayerPosition.RightBack ||
                    pos == PlayerPosition.LeftBack || pos == PlayerPosition.DefensiveMidfielder)
                {
                    defenders.Add(playerAI);
                }
            }

            // Assign marking: each defender marks the nearest dangerous attacker
            foreach (var defender in defenders)
            {
                PlayerAI bestTarget = null;
                float bestDist = float.MaxValue;

                foreach (var attacker in opponents)
                {
                    if (_markingAssignments.ContainsValue(attacker.Player))
                        continue; // Already marked

                    float dist = Vector3.Distance(defender.Player.transform.position, attacker.Player.transform.position);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestTarget = attacker;
                    }
                }

                if (bestTarget != null)
                {
                    _markingAssignments[defender.Player] = bestTarget.Player;
                    defender.SetMarkedOpponent(bestTarget.Player);
                }
            }
        }

        /// <summary>
        /// Executes a set play (free kick, corner, throw-in, goal kick, penalty).
        /// Positions players appropriately and initiates the kick.
        /// </summary>
        /// <param name="setPieceType">The type of set piece to execute.</param>
        public void ExecuteSetPlay(SetPieceType setPieceType)
        {
            OnSetPlayInitiated?.Invoke(this, setPieceType);

            switch (setPieceType)
            {
                case SetPieceType.FreeKick:
                    PositionForFreeKick();
                    break;
                case SetPieceType.CornerKick:
                    PositionForCorner();
                    break;
                case SetPieceType.ThrowIn:
                    PositionForThrowIn();
                    break;
                case SetPieceType.GoalKick:
                    PositionForGoalKick();
                    break;
                case SetPieceType.PenaltyKick:
                    PositionForPenalty();
                    break;
            }
        }

        /// <summary>
        /// Sets the defensive strategy for the team.
        /// </summary>
        public void SetDefensiveStrategy(DefensiveStrategy strategy)
        {
            _defensiveStrategy = strategy;
        }

        /// <summary>
        /// Sets the attacking strategy for the team.
        /// </summary>
        public void SetAttackingStrategy(AttackingStrategy strategy)
        {
            _attackingStrategy = strategy;
        }

        /// <summary>
        /// Gets a reference to the ball controller in the scene.
        /// </summary>
        public BallController GetBall()
        {
            return _ball;
        }

        /// <summary>
        /// Finds the best passing target for a player with the ball.
        /// </summary>
        /// <param name="passer">The player making the pass.</param>
        /// <param name="maxDistance">Maximum pass distance.</param>
        /// <returns>The target PlayerController to pass to, or null.</returns>
        public PlayerAI FindBestPassTarget(PlayerController passer, float maxDistance = 40f)
        {
            PlayerAI bestTarget = null;
            float bestScore = float.MinValue;
            Vector3 passerPos = passer.transform.position;

            foreach (var playerAI in _playerAIs)
            {
                if (playerAI.Player == passer) continue;
                if (playerAI.IsOffside) continue;

                Vector3 targetPos = playerAI.Player.transform.position;
                float distance = Vector3.Distance(passerPos, targetPos);
                if (distance > maxDistance) continue;

                // Score based on forward position, distance, and opponent proximity
                float forwardScore = Vector3.Dot((targetPos - passerPos).normalized, _attackDirection.normalized);
                float distanceScore = 1f - (distance / maxDistance);
                float dangerScore = 1f - (playerAI.GetNearestOpponentDistance() / 10f);

                float totalScore = (forwardScore * 0.4f) + (distanceScore * 0.3f) + (dangerScore * 0.3f);

                if (totalScore > bestScore)
                {
                    bestScore = totalScore;
                    bestTarget = playerAI;
                }
            }

            return bestTarget;
        }

        /// <summary>
        /// Finds the best shooting opportunity (player in scoring position).
        /// </summary>
        /// <returns>The PlayerAI best positioned to shoot, or null.</returns>
        public PlayerAI FindBestShootingOption()
        {
            PlayerAI bestShooter = null;
            float bestScore = float.MinValue;

            foreach (var playerAI in _playerAIs)
            {
                if (!CanPlayerShoot(playerAI)) continue;

                Vector3 pos = playerAI.Player.transform.position;
                Vector3 goalCenter = _isHomeTeam
                    ? new Vector3(0f, 1.5f, _pitchHalfLength)
                    : new Vector3(0f, 1.5f, -_pitchHalfLength);

                float distance = Vector3.Distance(pos, goalCenter);
                float angleScore = 1f - (Mathf.Abs(pos.x) / _pitchHalfWidth);
                float distanceScore = 1f - (distance / _pitchHalfLength);

                float score = (distanceScore * 0.5f) + (angleScore * 0.3f) +
                              (playerAI.PlayerStats.shooting / 100f * 0.2f);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestShooter = playerAI;
                }
            }

            return bestShooter;
        }

        #endregion

        #region Position Calculation

        /// <summary>
        /// Calculates the target position for a given PlayerAI based on formation,
        /// tactical mode, ball position, and current match situation.
        /// </summary>
        private Vector3 CalculateTargetPosition(PlayerAI playerAI, Vector3 ballPos)
        {
            PlayerPosition role = playerAI.PlayerPosition;
            Vector3 basePos = GetFormationBasePosition(playerAI);
            Vector3 tacticalOffset = GetTacticalOffset(role, ballPos);
            Vector3 markingOffset = GetMarkingOffset(playerAI);
            Vector3 ballInfluence = GetBallInfluenceOffset(role, ballPos);

            Vector3 target = basePos + tacticalOffset + markingOffset + ballInfluence;

            // Clamp to pitch boundaries
            target.x = Mathf.Clamp(target.x, -_pitchHalfWidth + 1f, _pitchHalfWidth - 1f);
            target.z = Mathf.Clamp(target.z, -_pitchHalfLength + 1f, _pitchHalfLength - 1f);
            target.y = 0f;

            return target;
        }

        /// <summary>
        /// Gets the base formation position for a player, converted from normalised
        /// (0-1) space to actual pitch coordinates.
        /// </summary>
        private Vector3 GetFormationBasePosition(PlayerAI playerAI)
        {
            if (_formationData == null)
                return playerAI.Player.transform.position;

            PlayerPosition role = playerAI.PlayerPosition;
            int index = playerAI.FormationIndex;

            Vector2 normalisedPos = _formationData.GetPosition(role, index);

            // Convert normalised (0-1) to pitch coordinates
            // x: 0=left(-width) to 1=right(+width)
            // y: 0=own goal(-length) to 1=opponent goal(+length)
            float x = Mathf.Lerp(-_pitchHalfWidth, _pitchHalfWidth, normalisedPos.x);
            float z = Mathf.Lerp(-_pitchHalfLength, _pitchHalfLength, normalisedPos.y);

            // Flip for away team (they attack the opposite direction)
            if (!_isHomeTeam)
            {
                z = -z;
            }

            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// Calculates a tactical offset based on the current mode and player role.
        /// Attack mode pushes players forward; defend mode pulls them back.
        /// </summary>
        private Vector3 GetTacticalOffset(PlayerPosition role, Vector3 ballPos)
        {
            float forwardAmount = 0f;
            float lateralAmount = 0f;

            switch (_tacticalMode)
            {
                case TacticalMode.Attack:
                    forwardAmount = 12f;
                    lateralAmount = 3f;
                    break;
                case TacticalMode.Defend:
                    forwardAmount = -8f;
                    lateralAmount = -2f;
                    break;
                case TacticalMode.Balanced:
                    forwardAmount = 0f;
                    lateralAmount = 0f;
                    break;
            }

            // Role-specific adjustments
            switch (role)
            {
                case PlayerPosition.CenterBack:
                    forwardAmount *= 0.3f;
                    break;
                case PlayerPosition.LeftBack:
                case PlayerPosition.RightBack:
                    forwardAmount *= 0.5f;
                    lateralAmount *= 0.5f;
                    break;
                case PlayerPosition.DefensiveMidfielder:
                    forwardAmount *= 0.7f;
                    break;
                case PlayerPosition.CentralMidfielder:
                    forwardAmount *= 1.0f;
                    break;
                case PlayerPosition.AttackingMidfielder:
                    forwardAmount *= 1.3f;
                    break;
                case PlayerPosition.Striker:
                case PlayerPosition.CenterForward:
                    forwardAmount *= 1.5f;
                    break;
                case PlayerPosition.Goalkeeper:
                    forwardAmount = 0f;
                    break;
            }

            return (_attackDirection * forwardAmount) + (Vector3.right * lateralAmount * (_isHomeTeam ? 1f : -1f));
        }

        /// <summary>
        /// Gets the offset for marking an assigned opponent.
        /// </summary>
        private Vector3 GetMarkingOffset(PlayerAI playerAI)
        {
            if (!_markingAssignments.ContainsKey(playerAI.Player))
                return Vector3.zero;

            PlayerController markedOpponent = _markingAssignments[playerAI.Player];
            if (markedOpponent == null)
                return Vector3.zero;

            // Position between the opponent and our goal
            Vector3 opponentPos = markedOpponent.transform.position;
            Vector3 goalDirection = (_defendDirection * _pitchHalfLength - opponentPos).normalized;
            return opponentPos + goalDirection * 2f - playerAI.Player.transform.position;
        }

        /// <summary>
        /// Calculates ball influence offset — players shift toward the ball
        /// in defensive phase and away in attacking phase.
        /// </summary>
        private Vector3 GetBallInfluenceOffset(PlayerPosition role, Vector3 ballPos)
        {
            if (role == PlayerPosition.Goalkeeper)
                return Vector3.zero;

            Vector3 playerPos = Vector3.zero; // Will be calculated per-player in UpdatePositions
            float influence = 0f;

            if (_tacticalMode == TacticalMode.Defend)
            {
                // Defenders shift toward the ball
                influence = 3f;
            }
            else if (_tacticalMode == TacticalMode.Attack && IsAttackingRole(role))
            {
                // Attackers shift away from ball to create space
                influence = -2f;
            }

            if (Mathf.Abs(influence) < 0.1f)
                return Vector3.zero;

            Vector3 dir = (ballPos - playerPos).normalized;
            return dir * influence;
        }

        /// <summary>
        /// Returns true if the role is an attacking position.
        /// </summary>
        private bool IsAttackingRole(PlayerPosition role)
        {
            return role == PlayerPosition.Striker ||
                   role == PlayerPosition.CenterForward ||
                   role == PlayerPosition.AttackingMidfielder ||
                   role == PlayerPosition.LeftMidfielder ||
                   role == PlayerPosition.RightMidfielder;
        }

        /// <summary>
        /// Determines whether a player is in a viable shooting position.
        /// </summary>
        private bool CanPlayerShoot(PlayerAI playerAI)
        {
            Vector3 pos = playerAI.Player.transform.position;
            Vector3 goalCenter = _isHomeTeam
                ? new Vector3(0f, 1.5f, _pitchHalfLength)
                : new Vector3(0f, 1.5f, -_pitchHalfLength);

            float distance = Vector3.Distance(pos, goalCenter);
            return distance < 30f && Mathf.Abs(pos.x) < _pitchHalfWidth * 0.8f;
        }

        #endregion

        #region Possession & Tactics

        /// <summary>
        /// Updates possession status by checking which team's player has the ball.
        /// </summary>
        private void UpdatePossessionStatus()
        {
            if (_ball == null) return;

            bool wasInPossession = _isInPossession;
            _isInPossession = false;
            _possessionHolder = null;

            // Check if any of our players has the ball
            foreach (var player in _players)
            {
                if (player.HasBall)
                {
                    _isInPossession = true;
                    _possessionHolder = player;
                    break;
                }
            }

            if (wasInPossession != _isInPossession)
            {
                OnPossessionChanged?.Invoke(this, _isInPossession);

                if (_isInPossession)
                {
                    SetTacticalMode(TacticalMode.Attack);
                }
                else
                {
                    SetTacticalMode(TacticalMode.Balanced);
                }
            }
        }

        /// <summary>
        /// Updates the tactical mode dynamically based on match situation.
        /// </summary>
        private void UpdateTacticalMode()
        {
            if (_matchManager == null) return;

            MatchState state = _matchManager.CurrentState;
            int minute = _matchManager.MatchMinute;
            int homeScore = _matchManager.HomeScore;
            int awayScore = _matchManager.AwayScore;
            int halfNumber = _matchManager.HalfNumber;

            // Late game logic for desperate attacking / defending
            if (state == MatchState.SecondHalf || state == MatchState.ExtraTimeSecond)
            {
                int score;
                bool isDrawing, isLeading, isTrailing;

                if (_isHomeTeam)
                {
                    score = homeScore;
                    isLeading = homeScore > awayScore;
                    isTrailing = homeScore < awayScore;
                }
                else
                {
                    score = awayScore;
                    isLeading = awayScore > homeScore;
                    isTrailing = awayScore < homeScore;
                }
                isDrawing = !isLeading && !isTrailing;

                int standardHalfLength = _config != null ? _config.halfDurationMinutes : 6;

                // Last 2 minutes: trailing team goes all-out attack
                if (minute >= (standardHalfLength * 2) - 2 && isTrailing)
                {
                    SetTacticalMode(TacticalMode.Attack);
                    SetDefensiveStrategy(DefensiveStrategy.Gegenpress);
                }
                // Last minute: leading team parks the bus
                else if (minute >= (standardHalfLength * 2) - 1 && isLeading)
                {
                    SetTacticalMode(TacticalMode.Defend);
                    SetDefensiveStrategy(DefensiveStrategy.DeepDefense);
                }
            }
        }

        /// <summary>
        /// Applies formation positions to all players immediately.
        /// Used on initialisation or formation change.
        /// </summary>
        private void ApplyFormationPositions()
        {
            if (_formationData == null) return;

            int[] roleCounters = new int[System.Enum.GetValues(typeof(PlayerPosition)).Length];

            for (int i = 0; i < _playerAIs.Count && i < _players.Count; i++)
            {
                PlayerAI playerAI = _playerAIs[i];
                PlayerPosition role = playerAI.PlayerPosition;
                int index = roleCounters[(int)role]++;

                playerAI.SetFormationIndex(index);

                Vector3 basePos = GetFormationBasePosition(playerAI);
                playerAI.SetBaseFormationPosition(basePos);
                playerAI.SetTargetPosition(basePos);
            }
        }

        /// <summary>
        /// Coordinates movement of all AI players — each PlayerAI handles its own
        /// movement toward the target position calculated in UpdatePositions.
        /// </summary>
        private void CoordinateMovement()
        {
            foreach (var playerAI in _playerAIs)
            {
                playerAI.ExecuteMove();
            }
        }

        #endregion

        #region Set Piece Positioning

        /// <summary>
        /// Positions players for a free kick. Attackers spread out near the box;
        /// defenders form a wall and mark opponents.
        /// </summary>
        private void PositionForFreeKick()
        {
            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;
            bool isOffensive = Vector3.Dot(ballPos.normalized, _attackDirection.normalized) > 0f;

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition role = playerAI.PlayerPosition;
                Vector3 targetPos = playerAI.Player.transform.position;

                if (isOffensive)
                {
                    // Attacking free kick: players push into the box
                    if (IsAttackingRole(role))
                    {
                        float xOffset = UnityEngine.Random.Range(-12f, 12f);
                        float zOffset = UnityEngine.Random.Range(8f, 20f);
                        targetPos = ballPos + new Vector3(xOffset, 0f, zOffset * (_isHomeTeam ? 1f : -1f));
                    }
                    else if (role == PlayerPosition.CenterBack)
                    {
                        // CBs stay back for defensive cover
                        targetPos = new Vector3(0f, 0f, ballPos.z - 15f * (_isHomeTeam ? 1f : -1f));
                    }
                }
                else
                {
                    // Defensive free kick: build a wall and mark
                    if (role == PlayerPosition.CenterBack || role == PlayerPosition.DefensiveMidfielder)
                    {
                        // Form part of the wall
                        float wallOffset = playerAI.FormationIndex * 1.2f - 1.8f;
                        targetPos = ballPos + new Vector3(wallOffset, 0f, 0f) + _defendDirection * 9.15f;
                    }
                    else
                    {
                        // Mark opponents
                        targetPos = playerAI.Player.transform.position + _defendDirection * 5f;
                    }
                }

                playerAI.SetTargetPosition(targetPos);
            }
        }

        /// <summary>
        /// Positions players for a corner kick.
        /// </summary>
        private void PositionForCorner()
        {
            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;
            Vector3 goalCenter = _isHomeTeam
                ? new Vector3(0f, 0f, _pitchHalfLength)
                : new Vector3(0f, 0f, -_pitchHalfLength);

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition role = playerAI.PlayerPosition;
                Vector3 targetPos = playerAI.Player.transform.position;

                if (IsAttackingRole(role) || role == PlayerPosition.CentralMidfielder)
                {
                    // Attackers position in the box
                    float xOffset = Mathf.Lerp(-12f, 12f, UnityEngine.Random.value);
                    float zOffset = Mathf.Lerp(5f, 16f, UnityEngine.Random.value) * (_isHomeTeam ? 1f : -1f);
                    targetPos = goalCenter + new Vector3(xOffset, 0f, zOffset * 0.5f);
                }
                else if (role == PlayerPosition.DefensiveMidfielder)
                {
                    // Edge of the box
                    targetPos = goalCenter + _defendDirection * 18f;
                }
                else
                {
                    // Defenders stay back
                    targetPos = new Vector3(0f, 0f, ballPos.z * 0.3f);
                }

                playerAI.SetTargetPosition(targetPos);
            }
        }

        /// <summary>
        /// Positions players for a throw-in.
        /// </summary>
        private void PositionForThrowIn()
        {
            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition role = playerAI.PlayerPosition;
                Vector3 targetPos = playerAI.Player.transform.position;

                if (IsAttackingRole(role))
                {
                    // Attackers spread out to receive
                    float xOffset = UnityEngine.Random.Range(-10f, 10f);
                    float zOffset = UnityEngine.Random.Range(5f, 15f) * (_isHomeTeam ? 1f : -1f);
                    targetPos = ballPos + new Vector3(xOffset, 0f, zOffset);
                }
                else
                {
                    // Defenders provide safe outlets
                    targetPos = ballPos + _defendDirection * 10f;
                }

                playerAI.SetTargetPosition(targetPos);
            }
        }

        /// <summary>
        /// Positions players for a goal kick.
        /// </summary>
        private void PositionForGoalKick()
        {
            Vector3 ownGoalPos = _isHomeTeam
                ? new Vector3(0f, 0f, -_pitchHalfLength)
                : new Vector3(0f, 0f, _pitchHalfLength);

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition role = playerAI.PlayerPosition;
                Vector3 targetPos = ownGoalPos;

                if (role == PlayerPosition.CenterBack)
                {
                    // CBs spread wide to receive short pass
                    float xOffset = playerAI.FormationIndex == 0 ? -8f : 8f;
                    targetPos = ownGoalPos + new Vector3(xOffset, 0f, 10f * (_isHomeTeam ? 1f : -1f));
                }
                else if (role == PlayerPosition.LeftBack || role == PlayerPosition.RightBack)
                {
                    float xOffset = role == PlayerPosition.LeftBack ? -20f : 20f;
                    targetPos = ownGoalPos + new Vector3(xOffset, 0f, 8f * (_isHomeTeam ? 1f : -1f));
                }
                else if (role == PlayerPosition.DefensiveMidfielder)
                {
                    targetPos = ownGoalPos + new Vector3(0f, 0f, 15f * (_isHomeTeam ? 1f : -1f));
                }
                else if (IsAttackingRole(role))
                {
                    targetPos = ownGoalPos + new Vector3(UnityEngine.Random.Range(-15f, 15f), 0f, 25f * (_isHomeTeam ? 1f : -1f));
                }

                playerAI.SetTargetPosition(targetPos);
            }
        }

        /// <summary>
        /// Positions players for a penalty kick.
        /// </summary>
        private void PositionForPenalty()
        {
            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;
            Vector3 penaltyAreaCenter = ballPos + _defendDirection * 11f;

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition role = playerAI.PlayerPosition;
                Vector3 targetPos = playerAI.Player.transform.position;

                if (IsAttackingRole(role))
                {
                    // Attackers wait at the edge of the box
                    targetPos = penaltyAreaCenter + new Vector3(UnityEngine.Random.Range(-5f, 5f), 0f, 0f);
                }
                else
                {
                    // Defenders stay behind in case of rebound
                    targetPos = penaltyAreaCenter + _defendDirection * 5f;
                }

                playerAI.SetTargetPosition(targetPos);
            }
        }

        #endregion

        #region Utility

        /// <summary>
        /// Returns the average position of all defensive players.
        /// Used to compute the defensive line.
        /// </summary>
        public float GetDefensiveLineZ()
        {
            float sumZ = 0f;
            int count = 0;

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition pos = playerAI.PlayerPosition;
                if (pos == PlayerPosition.CenterBack || pos == PlayerPosition.LeftBack || pos == PlayerPosition.RightBack)
                {
                    sumZ += playerAI.Player.transform.position.z;
                    count++;
                }
            }

            return count > 0 ? sumZ / count : (_isHomeTeam ? -_pitchHalfLength * 0.7f : _pitchHalfLength * 0.7f);
        }

        /// <summary>
        /// Gets the highest (most forward) Z position among all players.
        /// </summary>
        public float GetForwardLineZ()
        {
            float maxZ = _isHomeTeam ? float.MinValue : float.MaxValue;

            foreach (var playerAI in _playerAIs)
            {
                float playerZ = playerAI.Player.transform.position.z;
                maxZ = _isHomeTeam ? Mathf.Max(maxZ, playerZ) : Mathf.Min(maxZ, playerZ);
            }

            return maxZ;
        }

        /// <summary>
        /// Checks if the defensive line can step up for an offside trap.
        /// </summary>
        public bool CanTrapOffside()
        {
            if (!_enableAutoOffsideTrap) return false;

            // Only attempt offside trap in defensive mode when the ball is being played forward
            if (_tacticalMode != TacticalMode.Defend) return false;

            if (_opposingTeamAI == null) return false;

            float opponentForwardZ = _opposingTeamAI.GetForwardLineZ();
            float ourDefensiveZ = GetDefensiveLineZ();

            float diff = _isHomeTeam
                ? opponentForwardZ - ourDefensiveZ
                : ourDefensiveZ - opponentForwardZ;

            return diff > _offsideTrapThreshold * _pitchHalfLength;
        }

        /// <summary>
        /// Steps the defensive line forward to catch attackers offside.
        /// </summary>
        public void ExecuteOffsideTrap()
        {
            float trapZ = _isHomeTeam ? GetDefensiveLineZ() + 5f : GetDefensiveLineZ() - 5f;

            foreach (var playerAI in _playerAIs)
            {
                PlayerPosition pos = playerAI.PlayerPosition;
                if (pos == PlayerPosition.CenterBack || pos == PlayerPosition.LeftBack || pos == PlayerPosition.RightBack)
                {
                    Vector3 currentPos = playerAI.Player.transform.position;
                    currentPos.z = trapZ;
                    playerAI.SetTargetPosition(currentPos);
                }
            }
        }

        #endregion
    }
}
