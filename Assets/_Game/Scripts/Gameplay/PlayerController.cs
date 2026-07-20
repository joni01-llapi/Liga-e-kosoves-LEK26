using System;
using UnityEngine;
using LEK26.Core;
using LEK26.DataTypes;
using LEK26.Data.ScriptableObjects;
using LEK26.InputSystem;
using LEK26.Managers;

namespace LEK26.Gameplay
{
    /// <summary>
    /// Controls the player-controlled character on the pitch.
    /// Handles movement (WASD via InputManager), sprinting, shooting, passing,
    /// tackling, ball possession detection, and stamina management.
    /// Supports both Rigidbody and CharacterController movement modes.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PlayerController : MonoBehaviour
    {
        #region Enums

        public enum MovementMode
        {
            Rigidbody,
            CharacterController
        }

        #endregion

        #region Components

        private Animator _animator;
        private Rigidbody _rb;
        private CharacterController _charController;
        private Collider _playerCollider;

        #endregion

        #region Properties

        [Header("Movement Mode")]
        [SerializeField] private MovementMode _movementMode = MovementMode.Rigidbody;

        [Header("Ball Possession")]
        [SerializeField] private bool _hasBall;
        [SerializeField] private bool _isSprinting;
        [SerializeField] private float _stamina = 100f;
        [SerializeField] private float _staminaMax = 100f;
        [SerializeField] private BallController _nearbyBall;
        [SerializeField] private Transform _ballAttachmentPoint;

        [Header("Movement Settings")]
        [SerializeField] private float _walkSpeed = 4f;
        [SerializeField] private float _jogSpeed = 7f;
        [SerializeField] private float _sprintSpeed = 12f;
        [SerializeField] private float _acceleration = 8f;
        [SerializeField] private float _deceleration = 12f;
        [SerializeField] private float _rotationSpeed = 10f;
        [SerializeField] private float _sprintStaminaDrain = 0.5f;
        [SerializeField] private float _staminaRecoveryRate = 0.3f;

        [Header("Tackling")]
        [SerializeField] private float _tackleRange = 2f;
        [SerializeField] private float _tackleCooldown = 0.8f;
        [SerializeField] private float _ballPickupRadius = 1.5f;
        [SerializeField] private float _ballKickRadius = 2.5f;

        [Header("Animation")]
        [SerializeField] private string _speedParam = "Speed";
        [SerializeField] private string _sprintParam = "Sprinting";
        [SerializeField] private string _hasBallParam = "HasBall";
        [SerializeField] private string _kickParam = "Kick";
        [SerializeField] private string _passParam = "Pass";
        [SerializeField] private string _tackleParam = "Tackle";
        [SerializeField] private string _shootParam = "Shoot";

        // State
        private Vector2 _moveInput;
        private Vector3 _moveVelocity;
        private float _currentSpeed;
        private float _tackleCooldownTimer;
        private Vector3 _facingDirection;
        private bool _isTackling;
        private bool _isKicking;
        private bool _isPassing;
        private bool _isShooting;
        private float _kickTimer;
        private float _actionCooldown;

        // Player identity
        [Header("Player Identity")]
        [SerializeField] private string _playerName = "Player";
        [SerializeField] private int _shirtNumber = 10;

        // Config
        private MatchConfigSO _config;

        /// <summary>
        /// Whether this player currently has the ball under control.
        /// </summary>
        public bool HasBall
        {
            get => _hasBall;
            set => _hasBall = value;
        }

        /// <summary>
        /// Whether the player is currently sprinting.
        /// </summary>
        public bool IsSprinting => _isSprinting;

        /// <summary>
        /// Current stamina level (0-100).
        /// </summary>
        public float Stamina => _stamina;

        /// <summary>
        /// Maximum stamina level.
        /// </summary>
        public float StaminaMax => _staminaMax;

        /// <summary>
        /// Reference to the BallController if the ball is nearby.
        /// </summary>
        public BallController NearbyBall => _nearbyBall;

        /// <summary>
        /// The player's current movement speed in units/second.
        /// </summary>
        public float CurrentSpeed => _currentSpeed;

        /// <summary>
        /// The player's name identifier.
        /// </summary>
        public string PlayerName => _playerName;

        /// <summary>
        /// The player's shirt number.
        /// </summary>
        public int ShirtNumber => _shirtNumber;

        #endregion

        #region Events

        /// <summary>
        /// Fired when this player kicks the ball.
        /// </summary>
        public static event Action<PlayerController, BallController> OnPlayerKick;

        /// <summary>
        /// Fired when this player passes the ball.
        /// </summary>
        public static event Action<PlayerController, BallController> OnPlayerPass;

        /// <summary>
        /// Fired when this player shoots the ball.
        /// </summary>
        public static event Action<PlayerController, BallController> OnPlayerShoot;

        /// <summary>
        /// Fired when this player successfully tackles.
        /// </summary>
        public static event Action<PlayerController> OnPlayerTackle;

        /// <summary>
        /// Fired when this player gains possession of the ball.
        /// </summary>
        public static event Action<PlayerController> OnBallAcquired;

        /// <summary>
        /// Fired when this player loses possession of the ball.
        /// </summary>
        public static event Action<PlayerController> OnBallLost;

        /// <summary>
        /// Fired when stamina changes significantly (for UI updates).
        /// </summary>
        public static event Action<PlayerController, float> OnStaminaChanged;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _playerCollider = GetComponent<Collider>();

            if (_movementMode == MovementMode.Rigidbody)
            {
                _rb = GetComponent<Rigidbody>();
                if (_rb == null)
                {
                    _rb = gameObject.AddComponent<Rigidbody>();
                }
                _rb.freezeRotation = true;
                _rb.mass = 75f;
                _rb.drag = 1f;
                _rb.angularDrag = 5f;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
                _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }
            else
            {
                _charController = GetComponent<CharacterController>();
                if (_charController == null)
                {
                    _charController = gameObject.AddComponent<CharacterController>();
                }
                _charController.center = Vector3.up * 0.9f;
                _charController.height = 1.8f;
                _charController.radius = 0.3f;
                _charController.slopeLimit = 45f;
                _charController.stepOffset = 0.3f;
            }

            if (_ballAttachmentPoint == null)
            {
                _ballAttachmentPoint = transform;
            }

            _facingDirection = transform.forward;
        }

        private void Start()
        {
            _config = ServiceLocator.Get<MatchConfigSO>();
            if (_config == null)
            {
                _config = GameManager.Instance.MatchConfig;
            }

            // Apply config values
            if (_config != null)
            {
                _walkSpeed = _config.walkSpeed;
                _jogSpeed = _config.jogSpeed;
                _sprintSpeed = _config.sprintSpeed;
                _acceleration = _config.acceleration;
                _deceleration = _config.deceleration;
                _rotationSpeed = _config.rotationSpeed;
                _sprintStaminaDrain = _config.sprintStaminaDrain;
                _staminaRecoveryRate = _config.staminaRecoveryRate;
            }
        }

        private void Update()
        {
            if (MatchManager.Instance != null && MatchManager.Instance.IsPaused) return;
            if (MatchManager.Instance != null && !IsMatchActive()) return;

            // Get input
            _moveInput = InputManager.Instance.GetMovementInput();
            _isSprinting = InputManager.Instance.IsSprinting();

            // Update timers
            _tackleCooldownTimer = Mathf.Max(0f, _tackleCooldownTimer - Time.deltaTime);
            _kickTimer = Mathf.Max(0f, _kickTimer - Time.deltaTime);
            _actionCooldown = Mathf.Max(0f, _actionCooldown - Time.deltaTime);

            // Detect nearby ball
            DetectBall();

            // Handle stamina
            UpdateStamina();

            // Handle actions
            HandleActions();

            // Update animation
            UpdateAnimation();
        }

        private void FixedUpdate()
        {
            if (MatchManager.Instance != null && MatchManager.Instance.IsPaused) return;
            if (MatchManager.Instance != null && !IsMatchActive()) return;

            Move(_moveInput);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_hasBall && _nearbyBall != null)
            {
                // Place ball near the foot when running with ball
                if (_ballAttachmentPoint != null && _nearbyBall.transform.parent == null)
                {
                    Vector3 ballTarget = _ballAttachmentPoint.position + Vector3.forward * 0.3f + Vector3.up * -0.2f;
                    _nearbyBall.transform.position = Vector3.Lerp(
                        _nearbyBall.transform.position,
                        ballTarget,
                        Time.deltaTime * 10f
                    );
                }
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Moves the player in the direction of the given input vector.
        /// Handles acceleration, deceleration, rotation, and sprint speed.
        /// </summary>
        /// <param name="input">Normalised 2D input vector (x = lateral, y = vertical).</param>
        public void Move(Vector2 input)
        {
            Vector3 moveDirection = new Vector3(input.x, 0f, input.y).normalized;

            float targetSpeed = 0f;
            if (moveDirection.magnitude > 0.1f)
            {
                targetSpeed = _isSprinting && _stamina > 5f ? _sprintSpeed : _jogSpeed;
                _facingDirection = Vector3.Slerp(_facingDirection, moveDirection, Time.fixedDeltaTime * _rotationSpeed);
            }
            else
            {
                targetSpeed = 0f;
            }

            // Smooth acceleration / deceleration
            float accelerationRate = moveDirection.magnitude > 0.1f ? _acceleration : _deceleration;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, accelerationRate * Time.fixedDeltaTime);

            // Maintain ball velocity when dribbling
            if (_hasBall && _nearbyBall != null)
            {
                _nearbyBall.Velocity = moveDirection * (_currentSpeed * 0.5f);
            }

            // Apply movement
            Vector3 motion = _facingDirection * _currentSpeed;

            if (_movementMode == MovementMode.Rigidbody && _rb != null)
            {
                _rb.velocity = new Vector3(motion.x, _rb.velocity.y, motion.z);
                if (moveDirection.magnitude > 0.1f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(_facingDirection);
                    _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, targetRotation, Time.fixedDeltaTime * _rotationSpeed));
                }
            }
            else if (_charController != null)
            {
                motion.y = Physics.gravity.y * Time.fixedDeltaTime; // Simple gravity
                _charController.Move(motion * Time.fixedDeltaTime);
                if (moveDirection.magnitude > 0.1f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation,
                        Quaternion.LookRotation(_facingDirection), Time.fixedDeltaTime * _rotationSpeed);
                }
            }

            _moveVelocity = motion;
        }

        /// <summary>
        /// Performs a kick action on the ball if the player has possession or the ball is nearby.
        /// Applies a general kick with the given power and optional target direction.
        /// </summary>
        /// <param name="targetDirection">World-space direction to kick (uses facing direction if zero).</param>
        /// <param name="power">Kick power (0.0 - 1.0).</param>
        public void KickBall(Vector3 targetDirection, float power)
        {
            if (_kickTimer > 0f || _actionCooldown > 0f) return;

            BallController ball = GetTargetBall();
            if (ball == null) return;

            Vector3 direction = targetDirection.magnitude > 0.1f ? targetDirection.normalized : _facingDirection;
            ball.Kick(direction, power);
            _hasBall = false;
            _kickTimer = 0.4f;
            _actionCooldown = 0.2f;

            _animator.SetTrigger(_kickParam);
            OnPlayerKick?.Invoke(this, ball);
        }

        /// <summary>
        /// Performs a pass action. Sends the ball toward a target position with the specified power.
        /// </summary>
        /// <param name="targetPosition">World-space target for the pass.</param>
        /// <param name="power">Pass power (0.0 - 1.0).</param>
        public void PassBall(Vector3 targetPosition, float power)
        {
            if (_kickTimer > 0f || _actionCooldown > 0f) return;

            BallController ball = GetTargetBall();
            if (ball == null) return;

            ball.Pass(targetPosition, power);
            _hasBall = false;
            _kickTimer = 0.35f;
            _actionCooldown = 0.15f;

            _animator.SetTrigger(_passParam);
            OnPlayerPass?.Invoke(this, ball);
        }

        /// <summary>
        /// Performs a through ball — a pass directed into space ahead of a teammate.
        /// Uses higher speed and forward direction.
        /// </summary>
        /// <param name="targetPosition">Approximate target space for the through ball.</param>
        /// <param name="power">Pass power (0.0 - 1.0).</param>
        public void ThroughBall(Vector3 targetPosition, float power)
        {
            if (_kickTimer > 0f || _actionCooldown > 0f) return;

            BallController ball = GetTargetBall();
            if (ball == null) return;

            Vector3 direction = (targetPosition - transform.position).normalized;
            float speedMultiplier = _config != null ? _config.throughBallSpeedMultiplier : 1.3f;
            float adjustedPower = Mathf.Clamp01(power) * speedMultiplier;

            ball.Pass(targetPosition, adjustedPower);
            _hasBall = false;
            _kickTimer = 0.4f;
            _actionCooldown = 0.2f;

            _animator.SetTrigger(_passParam);
            OnPlayerPass?.Invoke(this, ball);
        }

        /// <summary>
        /// Performs a shot on goal toward the specified target.
        /// </summary>
        /// <param name="targetPosition">Target position (usually within the goal frame).</param>
        /// <param name="power">Shot power (0.0 - 1.0).</param>
        public void ShootBall(Vector3 targetPosition, float power)
        {
            if (_kickTimer > 0f || _actionCooldown > 0f) return;

            BallController ball = GetTargetBall();
            if (ball == null) return;

            ball.Shot(targetPosition, power);
            _hasBall = false;
            _kickTimer = 0.5f;
            _actionCooldown = 0.3f;

            _animator.SetTrigger(_shootParam);
            OnPlayerShoot?.Invoke(this, ball);
        }

        /// <summary>
        /// Performs a lob pass (chip) toward a target position.
        /// </summary>
        /// <param name="targetPosition">Target world-space position.</param>
        /// <param name="power">Lob power (0.0 - 1.0).</param>
        public void LobBall(Vector3 targetPosition, float power)
        {
            if (_kickTimer > 0f || _actionCooldown > 0f) return;

            BallController ball = GetTargetBall();
            if (ball == null) return;

            ball.Lob(targetPosition, power);
            _hasBall = false;
            _kickTimer = 0.45f;
            _actionCooldown = 0.25f;

            _animator.SetTrigger(_kickParam);
            OnPlayerPass?.Invoke(this, ball);
        }

        /// <summary>
        /// Attempts a tackle on the player with the ball within range.
        /// Success depends on timing, angle, and defender stats.
        /// </summary>
        public void Tackle()
        {
            if (_tackleCooldownTimer > 0f || _isTackling || _actionCooldown > 0f) return;

            _isTackling = true;
            _tackleCooldownTimer = _tackleCooldown;
            _actionCooldown = 0.5f;

            _animator.SetTrigger(_tackleParam);

            // Find nearest opponent with the ball
            PlayerController target = FindNearestBallCarrier();
            if (target != null && target.HasBall && Vector3.Distance(transform.position, target.transform.position) < _tackleRange)
            {
                // Successful tackle: dislodge the ball
                target.HasBall = false;
                target.OnBallLost?.Invoke(target);

                BallController ball = target._nearbyBall;
                if (ball != null)
                {
                    // Knock the ball away from the tackled player
                    Vector3 knockDirection = (target.transform.position - transform.position).normalized;
                    Vector3 deflectTarget = transform.position + knockDirection * 5f + Vector3.right * UnityEngine.Random.Range(-3f, 3f);
                    ball.Kick(knockDirection, 0.5f);
                }

                OnPlayerTackle?.Invoke(this);
            }

            // Invoke tackle end after animation
            Invoke(nameof(EndTackle), 0.5f);
        }

        /// <summary>
        /// Set the player's name identifier (used during team setup).
        /// </summary>
        public void SetPlayerIdentity(string name, int number)
        {
            _playerName = name;
            _shirtNumber = number;
        }

        /// <summary>
        /// Forcefully gives the ball to this player (e.g., after receiving a pass or picking up loose ball).
        /// </summary>
        public void AcquireBall(BallController ball)
        {
            if (ball == null) return;

            _hasBall = true;
            _nearbyBall = ball;
            ball.LastTouchPlayer = gameObject;

            // Slow ball velocity to simulate control
            ball.Velocity *= 0.3f;

            OnBallAcquired?.Invoke(this);
        }

        /// <summary>
        /// Releases the ball from this player's possession.
        /// </summary>
        public void ReleaseBall()
        {
            if (!_hasBall) return;

            _hasBall = false;
            OnBallLost?.Invoke(this);
        }

        /// <summary>
        /// Resets the player's stamina to full.
        /// </summary>
        public void ResetStamina()
        {
            _stamina = _staminaMax;
            OnStaminaChanged?.Invoke(this, _stamina);
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Detects if the ball is within pickup range and updates the _nearbyBall reference.
        /// </summary>
        private void DetectBall()
        {
            if (_hasBall) return;

            // Find all BallControllers in range
            Collider[] colliders = Physics.OverlapSphere(transform.position, _ballPickupRadius);
            float closestDist = float.MaxValue;
            BallController closest = null;

            foreach (Collider col in colliders)
            {
                BallController bc = col.GetComponent<BallController>();
                if (bc != null && bc.IsInPlay)
                {
                    float dist = Vector3.Distance(transform.position, col.transform.position);
                    if (dist < closestDist)
                    {
                        closestDist = dist;
                        closest = bc;
                    }
                }
            }

            _nearbyBall = closest;

            // Auto-pickup if close enough
            if (_nearbyBall != null && closestDist < _ballPickupRadius * 0.5f && !_isTackling && !_isKicking)
            {
                AcquireBall(_nearbyBall);
            }
            else if (_nearbyBall == null)
            {
                _hasBall = false;
            }
        }

        /// <summary>
        /// Gets the ball this player can act on: either possessed ball or nearby ball.
        /// </summary>
        private BallController GetTargetBall()
        {
            if (_hasBall && _nearbyBall != null) return _nearbyBall;

            // If no possession but ball is within kick range, try to kick it
            if (_nearbyBall != null && Vector3.Distance(transform.position, _nearbyBall.transform.position) < _ballKickRadius)
            {
                return _nearbyBall;
            }

            return null;
        }

        /// <summary>
        /// Handles player actions based on current input.
        /// </summary>
        private void HandleActions()
        {
            // Shooting
            if (InputManager.Instance.ShootPressed())
            {
                Vector3 goalCenter = new Vector3(0f, 1.5f, 48f); // Simplified: shoot toward goal
                ShootBall(goalCenter, 0.7f);
                return;
            }

            // Short pass
            if (InputManager.Instance.ShortPassPressed())
            {
                Vector3 passTarget = transform.position + _facingDirection * 10f;
                PassBall(passTarget, 0.6f);
                return;
            }

            // Through ball
            if (InputManager.Instance.ThroughBallPressed())
            {
                Vector3 throughTarget = transform.position + _facingDirection * 20f;
                ThroughBall(throughTarget, 0.7f);
                return;
            }

            // Lob pass
            if (InputManager.Instance.LobPassPressed())
            {
                Vector3 lobTarget = transform.position + _facingDirection * 20f + Vector3.up * 5f;
                LobBall(lobTarget, 0.6f);
                return;
            }

            // Slide tackle
            if (InputManager.Instance.SlideTacklePressed())
            {
                Tackle();
            }
        }

        /// <summary>
        /// Updates stamina based on sprinting state.
        /// </summary>
        private void UpdateStamina()
        {
            float previousStamina = _stamina;

            if (_isSprinting && _moveInput.magnitude > 0.1f)
            {
                _stamina = Mathf.Max(0f, _stamina - _sprintStaminaDrain * Time.deltaTime);
            }
            else
            {
                _stamina = Mathf.Min(_staminaMax, _stamina + _staminaRecoveryRate * Time.deltaTime);
            }

            if (Mathf.Abs(_stamina - previousStamina) > 1f)
            {
                OnStaminaChanged?.Invoke(this, _stamina);
            }
        }

        /// <summary>
        /// Finds the nearest opponent carrying the ball.
        /// </summary>
        private PlayerController FindNearestBallCarrier()
        {
            // Check all player colliders within tackle range
            Collider[] colliders = Physics.OverlapSphere(transform.position, _tackleRange);
            PlayerController nearest = null;
            float nearestDist = float.MaxValue;

            foreach (Collider col in colliders)
            {
                if (col.gameObject == gameObject) continue; // Skip self

                PlayerController pc = col.GetComponent<PlayerController>();
                if (pc != null && pc.HasBall)
                {
                    float dist = Vector3.Distance(transform.position, col.transform.position);
                    if (dist < nearestDist)
                    {
                        nearestDist = dist;
                        nearest = pc;
                    }
                }
            }

            return nearest;
        }

        /// <summary>
        /// Updates Animator parameters for movement and actions.
        /// </summary>
        private void UpdateAnimation()
        {
            if (_animator == null) return;

            _animator.SetFloat(_speedParam, _currentSpeed / _sprintSpeed);
            _animator.SetBool(_sprintParam, _isSprinting && _moveInput.magnitude > 0.1f);
            _animator.SetBool(_hasBallParam, _hasBall);
            _animator.SetBool("IsGrounded", true);
        }

        /// <summary>
        /// Ends the tackle animation state.
        /// </summary>
        private void EndTackle()
        {
            _isTackling = false;
        }

        /// <summary>
        /// Returns true if the match is in a state where player movement is allowed.
        /// </summary>
        private bool IsMatchActive()
        {
            if (MatchManager.Instance == null) return true; // Allow in training/practice
            MatchState state = MatchManager.Instance.CurrentState;
            return state == MatchState.FirstHalf
                || state == MatchState.SecondHalf
                || state == MatchState.ExtraTimeFirst
                || state == MatchState.ExtraTimeSecond
                || state == MatchState.KickOff
                || state == MatchState.PenaltyShootout;
        }

        #endregion

        #region Gizmos

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, _ballPickupRadius);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, _ballKickRadius);

            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, _tackleRange);
        }

        #endregion
    }
}
