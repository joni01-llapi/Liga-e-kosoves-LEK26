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
    /// Controls individual player AI behaviour: decision-making, runs, passing,
    /// shooting, defensive positioning, pressing, and marking. Behaviour varies
    /// based on PlayerPosition, PlayerStats, and the team's tactical mode.
    /// Attached to each AI-controlled player on the pitch.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerAI : MonoBehaviour
    {
        #region Enums

        /// <summary>
        /// The current AI state for this player.
        /// </summary>
        public enum AIState
        {
            Idle,
            Supporting,
            Attacking,
            Defending,
            Pressing,
            Marking,
            Returning,
            SetPiece
        }

        /// <summary>
        /// Decision priority for action selection.
        /// </summary>
        private enum ActionPriority
        {
            None,
            Low,
            Medium,
            High,
            Critical
        }

        #endregion

        #region Properties

        [Header("References")]
        [SerializeField] private PlayerController _playerController;
        [SerializeField] private TeamAI _teamAI;
        [SerializeField] private PlayerDataSO _playerData;

        [Header("AI Settings")]
        [SerializeField] private AIState _currentState = AIState.Idle;
        [SerializeField] private float _decisionInterval = 0.3f;
        [SerializeField] private float _passAimAccuracy = 0.85f;
        [SerializeField] private float _shotAccuracy = 0.7f;
        [SerializeField] private float _interceptionRange = 3f;

        [Header("Movement")]
        [SerializeField] private Vector3 _targetPosition;
        [SerializeField] private Vector3 _baseFormationPosition;
        [SerializeField] private float _arrivedThreshold = 0.5f;
        [SerializeField] private int _formationIndex;

        [Header("Marking")]
        [SerializeField] private PlayerController _markedOpponent;
        [SerializeField] private float _markingDistance = 2f;

        [Header("State Timers")]
        [SerializeField] private float _decisionTimer;
        [SerializeField] private float _runTimer;
        [SerializeField] private float _pressTimer;

        // Cached references
        private BallController _ball;
        private MatchManager _matchManager;
        private MatchConfigSO _config;
        private TeamAI.TacticalMode _currentTacticalMode;
        private bool _isOffside;
        private float _originalDecisionInterval;
        private float _currentMoveSpeed;
        private Vector3 _lastBallPosition;
        private float _timeSinceBallMoved;

        /// <summary>
        /// The PlayerController this AI controls.
        /// </summary>
        public PlayerController Player => _playerController;

        /// <summary>
        /// The team AI this player belongs to.
        /// </summary>
        public TeamAI Team => _teamAI;

        /// <summary>
        /// The player's position on the pitch.
        /// </summary>
        public PlayerPosition PlayerPosition => _playerData != null ? _playerData.position : DataTypes.PlayerPosition.CentralMidfielder;

        /// <summary>
        /// The player's stats used for AI decisions.
        /// </summary>
        public PlayerStats PlayerStats => _playerData != null ? _playerData.stats : PlayerStats.CreateDefault(50);

        /// <summary>
        /// Current AI state.
        /// </summary>
        public AIState CurrentState => _currentState;

        /// <summary>
        /// Whether this player is in an offside position.
        /// </summary>
        public bool IsOffside
        {
            get => _isOffside;
            set => _isOffside = value;
        }

        /// <summary>
        /// The player's index in the formation (0 for first CB, 1 for second CB, etc.).
        /// </summary>
        public int FormationIndex => _formationIndex;

        /// <summary>
        /// Target position the AI is moving toward.
        /// </summary>
        public Vector3 TargetPosition => _targetPosition;

        #endregion

        #region Events

        /// <summary>
        /// Fired when the AI decides to make a run.
        /// </summary>
        public static event Action<PlayerAI, Vector3> OnMakeRun;

        /// <summary>
        /// Fired when the AI decides to pass the ball.
        /// </summary>
        public static event Action<PlayerAI, PlayerAI, Vector3> OnDecisionPass;

        /// <summary>
        /// Fired when the AI decides to shoot.
        /// </summary>
        public static event Action<PlayerAI, Vector3> OnDecisionShoot;

        /// <summary>
        /// Fired when the AI changes state.
        /// </summary>
        public static event Action<PlayerAI, AIState, AIState> OnStateChanged;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _playerController = GetComponent<PlayerController>();
            _ball = FindObjectOfType<BallController>();
            _matchManager = MatchManager.Instance;
            _config = ServiceLocator.Get<MatchConfigSO>();
            if (_config == null && GameManager.Instance != null)
                _config = GameManager.Instance.MatchConfig;

            _originalDecisionInterval = _decisionInterval;
            _currentMoveSpeed = 0f;
        }

        private void Start()
        {
            if (_playerData == null)
            {
                // Try to find matching PlayerDataSO from the team's squad
                if (_teamAI != null && _teamAI.ClubData != null)
                {
                    foreach (var playerData in _teamAI.ClubData.squad)
                    {
                        if (playerData.playerName == _playerController.PlayerName)
                        {
                            _playerData = playerData;
                            break;
                        }
                    }
                }
            }
        }

        private void Update()
        {
            if (_matchManager != null && _matchManager.IsPaused) return;
            if (_ball == null) return;

            _decisionTimer -= Time.deltaTime;
            _runTimer -= Time.deltaTime;
            _pressTimer -= Time.deltaTime;

            // Track ball movement to detect loose balls
            if (_ball != null)
            {
                if (Vector3.Distance(_ball.transform.position, _lastBallPosition) > 0.1f)
                {
                    _timeSinceBallMoved = 0f;
                    _lastBallPosition = _ball.transform.position;
                }
                else
                {
                    _timeSinceBallMoved += Time.deltaTime;
                }
            }

            // Decision making at intervals
            if (_decisionTimer <= 0f)
            {
                _decisionTimer = _decisionInterval;
                DecisionThink();
            }

            // Update state
            UpdateAIState();
        }

        #endregion

        #region Initialization

        /// <summary>
        /// Initialises this PlayerAI with references to its PlayerController and TeamAI.
        /// Called by TeamAI during setup.
        /// </summary>
        /// <param name="player">The player controller this AI controls.</param>
        /// <param name="team">The team AI this player belongs to.</param>
        public void Initialize(PlayerController player, TeamAI team)
        {
            _playerController = player;
            _teamAI = team;
            _ball = FindObjectOfType<BallController>();
            _matchManager = MatchManager.Instance;
            _config = ServiceLocator.Get<MatchConfigSO>();

            // Apply stat-based decision speed
            if (_playerData != null)
            {
                float statFactor = _playerData.stats.decisionMaking / 100f;
                _decisionInterval = Mathf.Lerp(0.5f, 0.15f, statFactor);
            }
        }

        /// <summary>
        /// Sets the player data SO for this AI.
        /// </summary>
        public void SetPlayerData(PlayerDataSO data)
        {
            _playerData = data;
        }

        /// <summary>
        /// Sets the team AI reference.
        /// </summary>
        public void SetTeamAI(TeamAI teamAI)
        {
            _teamAI = teamAI;
        }

        /// <summary>
        /// Sets the formation index for this player (e.g., first CB = 0, second CB = 1).
        /// </summary>
        public void SetFormationIndex(int index)
        {
            _formationIndex = index;
        }

        /// <summary>
        /// Sets the base formation position (in world space on the pitch).
        /// </summary>
        public void SetBaseFormationPosition(Vector3 position)
        {
            _baseFormationPosition = position;
        }

        /// <summary>
        /// Sets the target position the AI should move toward.
        /// </summary>
        public void SetTargetPosition(Vector3 position)
        {
            _targetPosition = position;
        }

        /// <summary>
        /// Sets the opponent this player should mark.
        /// </summary>
        public void SetMarkedOpponent(PlayerController opponent)
        {
            _markedOpponent = opponent;
        }

        #endregion

        #region Tactics & State

        /// <summary>
        /// Called by TeamAI when tactical mode changes.
        /// </summary>
        public void OnTacticalModeChanged(TeamAI.TacticalMode newMode)
        {
            _currentTacticalMode = newMode;

            // Adjust decision interval based on tactical urgency
            switch (newMode)
            {
                case TeamAI.TacticalMode.Attack:
                    _decisionInterval = _originalDecisionInterval * 0.8f;
                    break;
                case TeamAI.TacticalMode.Defend:
                    _decisionInterval = _originalDecisionInterval * 1.1f;
                    break;
                case TeamAI.TacticalMode.Balanced:
                    _decisionInterval = _originalDecisionInterval;
                    break;
            }
        }

        /// <summary>
        /// Updates the AI state machine based on ball possession, position, and tactics.
        /// </summary>
        private void UpdateAIState()
        {
            if (_playerController == null) return;

            AIState previousState = _currentState;

            if (_playerController.HasBall)
            {
                if (IsInScoringPosition())
                    _currentState = AIState.Attacking;
                else
                    _currentState = AIState.Supporting;
            }
            else if (!_teamAI.IsInPossession)
            {
                bool isDefender = IsDefensiveRole();

                if (IsNearestToBall() && ShouldPress())
                {
                    _currentState = AIState.Pressing;
                }
                else if (_markedOpponent != null && isDefender)
                {
                    _currentState = AIState.Marking;
                }
                else
                {
                    _currentState = AIState.Defending;
                }
            }
            else
            {
                // We have possession but this player doesn't have the ball
                if (IsAttackingRole())
                {
                    if (_runTimer > 0f)
                        _currentState = AIState.Attacking;
                    else
                        _currentState = AIState.Supporting;
                }
                else if (IsDefensiveRole())
                {
                    _currentState = AIState.Defending;
                }
                else
                {
                    _currentState = AIState.Supporting;
                }
            }

            if (previousState != _currentState)
            {
                OnStateChanged?.Invoke(this, previousState, _currentState);
            }
        }

        /// <summary>
        /// Core decision-making method. Evaluates options based on state and
        /// executes the best available action (pass, shoot, dribble, press, etc.).
        /// </summary>
        public void DecisionThink()
        {
            if (_playerController == null || _ball == null) return;

            switch (_currentState)
            {
                case AIState.Supporting:
                    if (_playerController.HasBall)
                    {
                        EvaluateOptions();
                    }
                    break;

                case AIState.Attacking:
                    if (_playerController.HasBall && IsInScoringPosition())
                    {
                        TryShoot();
                    }
                    else if (_playerController.HasBall)
                    {
                        EvaluateOptions();
                    }
                    else
                    {
                        MakeRun();
                    }
                    break;

                case AIState.Pressing:
                    PressBall();
                    break;

                case AIState.Marking:
                    TrackOpponent();
                    break;

                case AIState.Defending:
                    if (IsNearestToBall() && ShouldPress())
                    {
                        PressBall();
                    }
                    else
                    {
                        TrackToDefensivePosition();
                    }
                    break;

                case AIState.Returning:
                    MoveTowardTarget();
                    break;
            }
        }

        #endregion

        #region Action Execution

        /// <summary>
        /// Evaluates all possible actions (pass, shoot, dribble) and selects
        /// the best one based on situation and player stats.
        /// </summary>
        public void EvaluateOptions()
        {
            if (!_playerController.HasBall || _ball == null) return;

            // 1. Check for clear shot opportunity (highest priority)
            if (IsInScoringPosition() && ShouldShoot())
            {
                TryShoot();
                return;
            }

            // 2. Check for pass options
            PlayerAI bestPassTarget = _teamAI.FindBestPassTarget(_playerController);
            if (bestPassTarget != null && ShouldPass(bestPassTarget))
            {
                ExecutePass(bestPassTarget);
                return;
            }

            // 3. Dribble forward (default action)
            DribbleForward();
        }

        /// <summary>
        /// Makes an attacking run into space behind the defence.
        /// </summary>
        public void MakeRun()
        {
            if (_runTimer > 0f) return;

            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;
            Vector3 runTarget = ballPos;

            // Run into space beyond the defensive line
            float forwardDistance = _teamAI.IsHomeTeam ? 15f : -15f;
            float lateralOffset = UnityEngine.Random.Range(-10f, 10f);

            runTarget += _teamAI.AttackDirection * forwardDistance;
            runTarget += Vector3.right * lateralOffset;

            // Clamp to pitch
            runTarget.x = Mathf.Clamp(runTarget.x, -30f, 30f);
            runTarget.z = Mathf.Clamp(runTarget.z, -50f, 50f);

            _targetPosition = runTarget;
            _runTimer = 2f; // Run for 2 seconds

            OnMakeRun?.Invoke(this, runTarget);
        }

        /// <summary>
        /// Tracks the marked opponent, staying between them and our goal.
        /// </summary>
        public void TrackOpponent()
        {
            if (_markedOpponent == null) return;

            // Position between opponent and our goal
            Vector3 opponentPos = _markedOpponent.transform.position;
            Vector3 goalDirection = _teamAI.DefendDirection * 50f;
            Vector3 desiredPos = opponentPos + (goalDirection - opponentPos).normalized * _markingDistance;

            // Add some randomness based on marking skill
            float offset = Mathf.Lerp(0.5f, 2f, 1f - (PlayerStats.marking / 100f));
            desiredPos += new Vector3(UnityEngine.Random.Range(-offset, offset), 0f, 0f);

            _targetPosition = desiredPos;
        }

        /// <summary>
        /// Presses the ball carrier — moves toward them aggressively.
        /// </summary>
        public void PressBall()
        {
            if (_ball == null) return;

            Vector3 ballPos = _ball.transform.position;
            Vector3 dir = (ballPos - transform.position).normalized;
            float pressSpeed = Mathf.Lerp(4f, 7f, PlayerStats.pace / 100f);

            _targetPosition = ballPos + dir * (_ball.IsGrounded ? 1.5f : 3f);

            // If close enough, attempt tackle
            float dist = Vector3.Distance(transform.position, ballPos);
            if (dist < _playerController.GetTackleRange() * 0.8f)
            {
                _playerController.Tackle();
            }
        }

        /// <summary>
        /// Moves toward the assigned defensive position based on formation and ball location.
        /// </summary>
        private void TrackToDefensivePosition()
        {
            // Blend between base formation position and ball-oriented position
            Vector3 ballPos = _ball != null ? _ball.transform.position : Vector3.zero;

            float ballInfluence = 0.3f;
            Vector3 ballShift = ballPos * ballInfluence;

            Vector3 target = _baseFormationPosition + ballShift * 0.2f;
            target.y = 0f;

            // For center backs, ensure they stay between the ball and goal
            if (PlayerPosition == DataTypes.PlayerPosition.CenterBack)
            {
                float goalZ = _teamAI.IsHomeTeam ? -50f : 50f;
                float ballZ = ballPos.z;
                float myZ = target.z;

                // Stay goal-side of the ball
                if (_teamAI.IsHomeTeam && myZ > ballZ)
                    target.z = ballZ - 2f;
                else if (!_teamAI.IsHomeTeam && myZ < ballZ)
                    target.z = ballZ + 2f;
            }

            _targetPosition = target;
        }

        /// <summary>
        /// Moves the player toward the current target position.
        /// Called from TeamAI.CoordinateMovement via FixedUpdate.
        /// </summary>
        public void ExecuteMove()
        {
            MoveTowardTarget();
        }

        /// <summary>
        /// Smoothly moves the player toward _targetPosition using the PlayerController.
        /// </summary>
        private void MoveTowardTarget()
        {
            if (_playerController == null) return;

            Vector3 currentPos = transform.position;
            Vector3 direction = (_targetPosition - currentPos).normalized;
            float distance = Vector3.Distance(currentPos, _targetPosition);

            if (distance < _arrivedThreshold)
            {
                _playerController.Move(Vector2.zero);
                return;
            }

            // Convert world direction to 2D input for PlayerController.Move
            Vector2 moveInput = new Vector2(direction.x, direction.z);

            // Normalize input for analog feel
            if (moveInput.magnitude > 1f)
                moveInput.Normalize();

            _playerController.Move(moveInput);
        }

        #endregion

        #region Shooting

        /// <summary>
        /// Determines whether the player is in a viable scoring position.
        /// </summary>
        private bool IsInScoringPosition()
        {
            if (_ball == null) return false;

            Vector3 goalCenter = _teamAI != null && _teamAI.IsHomeTeam
                ? new Vector3(0f, 1.5f, 50f)
                : new Vector3(0f, 1.5f, -50f);

            float distance = Vector3.Distance(transform.position, goalCenter);
            float angle = Mathf.Abs(transform.position.x);

            return distance < 25f && angle < 25f;
        }

        /// <summary>
        /// Decides whether the player should shoot based on position, stats, and pressure.
        /// </summary>
        private bool ShouldShoot()
        {
            if (!IsInScoringPosition()) return false;

            float shootingSkill = PlayerStats.shooting / 100f;
            float composure = PlayerStats.composure / 100f;
            float pressure = GetNearestOpponentDistance() / 10f;

            float chance = (shootingSkill * 0.5f) + (composure * 0.3f) + (pressure * 0.2f);
            return UnityEngine.Random.value < chance;
        }

        /// <summary>
        /// Executes a shot on goal toward the best target within the frame.
        /// </summary>
        private void TryShoot()
        {
            if (!_playerController.HasBall || _ball == null) return;

            Vector3 goalTarget = CalculateBestShotTarget();
            float power = CalculateShotPower();

            _playerController.ShootBall(goalTarget, power);

            OnDecisionShoot?.Invoke(this, goalTarget);
        }

        /// <summary>
        /// Calculates the best target in the goal to aim for.
        /// Considers player accuracy and goalkeeper positioning.
        /// </summary>
        private Vector3 CalculateBestShotTarget()
        {
            float goalWidth = 7.32f; // Standard goal width
            float goalHeight = 2.44f;

            // Bottom corner targeting by default
            float xTarget = UnityEngine.Random.Range(-goalWidth * 0.4f, goalWidth * 0.4f);
            float yTarget = UnityEngine.Random.Range(0.3f, goalHeight * 0.6f);

            // More accurate players can hit top corners
            if (PlayerStats.shooting > 75)
            {
                xTarget = UnityEngine.Random.Range(-goalWidth * 0.45f, goalWidth * 0.45f);
                yTarget = UnityEngine.Random.Range(0.5f, goalHeight * 0.8f);
            }

            Vector3 goalCenter = _teamAI != null && _teamAI.IsHomeTeam
                ? new Vector3(0f, 1.5f, 50f)
                : new Vector3(0f, 1.5f, -50f);

            return goalCenter + new Vector3(xTarget, yTarget, 0f);
        }

        /// <summary>
        /// Calculates shot power based on distance and player stats.
        /// </summary>
        private float CalculateShotPower()
        {
            Vector3 goalCenter = _teamAI != null && _teamAI.IsHomeTeam
                ? new Vector3(0f, 1.5f, 52.5f)
                : new Vector3(0f, 1.5f, -52.5f);

            float distance = Vector3.Distance(transform.position, goalCenter);
            float shootingFactor = PlayerStats.shooting / 100f;

            // Closer = less power needed, further = more power
            float power = Mathf.Lerp(0.4f, 0.9f, distance / 30f);
            power *= Mathf.Lerp(0.8f, 1.2f, shootingFactor);

            return Mathf.Clamp01(power);
        }

        #endregion

        #region Passing

        /// <summary>
        /// Determines whether a pass to the given target is advisable.
        /// </summary>
        private bool ShouldPass(PlayerAI target)
        {
            if (target == null) return false;

            float passSkill = PlayerStats.passing / 100f;
            float vision = PlayerStats.vision / 100f;
            float distance = Vector3.Distance(transform.position, target.transform.position);

            // Don't attempt risky long passes with low skill
            float maxPassDistance = Mathf.Lerp(15f, 45f, passSkill);
            if (distance > maxPassDistance) return false;

            float successChance = passSkill * 0.7f + vision * 0.3f;
            successChance *= Mathf.Lerp(1f, 0.5f, distance / 50f);

            return UnityEngine.Random.value < successChance;
        }

        /// <summary>
        /// Executes a pass to the best available teammate.
        /// </summary>
        private void ExecutePass(PlayerAI target)
        {
            if (target == null || !_playerController.HasBall) return;

            Vector3 targetPos = target.transform.position;
            float power = Mathf.Lerp(0.4f, 0.8f,
                Vector3.Distance(transform.position, targetPos) / 40f);

            // Apply accuracy modifier based on passing skill
            float passAccuracy = PlayerStats.passing / 100f;
            Vector3 accuracyOffset = new Vector3(
                UnityEngine.Random.Range(-1f, 1f) * (1f - passAccuracy) * 2f,
                0f,
                UnityEngine.Random.Range(-1f, 1f) * (1f - passAccuracy) * 2f
            );

            _playerController.PassBall(targetPos + accuracyOffset, power);

            OnDecisionPass?.Invoke(this, target, targetPos);
        }

        /// <summary>
        /// Performs a through ball pass into space for a runner.
        /// </summary>
        private void ExecuteThroughBall(PlayerAI runner)
        {
            if (runner == null || !_playerController.HasBall) return;

            Vector3 runDirection = _teamAI.AttackDirection;
            Vector3 throughTarget = runner.transform.position + runDirection * 5f;

            float power = Mathf.Lerp(0.5f, 0.9f,
                Vector3.Distance(transform.position, throughTarget) / 50f);

            _playerController.ThroughBall(throughTarget, power);
        }

        #endregion

        #region Dribbling

        /// <summary>
        /// Dribbles forward toward the opponent's goal.
        /// </summary>
        private void DribbleForward()
        {
            if (!_playerController.HasBall) return;

            Vector3 moveDirection = _teamAI.AttackDirection;
            float dribbleSpeed = PlayerStats.dribbling / 100f;

            // Add slight lateral movement for unpredictability
            float lateralOffset = Mathf.Sin(Time.time * 2f * PlayerStats.dribbling / 100f) * 0.3f;
            moveDirection += Vector3.right * lateralOffset;

            Vector2 moveInput = new Vector2(moveDirection.x, moveDirection.z);
            if (moveInput.magnitude > 1f) moveInput.Normalize();

            _playerController.Move(moveInput);
        }

        #endregion

        #region Pressing & Defense

        /// <summary>
        /// Returns true if this player is the closest teammate to the ball.
        /// </summary>
        private bool IsNearestToBall()
        {
            if (_ball == null || _teamAI == null) return false;

            float myDist = Vector3.Distance(transform.position, _ball.transform.position);

            foreach (var teammate in _teamAI.PlayerAIs)
            {
                if (teammate.Player == _playerController) continue;
                float theirDist = Vector3.Distance(teammate.transform.position, _ball.transform.position);
                if (theirDist < myDist)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Determines whether this player should press the ball carrier.
        /// Based on tactical mode, role, stamina, and proximity.
        /// </summary>
        private bool ShouldPress()
        {
            if (_ball == null) return false;
            if (_playerController.Stamina < 20f) return false; // Too tired to press

            float distance = Vector3.Distance(transform.position, _ball.transform.position);
            if (distance > _config != null ? _config.pressingRange : 10f) return false;

            // Tactical mode influences pressing
            switch (_currentTacticalMode)
            {
                case TeamAI.TacticalMode.Defend:
                    return distance < 5f && IsDefensiveRole();
                case TeamAI.TacticalMode.Attack:
                    return distance < 8f && IsAttackingRole();
                case TeamAI.TacticalMode.Balanced:
                    return distance < 7f;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Returns true if this player has a defensive role.
        /// </summary>
        private bool IsDefensiveRole()
        {
            PlayerPosition pos = PlayerPosition;
            return pos == DataTypes.PlayerPosition.CenterBack ||
                   pos == DataTypes.PlayerPosition.RightBack ||
                   pos == DataTypes.PlayerPosition.LeftBack ||
                   pos == DataTypes.PlayerPosition.DefensiveMidfielder ||
                   pos == DataTypes.PlayerPosition.Goalkeeper;
        }

        /// <summary>
        /// Returns true if this player has an attacking role.
        /// </summary>
        private bool IsAttackingRole()
        {
            PlayerPosition pos = PlayerPosition;
            return pos == DataTypes.PlayerPosition.Striker ||
                   pos == DataTypes.PlayerPosition.CenterForward ||
                   pos == DataTypes.PlayerPosition.AttackingMidfielder ||
                   pos == DataTypes.PlayerPosition.LeftMidfielder ||
                   pos == DataTypes.PlayerPosition.RightMidfielder;
        }

        #endregion

        #region Utility

        /// <summary>
        /// Gets the distance to the nearest opponent.
        /// </summary>
        public float GetNearestOpponentDistance()
        {
            if (_teamAI == null || _teamAI.OpposingTeamAI == null) return 20f;

            float minDist = 20f;
            foreach (var opponent in _teamAI.OpposingTeamAI.PlayerAIs)
            {
                float dist = Vector3.Distance(transform.position, opponent.transform.position);
                if (dist < minDist)
                    minDist = dist;
            }
            return minDist;
        }

        /// <summary>
        /// Gets the threat level of this player (used for marking assignments).
        /// Based on position, stats, and proximity to goal.
        /// </summary>
        public float GetThreatLevel()
        {
            float threat = 0f;

            // Position-based base threat
            switch (PlayerPosition)
            {
                case DataTypes.PlayerPosition.Striker:
                case DataTypes.PlayerPosition.CenterForward:
                    threat = 0.8f;
                    break;
                case DataTypes.PlayerPosition.AttackingMidfielder:
                    threat = 0.7f;
                    break;
                case DataTypes.PlayerPosition.LeftMidfielder:
                case DataTypes.PlayerPosition.RightMidfielder:
                    threat = 0.6f;
                    break;
                case DataTypes.PlayerPosition.CentralMidfielder:
                    threat = 0.5f;
                    break;
                default:
                    threat = 0.2f;
                    break;
            }

            // Stats-based modifier
            float overallFactor = PlayerStats.GetOverallRating(PlayerPosition) / 100f;
            threat *= (0.5f + overallFactor * 0.5f);

            // Form modifier
            if (_playerData != null)
                threat *= (_playerData.form / 100f * 0.3f + 0.7f);

            return threat;
        }

        /// <summary>
        /// Gets the tackle range from the PlayerController.
        /// </summary>
        public float GetTackleRange()
        {
            return _playerController != null ? _playerController.GetTackleRange() : 2f;
        }

        #endregion
    }
}
