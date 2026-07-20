using System;
using System.Collections.Generic;
using UnityEngine;
using LEK26.Core;
using LEK26.DataTypes;
using LEK26.Data.ScriptableObjects;

namespace LEK26.Managers
{
    /// <summary>
    /// Manages all in-match cameras: BroadcastTV (static wide-angle), DynamicFollow
    /// (smoothly follows play), Replay (orbits a point of interest), and GoalCelebration
    /// (close-up on goal scorer). Uses a programmatic Cinemachine-like approach with
    /// smooth interpolation, damping, and target tracking.
    /// </summary>
    public class CameraManager : MonoBehaviour
    {
        #region Camera Types

        public enum CameraType
        {
            BroadcastTV,
            DynamicFollow,
            Replay,
            GoalCelebration
        }

        [System.Serializable]
        public class CameraSetup
        {
            public string name;
            public Camera cam;
            public Transform pivot;          // Parent transform used for rotation/orbit
            public bool isActive;
            public float fieldOfView = 60f;
        }

        #endregion

        #region Properties

        [Header("Camera Setups")]
        [SerializeField] private CameraSetup _broadcastTV = new CameraSetup { name = "BroadcastTV", fieldOfView = 55f };
        [SerializeField] private CameraSetup _dynamicFollow = new CameraSetup { name = "DynamicFollow", fieldOfView = 65f };
        [SerializeField] private CameraSetup _replay = new CameraSetup { name = "Replay", fieldOfView = 50f };
        [SerializeField] private CameraSetup _goalCelebration = new CameraSetup { name = "GoalCelebration", fieldOfView = 45f };

        [Header("Follow Targets")]
        [SerializeField] private Transform _ballTransform;
        [SerializeField] private Transform _playerTransform;

        [Header("Broadcast Settings")]
        [SerializeField] private float _broadcastHeight = 15f;
        [SerializeField] private float _broadcastDistance = 25f;
        [SerializeField] private Vector3 _broadcastAngle = new Vector3(40f, 0f, 0f);

        [Header("Dynamic Follow Settings")]
        [SerializeField] private float _followHeight = 8f;
        [SerializeField] private float _followDistance = 10f;
        [SerializeField] private float _followSmoothTime = 0.3f;
        [SerializeField] private float _followRotationSmoothTime = 0.15f;
        [SerializeField] private float _followLookAhead = 3f;

        [Header("Replay Settings")]
        [SerializeField] private float _replayOrbitSpeed = 30f;
        [SerializeField] private float _replayDistance = 8f;
        [SerializeField] private float _replayHeight = 4f;
        [SerializeField] private float _replayDuration = 5f;

        [Header("Goal Celebration Settings")]
        [SerializeField] private float _celebrationDistance = 4f;
        [SerializeField] private float _celebrationHeight = 2.5f;
        [SerializeField] private float _celebrationSmoothTime = 0.2f;

        [Header("General")]
        [SerializeField] private bool _enableDebugLogs = true;

        // Internal state
        private CameraType _activeCameraType = CameraType.BroadcastTV;
        private Dictionary<CameraType, CameraSetup> _cameras;
        private Vector3 _dynamicVelocity;
        private float _dynamicRotationVelocity;
        private Vector3 _celebrationVelocity;
        private float _replayTimer;
        private Vector3 _replayFocusPoint;
        private float _replayOrbitAngle;
        private Action _onReplayComplete;
        private Action _onCelebrationComplete;
        private Transform _celebrationTarget;

        /// <summary>
        /// The currently active camera type.
        /// </summary>
        public CameraType ActiveCameraType => _activeCameraType;

        /// <summary>
        /// Reference to the active Camera component.
        /// </summary>
        public Camera ActiveCamera => GetActiveCamera();

        #endregion

        #region Events

        /// <summary>
        /// Fired when the active camera is switched to a new type.
        /// </summary>
        public static event Action<CameraType, CameraType> OnCameraSwitched;

        /// <summary>
        /// Fired when a replay sequence begins.
        /// </summary>
        public static event Action<float> OnReplayStarted;

        /// <summary>
        /// Fired when a replay sequence ends.
        /// </summary>
        public static event Action OnReplayEnded;

        /// <summary>
        /// Fired when a goal celebration camera sequence begins.
        /// </summary>
        public static event Action<Transform> OnGoalCelebrationStarted;

        /// <summary>
        /// Fired when the goal celebration camera ends.
        /// </summary>
        public static event Action OnGoalCelebrationEnded;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            InitializeCameras();
        }

        private void Start()
        {
            MatchConfigSO config = ServiceLocator.Get<MatchConfigSO>();
            if (config == null) config = GameManager.Instance.MatchConfig;

            if (config != null)
            {
                _broadcastHeight = config.broadcastCameraHeight;
                _broadcastDistance = config.broadcastCameraDistance;
                _followSmoothTime = config.dynamicFollowSmoothTime;
                _replayOrbitSpeed = config.replayCameraOrbitSpeed;
            }

            // Set initial camera
            SwitchToBroadcast();
        }

        private void LateUpdate()
        {
            if (_broadcastTV.cam == null && _dynamicFollow.cam == null) return;

            switch (_activeCameraType)
            {
                case CameraType.BroadcastTV:
                    UpdateBroadcastCamera();
                    break;

                case CameraType.DynamicFollow:
                    UpdateDynamicFollowCamera();
                    break;

                case CameraType.Replay:
                    UpdateReplayCamera();
                    break;

                case CameraType.GoalCelebration:
                    UpdateGoalCelebrationCamera();
                    break;
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Sets the ball transform for camera tracking.
        /// </summary>
        public void SetBallTransform(Transform ball)
        {
            _ballTransform = ball;
        }

        /// <summary>
        /// Sets the player transform for dynamic follow camera.
        /// </summary>
        public void SetPlayerTransform(Transform player)
        {
            _playerTransform = player;
        }

        /// <summary>
        /// Switches the active camera to BroadcastTV mode.
        /// Provides a wide, elevated view of the entire pitch, tracking the ball broadly.
        /// </summary>
        public void SwitchToBroadcast()
        {
            CameraType previous = _activeCameraType;
            _activeCameraType = CameraType.BroadcastTV;
            SetActiveCamera(_broadcastTV);
            OnCameraSwitched?.Invoke(previous, CameraType.BroadcastTV);

            if (_enableDebugLogs)
                Debug.Log("[CameraManager] Switched to BroadcastTV camera.");
        }

        /// <summary>
        /// Switches the active camera to DynamicFollow mode.
        /// Smoothly tracks the player or ball from a dynamic third-person perspective.
        /// </summary>
        public void SwitchToDynamic()
        {
            CameraType previous = _activeCameraType;
            _activeCameraType = CameraType.DynamicFollow;
            SetActiveCamera(_dynamicFollow);

            // Initialize velocity for smooth damping
            if (_dynamicFollow.cam != null)
            {
                _dynamicVelocity = Vector3.zero;
            }

            OnCameraSwitched?.Invoke(previous, CameraType.DynamicFollow);

            if (_enableDebugLogs)
                Debug.Log("[CameraManager] Switched to DynamicFollow camera.");
        }

        /// <summary>
        /// Starts a replay camera sequence at the specified position.
        /// The camera orbits the point for the configured duration, then optionally calls back.
        /// </summary>
        /// <param name="position">World-space point of interest to orbit around.</param>
        /// <param name="onComplete">Optional callback invoked when replay finishes.</param>
        public void StartReplay(Vector3 position, Action onComplete = null)
        {
            CameraType previous = _activeCameraType;
            _activeCameraType = CameraType.Replay;
            SetActiveCamera(_replay);

            _replayFocusPoint = position;
            _replayTimer = 0f;
            _replayOrbitAngle = 0f;
            _onReplayComplete = onComplete;

            OnCameraSwitched?.Invoke(previous, CameraType.Replay);
            OnReplayStarted?.Invoke(_replayDuration);

            if (_enableDebugLogs)
                Debug.Log($"[CameraManager] Replay started at {position}.");
        }

        /// <summary>
        /// Starts a goal celebration camera focused on the specified target (scorer).
        /// The camera zooms in and follows the player celebrating.
        /// </summary>
        /// <param name="target">Transform of the goal scorer or celebration focus.</param>
        /// <param name="onComplete">Optional callback invoked when celebration sequence ends.</param>
        public void StartGoalCelebration(Transform target, Action onComplete = null)
        {
            if (target == null)
            {
                Debug.LogWarning("[CameraManager] Cannot start goal celebration: target is null.");
                return;
            }

            CameraType previous = _activeCameraType;
            _activeCameraType = CameraType.GoalCelebration;
            SetActiveCamera(_goalCelebration);

            _celebrationTarget = target;
            _celebrationVelocity = Vector3.zero;
            _onCelebrationComplete = onComplete;

            OnCameraSwitched?.Invoke(previous, CameraType.GoalCelebration);
            OnGoalCelebrationStarted?.Invoke(target);

            if (_enableDebugLogs)
                Debug.Log($"[CameraManager] Goal celebration started for {target.name}.");
        }

        /// <summary>
        /// Ends the goal celebration camera and returns to the default BroadcastTV view.
        /// </summary>
        public void EndGoalCelebration()
        {
            if (_activeCameraType != CameraType.GoalCelebration) return;

            _onCelebrationComplete?.Invoke();
            _onCelebrationComplete = null;
            SwitchToBroadcast();
            OnGoalCelebrationEnded?.Invoke();
        }

        /// <summary>
        /// Stops the replay camera early and returns to BroadcastTV.
        /// </summary>
        public void StopReplay()
        {
            if (_activeCameraType != CameraType.Replay) return;

            _onReplayComplete?.Invoke();
            _onReplayComplete = null;
            SwitchToBroadcast();
            OnReplayEnded?.Invoke();
        }

        /// <summary>
        /// Gets the Camera component of the currently active camera.
        /// </summary>
        public Camera GetActiveCamera()
        {
            return _activeCameraType switch
            {
                CameraType.BroadcastTV => _broadcastTV.cam,
                CameraType.DynamicFollow => _dynamicFollow.cam,
                CameraType.Replay => _replay.cam,
                CameraType.GoalCelebration => _goalCelebration.cam,
                _ => _broadcastTV.cam
            };
        }

        /// <summary>
        /// Registers external camera GameObjects with the manager.
        /// If cameras are not assigned in the inspector, they can be registered at runtime.
        /// </summary>
        public void RegisterCamera(CameraType type, Camera camera, Transform pivot = null)
        {
            CameraSetup setup = GetSetup(type);
            if (setup != null)
            {
                setup.cam = camera;
                setup.pivot = pivot != null ? pivot : camera.transform.parent ?? camera.transform;
            }
        }

        #endregion

        #region Camera Updates

        /// <summary>
        /// Updates the BroadcastTV camera: static elevated position looking down at the pitch centre
        /// or at the ball's current XZ position.
        /// </summary>
        private void UpdateBroadcastCamera()
        {
            if (_broadcastTV.cam == null) return;

            // Track ball position in XZ for horizontal panning
            Vector3 targetPosition = Vector3.zero;
            if (_ballTransform != null)
            {
                targetPosition = new Vector3(_ballTransform.position.x, 0f, _ballTransform.position.z);
            }

            // Broadcast position: elevated above the pitch
            Vector3 broadcastPos = targetPosition + Vector3.up * _broadcastHeight + Vector3.back * _broadcastDistance;
            _broadcastTV.cam.transform.position = broadcastPos;

            // Look at the pitch / ball position with a slight forward tilt
            Vector3 lookTarget = targetPosition + Vector3.forward * 5f; // Look slightly ahead
            _broadcastTV.cam.transform.LookAt(lookTarget);

            // Apply field of view
            _broadcastTV.cam.fieldOfView = Mathf.Lerp(_broadcastTV.cam.fieldOfView, _broadcastTV.fieldOfView, Time.deltaTime * 2f);
        }

        /// <summary>
        /// Updates the DynamicFollow camera: smoothly tracks the player or ball from behind
        /// with configurable height, distance, and look-ahead.
        /// </summary>
        private void UpdateDynamicFollowCamera()
        {
            if (_dynamicFollow.cam == null) return;

            // Determine follow target
            Transform followTarget = _playerTransform ?? _ballTransform;
            if (followTarget == null) return;

            Vector3 targetPosition = followTarget.position;
            Vector3 targetForward = followTarget.forward;

            // Calculate desired camera position behind and above the target
            Vector3 desiredPosition = targetPosition
                - targetForward * _followDistance
                + Vector3.up * _followHeight
                + targetForward * _followLookAhead; // Look-ahead offset

            // Smoothly interpolate position
            Vector3 smoothedPosition = Vector3.SmoothDamp(
                _dynamicFollow.cam.transform.position,
                desiredPosition,
                ref _dynamicVelocity,
                _followSmoothTime
            );

            _dynamicFollow.cam.transform.position = smoothedPosition;

            // Look at the target
            _dynamicFollow.cam.transform.LookAt(targetPosition + Vector3.up * 1.5f);

            // Smooth field of view
            _dynamicFollow.cam.fieldOfView = Mathf.Lerp(
                _dynamicFollow.cam.fieldOfView,
                _dynamicFollow.fieldOfView,
                Time.deltaTime * 2f
            );
        }

        /// <summary>
        /// Updates the Replay camera: orbits around a fixed point of interest.
        /// Auto-ends after the configured duration.
        /// </summary>
        private void UpdateReplayCamera()
        {
            if (_replay.cam == null) return;

            _replayTimer += Time.deltaTime;

            // Orbit angle increases over time
            _replayOrbitAngle += _replayOrbitSpeed * Time.deltaTime;

            // Calculate orbit position
            float rad = _replayOrbitAngle * Mathf.Deg2Rad;
            Vector3 orbitOffset = new Vector3(
                Mathf.Sin(rad) * _replayDistance,
                _replayHeight,
                Mathf.Cos(rad) * _replayDistance
            );

            Vector3 orbitPosition = _replayFocusPoint + orbitOffset;
            _replay.cam.transform.position = orbitPosition;
            _replay.cam.transform.LookAt(_replayFocusPoint);

            // Field of view
            _replay.cam.fieldOfView = Mathf.Lerp(
                _replay.cam.fieldOfView,
                _replay.fieldOfView,
                Time.deltaTime * 3f
            );

            // Auto-end replay after duration
            if (_replayTimer >= _replayDuration)
            {
                StopReplay();
            }
        }

        /// <summary>
        /// Updates the GoalCelebration camera: follows the celebrating player at close range.
        /// </summary>
        private void UpdateGoalCelebrationCamera()
        {
            if (_goalCelebration.cam == null || _celebrationTarget == null) return;

            Vector3 targetPos = _celebrationTarget.position;

            // Calculate position behind and above the target, relative to their facing direction
            Vector3 desiredPos = targetPos
                - _celebrationTarget.forward * _celebrationDistance
                + Vector3.up * _celebrationHeight;

            // Smooth follow
            Vector3 smoothedPos = Vector3.SmoothDamp(
                _goalCelebration.cam.transform.position,
                desiredPos,
                ref _celebrationVelocity,
                _celebrationSmoothTime
            );

            _goalCelebration.cam.transform.position = smoothedPos;
            _goalCelebration.cam.transform.LookAt(targetPos + Vector3.up * 1.2f);

            // Narrow field of view for a cinematic close-up feel
            _goalCelebration.cam.fieldOfView = Mathf.Lerp(
                _goalCelebration.cam.fieldOfView,
                _goalCelebration.fieldOfView,
                Time.deltaTime * 3f
            );
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Initialises the camera dictionary and validates setups.
        /// </summary>
        private void InitializeCameras()
        {
            _cameras = new Dictionary<CameraType, CameraSetup>
            {
                { CameraType.BroadcastTV, _broadcastTV },
                { CameraType.DynamicFollow, _dynamicFollow },
                { CameraType.Replay, _replay },
                { CameraType.GoalCelebration, _goalCelebration }
            };

            foreach (var kvp in _cameras)
            {
                CameraSetup setup = kvp.Value;
                if (setup.cam != null)
                {
                    setup.cam.enabled = false;
                    if (setup.pivot == null)
                    {
                        setup.pivot = setup.cam.transform.parent ?? setup.cam.transform;
                    }
                }
                else if (_enableDebugLogs)
                {
                    Debug.LogWarning($"[CameraManager] Camera '{kvp.Key}' is not assigned.");
                }
            }
        }

        /// <summary>
        /// Enables only the specified camera setup and disables all others.
        /// </summary>
        private void SetActiveCamera(CameraSetup activeSetup)
        {
            foreach (var kvp in _cameras)
            {
                CameraSetup setup = kvp.Value;
                if (setup.cam != null)
                {
                    setup.isActive = setup == activeSetup;
                    setup.cam.enabled = setup.isActive;
                }
            }
        }

        /// <summary>
        /// Gets the CameraSetup for a given CameraType.
        /// </summary>
        private CameraSetup GetSetup(CameraType type)
        {
            return type switch
            {
                CameraType.BroadcastTV => _broadcastTV,
                CameraType.DynamicFollow => _dynamicFollow,
                CameraType.Replay => _replay,
                CameraType.GoalCelebration => _goalCelebration,
                _ => null
            };
        }

        #endregion
    }
}
