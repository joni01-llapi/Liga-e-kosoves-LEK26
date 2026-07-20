using System;
using System.Collections.Generic;
using UnityEngine;
using LEK26.Core;
using LEK26.DataTypes;
using LEK26.Data.ScriptableObjects;
using LEK26.Managers;

namespace LEK26.Gameplay
{
    /// <summary>
    /// Controls the physics-driven behaviour of the football on the pitch.
    /// Handles kicking, passing, shooting, lobbing, resetting the ball,
    /// and detecting out-of-play conditions (throw-in, goal kick, corner, goal).
    /// Attaches to the ball GameObject and requires a Rigidbody.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BallController : MonoBehaviour
    {
        #region Components

        private Rigidbody _rb;
        private SphereCollider _sphereCollider;
        private TrailRenderer _trailRenderer;

        #endregion

        #region Properties

        [Header("Ball State")]
        [SerializeField] private Vector3 _velocity;
        [SerializeField] private bool _isInPlay;
        [SerializeField] private GameObject _lastTouchPlayer;
        [SerializeField] private bool _isGoalKick;
        [SerializeField] private bool _isCorner;
        [SerializeField] private bool _isThrowIn;
        [SerializeField] private bool _isGoalScored;

        [Header("Settings")]
        [SerializeField] private float _maxVelocity = 50f;
        [SerializeField] private float _groundFrictionFactor = 0.985f;
        [SerializeField] private float _airFrictionFactor = 0.999f;
        [SerializeField] private float _bounceFactor = 0.7f;
        [SerializeField] private float _gravityScale = 1f;
        [SerializeField] private float _spinFactor = 0.1f;
        [SerializeField] private float _outOfPlayYThreshold = -0.5f;

        /// <summary>
        /// Current velocity of the ball in world space.
        /// </summary>
        public Vector3 Velocity
        {
            get => _rb != null ? _rb.velocity : _velocity;
            set
            {
                if (_rb != null) _rb.velocity = value;
                _velocity = value;
            }
        }

        /// <summary>
        /// Whether the ball is currently in active play.
        /// </summary>
        public bool IsInPlay
        {
            get => _isInPlay;
            set => _isInPlay = value;
        }

        /// <summary>
        /// Reference to the last player GameObject that touched the ball.
        /// </summary>
        public GameObject LastTouchPlayer
        {
            get => _lastTouchPlayer;
            set => _lastTouchPlayer = value;
        }

        /// <summary>
        /// Current spin angular velocity applied to the ball for visual curves.
        /// </summary>
        public Vector3 Spin { get; set; }

        /// <summary>
        /// Returns true if the ball is on the ground (vertical speed near zero).
        /// </summary>
        public bool IsGrounded => Mathf.Abs(_rb.velocity.y) < 0.1f && Mathf.Abs(transform.position.y - 0.22f) < 0.05f;

        /// <summary>
        /// Returns the current speed of the ball in units/second.
        /// </summary>
        public float Speed => _rb.velocity.magnitude;

        #endregion

        #region Events

        /// <summary>
        /// Fired when the ball crosses the goal line (goal scored).
        /// Provides position, last touch, and whether it was home or away goal.
        /// </summary>
        public static event Action<Vector3, GameObject, bool> OnGoalScored;

        /// <summary>
        /// Fired when the ball goes out of play for a throw-in.
        /// Provides position and the team that last touched it.
        /// </summary>
        public static event Action<Vector3, GameObject> OnThrowIn;

        /// <summary>
        /// Fired when the ball goes out of play for a goal kick.
        /// </summary>
        public static event Action OnGoalKick;

        /// <summary>
        /// Fired when the ball goes out of play for a corner kick.
        /// Provides position and the team that last touched it.
        /// </summary>
        public static event Action<Vector3, GameObject> OnCornerKick;

        /// <summary>
        /// Fired when the ball makes contact with any collider.
        /// Provides contact point, relative velocity, and other collider.
        /// </summary>
        public static event Action<Vector3, Vector3, Collider> OnBallContact;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _sphereCollider = GetComponent<SphereCollider>();
            _trailRenderer = GetComponent<TrailRenderer>();

            if (_rb == null)
            {
                _rb = gameObject.AddComponent<Rigidbody>();
            }

            // Configure Rigidbody for football physics
            _rb.mass = 0.43f;       // Standard football mass ~430g
            _rb.drag = 0f;          // We handle friction manually for responsiveness
            _rb.angularDrag = 0.5f;
            _rb.useGravity = true;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.constraints = RigidbodyConstraints.None;

            _isInPlay = false;
            _velocity = Vector3.zero;
        }

        private void FixedUpdate()
        {
            if (!_isInPlay)
            {
                // When not in play, gradually stop ball
                _rb.velocity = Vector3.Lerp(_rb.velocity, Vector3.zero, Time.fixedDeltaTime * 5f);
                return;
            }

            ApplyFriction();
            ApplySpin();
            ClampVelocity();
            DetectOutOfPlay();

            _velocity = _rb.velocity;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_isInPlay) return;

            Vector3 contactPoint = collision.contacts.Length > 0 ? collision.contacts[0].point : transform.position;
            Vector3 relativeVelocity = collision.relativeVelocity;

            OnBallContact?.Invoke(contactPoint, relativeVelocity, collision.collider);

            // Check for player contact
            if (collision.collider.CompareTag("Player"))
            {
                _lastTouchPlayer = collision.collider.gameObject;

                // Apply slight deflection based on player mass / collision force
                Vector3 deflection = relativeVelocity * 0.05f;
                deflection.y = 0f;
                _rb.velocity += deflection;
            }

            // Check for goal collision
            if (collision.collider.CompareTag("GoalNet"))
            {
                _rb.velocity *= 0.3f; // Dampen in net
            }

            // Check for crossbar / post
            if (collision.collider.CompareTag("GoalFrame"))
            {
                Vector3 bounceBack = Vector3.Reflect(_rb.velocity.normalized, collision.contacts[0].normal);
                _rb.velocity = bounceBack * (_rb.velocity.magnitude * _bounceFactor);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_isInPlay) return;

            // Goal detection
            if (other.CompareTag("GoalArea"))
            {
                if (_lastTouchPlayer != null)
                {
                    bool isHomeGoal = other.CompareTag("HomeGoal");
                    _isGoalScored = true;
                    _isInPlay = false;
                    _rb.velocity = Vector3.zero;
                    OnGoalScored?.Invoke(transform.position, _lastTouchPlayer, isHomeGoal);
                }
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Applies an immediate kick force to the ball in the specified direction with the given power.
        /// Power is normalised internally (0.0 - 1.0 maps to min-max kick speed).
        /// </summary>
        /// <param name="direction">Normalised direction vector for the kick.</param>
        /// <param name="power">Kick power ranging from 0 (tap) to 1 (full power).</param>
        public void Kick(Vector3 direction, float power)
        {
            if (!_isInPlay) return;
            if (direction == Vector3.zero) return;

            float clampedPower = Mathf.Clamp01(power);
            float kickForce = Mathf.Lerp(5f, 40f, clampedPower);

            Vector3 force = direction.normalized * kickForce;

            // Add slight upward component for realistic kicking
            if (direction.y >= 0f)
            {
                force.y = Mathf.Lerp(0.5f, 3f, clampedPower);
            }

            _rb.velocity = force;
            ApplyVisualSpin(direction, clampedPower);
        }

        /// <summary>
        /// Performs a grounded pass toward a target world position with the given power.
        /// The ball travels along the ground with minimal airtime.
        /// </summary>
        /// <param name="target">World-space target position for the pass.</param>
        /// <param name="power">Pass power (0.0 - 1.0).</param>
        public void Pass(Vector3 target, float power)
        {
            if (!_isInPlay) return;

            Vector3 direction = (target - transform.position).normalized;
            direction.y = 0f;

            float clampedPower = Mathf.Clamp01(power);
            float passSpeed = _config != null ? _config.passSpeed : 25f;
            float speed = Mathf.Lerp(passSpeed * 0.5f, passSpeed, clampedPower);

            _rb.velocity = direction * speed;
            _rb.velocity = new Vector3(_rb.velocity.x, 0.2f, _rb.velocity.z); // Slight lift for realism
        }

        /// <summary>
        /// Performs a lobbed pass or cross toward a target position with an arc.
        /// </summary>
        /// <param name="target">World-space target position.</param>
        /// <param name="power">Lob power (0.0 - 1.0).</param>
        public void Lob(Vector3 target, float power)
        {
            if (!_isInPlay) return;

            Vector3 direction = (target - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target);

            float clampedPower = Mathf.Clamp01(power);
            float lobFactor = _config != null ? _config.lobPassFactor : 1.5f;
            float baseSpeed = Mathf.Lerp(10f, 30f, clampedPower);
            float heightArc = Mathf.Lerp(2f, 12f, clampedPower) * Mathf.Clamp01(distance / 60f);

            Vector3 velocity = direction * baseSpeed;
            velocity.y = heightArc;

            _rb.velocity = velocity;
        }

        /// <summary>
        /// Performs a shot on goal with the given target position and power.
        /// Applies appropriate velocity, lift, and optional spin.
        /// </summary>
        /// <param name="target">Target position (typically the goal centre or a corner).</param>
        /// <param name="power">Shot power (0.0 - 1.0).</param>
        public void Shot(Vector3 target, float power)
        {
            if (!_isInPlay) return;

            Vector3 direction = (target - transform.position).normalized;
            float clampedPower = Mathf.Clamp01(power);

            float shotMultiplier = _config != null ? _config.shotPowerMultiplier : 1.2f;
            float shotSpeed = Mathf.Lerp(10f, 45f, clampedPower) * shotMultiplier;

            // Add lift for rising shots
            float lift = Mathf.Lerp(0.3f, 2.5f, clampedPower);

            _rb.velocity = direction * shotSpeed;
            _rb.velocity = new Vector3(_rb.velocity.x, lift, _rb.velocity.z);

            // Add spin for curved shots (more spin at higher power)
            if (clampedPower > 0.5f)
            {
                float spinAmount = (clampedPower - 0.5f) * 15f;
                Vector3 spinAxis = Vector3.Cross(Vector3.up, direction).normalized;
                _rb.angularVelocity = spinAxis * spinAmount;
            }
        }

        /// <summary>
        /// Resets the ball to a specified position and zeros all velocity.
        /// Sets IsInPlay to false until kick-off or restart.
        /// </summary>
        /// <param name="position">World-space position to place the ball.</param>
        public void ResetBall(Vector3 position)
        {
            transform.position = position;
            _rb.velocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _velocity = Vector3.zero;
            _isInPlay = false;
            _isGoalScored = false;
            _isGoalKick = false;
            _isCorner = false;
            _isThrowIn = false;

            if (_trailRenderer != null)
            {
                _trailRenderer.Clear();
            }
        }

        /// <summary>
        /// Sets the ball into play, typically called after kick-off or set piece.
        /// </summary>
        public void SetInPlay()
        {
            _isInPlay = true;
        }

        /// <summary>
        /// Stops the ball completely (e.g., for free kicks, goal kicks, goalkeeper pick-up).
        /// </summary>
        public void StopBall()
        {
            _rb.velocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _velocity = Vector3.zero;
        }

        /// <summary>
        /// Puts the ball at the centre spot and sets it for kick-off.
        /// </summary>
        public void SetForKickOff()
        {
            ResetBall(new Vector3(0f, 0.22f, 0f));
            _isInPlay = true;
        }

        #endregion

        #region Physics Simulation

        /// <summary>
        /// Applies ground and air friction to gradually slow the ball.
        /// Uses config values if available, otherwise sensible defaults.
        /// </summary>
        private void ApplyFriction()
        {
            Vector3 velocity = _rb.velocity;
            float friction = _isGrounded || Mathf.Abs(velocity.y) < 0.5f
                ? (_config != null ? _config.ballFriction : _groundFrictionFactor)
                : _airFrictionFactor;

            // Apply weather modifier
            if (_config != null && _config.enableWeatherEffects)
            {
                friction *= _config.rainBallFrictionMultiplier;
            }

            velocity.x *= Mathf.Pow(friction, Time.fixedDeltaTime * 60f);
            velocity.z *= Mathf.Pow(friction, Time.fixedDeltaTime * 60f);

            _rb.velocity = velocity;
        }

        /// <summary>
        /// Applies angular velocity (spin) to the ball for visual curve effects.
        /// </summary>
        private void ApplySpin()
        {
            if (_rb.angularVelocity.magnitude > 0.1f)
            {
                // Spin creates a Magnus-effect lateral force
                Vector3 spinForce = Vector3.Cross(_rb.angularVelocity, _rb.velocity) * _spinFactor;
                _rb.AddForce(spinForce, ForceMode.Force);
            }
        }

        /// <summary>
        /// Applies visual spin to the ball model based on kick direction and power.
        /// </summary>
        private void ApplyVisualSpin(Vector3 direction, float power)
        {
            Vector3 spinAxis = Vector3.Cross(Vector3.up, direction).normalized;
            float spinMagnitude = Mathf.Lerp(1f, 10f, power);
            _rb.angularVelocity = spinAxis * spinMagnitude;
        }

        /// <summary>
        /// Clamps ball velocity to prevent unrealistic speeds.
        /// </summary>
        private void ClampVelocity()
        {
            if (_rb.velocity.magnitude > _maxVelocity)
            {
                _rb.velocity = _rb.velocity.normalized * _maxVelocity;
            }
        }

        /// <summary>
        /// Detects when the ball leaves the pitch and raises appropriate events.
        /// Uses predefined pitch boundary dimensions.
        /// </summary>
        private void DetectOutOfPlay()
        {
            if (!_isInPlay) return;
            if (_isGoalScored) return;

            Vector3 pos = transform.position;

            // Pitch dimensions: ~105m x ~68m (standard FIFA)
            const float pitchHalfLength = 52.5f;
            const float pitchHalfWidth = 34f;
            const float goalLineTolerance = 0.5f;

            // Out of bounds vertically (ball rolling off the pitch into void)
            if (pos.y < _outOfPlayYThreshold)
            {
                _isInPlay = false;
                _rb.velocity = Vector3.zero;

                // Treat as out of play — estimate which side
                HandleOutOfBounds(pos);
                return;
            }

            // Side line (touch line) out of bounds -> throw-in
            if (Mathf.Abs(pos.x) > pitchHalfWidth + goalLineTolerance)
            {
                _isInPlay = false;
                _rb.velocity = Vector3.zero;
                _isThrowIn = true;
                OnThrowIn?.Invoke(pos, _lastTouchPlayer);
                return;
            }

            // Goal line out of bounds
            if (Mathf.Abs(pos.z) > pitchHalfLength + goalLineTolerance)
            {
                _isInPlay = false;
                _rb.velocity = Vector3.zero;

                bool attackingDirection = pos.z > 0f; // Assuming positive Z is attacking direction for one team

                // Check which team last touched to decide goal kick vs corner
                if (_lastTouchPlayer != null)
                {
                    string lastTeamTag = _lastTouchPlayer.tag;

                    // If the attacking team kicks it past the defending team's goal line -> goal kick for defense
                    // If the defending team kicks it past their own goal line -> corner for attacking team
                    // Simplified: use the team tag to determine
                    if (ShouldBeCorner(pos, lastTeamTag))
                    {
                        _isCorner = true;
                        OnCornerKick?.Invoke(pos, _lastTouchPlayer);
                    }
                    else
                    {
                        _isGoalKick = true;
                        OnGoalKick?.Invoke();
                    }
                }
                else
                {
                    // No last touch — default to goal kick
                    _isGoalKick = true;
                    OnGoalKick?.Invoke();
                }
            }
        }

        /// <summary>
        /// Determines whether the out-of-bounds scenario should be a corner kick.
        /// The team that last touched determines attribution: if the defending team
        /// kicked it behind their own goal line, it is a corner for the attacking team.
        /// </summary>
        private bool ShouldBeCorner(Vector3 ballPos, string lastTeamTag)
        {
            // Positive Z is one team's attacking end, negative is the other's.
            // If the ball goes out past positive Z and the team tagged "Defending" last touched it -> corner for attackers
            // This is a simplified heuristic; real implementation uses team-side tracking.
            bool isAttackingEnd = ballPos.z > 0f;
            bool lastTouchIsAttacker = lastTeamTag == "AttackingTeam";

            return (isAttackingEnd && !lastTouchIsAttacker) || (!isAttackingEnd && lastTouchIsAttacker);
        }

        /// <summary>
        /// Handles the ball falling out of the world vertically.
        /// Estimates where it went out based on last known position.
        /// </summary>
        private void HandleOutOfBounds(Vector3 lastKnownPos)
        {
            // Reset to a reasonable position on the pitch
            Vector3 resetPos = new Vector3(
                Mathf.Clamp(lastKnownPos.x, -30f, 30f),
                0.22f,
                Mathf.Clamp(lastKnownPos.z, -45f, 45f)
            );
            ResetBall(resetPos);
        }

        #endregion

        #region Utility

        private MatchConfigSO _config;

        private void Start()
        {
            _config = ServiceLocator.Get<MatchConfigSO>();
            if (_config == null)
            {
                _config = GameManager.Instance.MatchConfig;
            }
        }

        /// <summary>
        /// Calculates where the ball will land given current velocity,
        /// ignoring friction and spin (straight-line projectile).
        /// </summary>
        public Vector3 PredictLandingPosition()
        {
            Vector3 velocity = _rb.velocity;
            Vector3 pos = transform.position;

            // Simple kinematic: time to hit ground y=0
            float timeToGround = (-velocity.y + Mathf.Sqrt(velocity.y * velocity.y - 2f * Physics.gravity.y * pos.y)) / Physics.gravity.y;
            if (float.IsNaN(timeToGround) || timeToGround < 0f) timeToGround = 0.5f;

            return pos + velocity * timeToGround + 0.5f * Physics.gravity * (timeToGround * timeToGround);
        }

        /// <summary>
        /// Calculates the distance the ball will travel based on current speed and friction.
        /// </summary>
        public float EstimateTravelDistance()
        {
            float speed = _rb.velocity.magnitude;
            float friction = _isGrounded ? _groundFrictionFactor : _airFrictionFactor;

            if (speed < 0.1f) return 0f;
            return speed / (1f - friction);
        }

        private void OnDestroy()
        {
            _rb = null;
        }

        #endregion
    }
}
