using UnityEngine;
using UnityEngine.Events;
using LEK26.Core;

namespace LEK26.InputSystem
{
    /// <summary>
    /// Handles all keyboard input for the game using the specified control scheme.
    /// Provides both polling and event-based input access.
    /// Maps physical keys to game actions for flexibility and rebinding support.
    /// </summary>
    public class InputManager : MonoBehaviour
    {
        #region Singleton
        private static InputManager _instance;
        public static InputManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("[InputManager]");
                    _instance = go.AddComponent<InputManager>();
                    DontDestroyOnLoad(go);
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
            DontDestroyOnLoad(gameObject);

            // Set default key bindings
            SetDefaultBindings();
        }
        #endregion

        #region Key Bindings
        [System.Serializable]
        public class KeyBindings
        {
            // Movement
            public KeyCode moveUp = KeyCode.W;
            public KeyCode moveDown = KeyCode.S;
            public KeyCode moveLeft = KeyCode.A;
            public KeyCode moveRight = KeyCode.D;

            // Actions
            public KeyCode sprint = KeyCode.LeftShift;
            public KeyCode shoot = KeyCode.Space;
            public KeyCode shortPass = KeyCode.LeftControl;
            public KeyCode throughBall = KeyCode.LeftAlt;
            public KeyCode switchPlayer = KeyCode.Q;
            public KeyCode callTeammate = KeyCode.E;
            public KeyCode skillMove = KeyCode.F;
            public KeyCode lobPass = KeyCode.R;
            public KeyCode shieldBall = KeyCode.C;
            public KeyCode slideTackle = KeyCode.V;
            public KeyCode goalkeeperRush = KeyCode.G;
            public KeyCode pause = KeyCode.Escape;

            // Menu navigation
            public KeyCode confirm = KeyCode.Return;
            public KeyCode cancel = KeyCode.Backspace;
            public KeyCode menuUp = KeyCode.UpArrow;
            public KeyCode menuDown = KeyCode.DownArrow;
            public KeyCode menuLeft = KeyCode.LeftArrow;
            public KeyCode menuRight = KeyCode.RightArrow;
            public KeyCode tabLeft = KeyCode.Q;
            public KeyCode tabRight = KeyCode.E;
        }

        [Header("Key Bindings")]
        [SerializeField] private KeyBindings _bindings = new KeyBindings();
        public KeyBindings Bindings => _bindings;

        /// <summary>
        /// Sets the default keyboard bindings as specified in requirements.
        /// </summary>
        public void SetDefaultBindings()
        {
            _bindings = new KeyBindings();
        }

        /// <summary>
        /// Updates a specific key binding.
        /// </summary>
        public void SetBinding(string actionName, KeyCode newKey)
        {
            var field = typeof(KeyBindings).GetField(actionName);
            if (field != null)
            {
                field.SetValue(_bindings, newKey);
                SaveBindings();
            }
        }

        /// <summary>
        /// Saves bindings to PlayerPrefs for persistence.
        /// </summary>
        public void SaveBindings()
        {
            var fields = typeof(KeyBindings).GetFields();
            foreach (var field in fields)
            {
                KeyCode key = (KeyCode)field.GetValue(_bindings);
                PlayerPrefs.SetInt("Input_" + field.Name, (int)key);
            }
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Loads saved bindings from PlayerPrefs.
        /// </summary>
        public void LoadBindings()
        {
            var fields = typeof(KeyBindings).GetFields();
            foreach (var field in fields)
            {
                string key = "Input_" + field.Name;
                if (PlayerPrefs.HasKey(key))
                {
                    KeyCode savedKey = (KeyCode)PlayerPrefs.GetInt(key);
                    field.SetValue(_bindings, savedKey);
                }
            }
        }

        /// <summary>
        /// Resets all bindings to defaults.
        /// </summary>
        public void ResetToDefaults()
        {
            SetDefaultBindings();
            SaveBindings();
        }
        #endregion

        #region Movement Input (Analog-style from keyboard)
        /// <summary>
        /// Returns a normalized movement vector based on WASD keys.
        /// </summary>
        public Vector2 GetMovementInput()
        {
            float x = 0f, y = 0f;
            if (Input.GetKey(_bindings.moveRight)) x += 1f;
            if (Input.GetKey(_bindings.moveLeft)) x -= 1f;
            if (Input.GetKey(_bindings.moveUp)) y += 1f;
            if (Input.GetKey(_bindings.moveDown)) y -= 1f;
            return new Vector2(x, y).normalized;
        }

        /// <summary>
        /// Returns raw (unnormalized) movement for 8-direction precision.
        /// </summary>
        public Vector2 GetRawMovementInput()
        {
            float x = 0f, y = 0f;
            if (Input.GetKey(_bindings.moveRight)) x += 1f;
            if (Input.GetKey(_bindings.moveLeft)) x -= 1f;
            if (Input.GetKey(_bindings.moveUp)) y += 1f;
            if (Input.GetKey(_bindings.moveDown)) y -= 1f;
            return new Vector2(x, y);
        }
        #endregion

        #region Action Checks
        // Sprint
        public bool IsSprinting() => Input.GetKey(_bindings.sprint);
        public bool SprintPressed() => Input.GetKeyDown(_bindings.sprint);
        public bool SprintReleased() => Input.GetKeyUp(_bindings.sprint);

        // Shoot
        public bool IsShooting() => Input.GetKey(_bindings.shoot);
        public bool ShootPressed() => Input.GetKeyDown(_bindings.shoot);
        public bool ShootReleased() => Input.GetKeyUp(_bindings.shoot);

        // Short Pass
        public bool IsShortPassing() => Input.GetKey(_bindings.shortPass);
        public bool ShortPassPressed() => Input.GetKeyDown(_bindings.shortPass);

        // Through Ball
        public bool IsThroughBall() => Input.GetKey(_bindings.throughBall);
        public bool ThroughBallPressed() => Input.GetKeyDown(_bindings.throughBall);

        // Switch Player
        public bool SwitchPlayerPressed() => Input.GetKeyDown(_bindings.switchPlayer);

        // Call Teammate
        public bool IsCallingTeammate() => Input.GetKey(_bindings.callTeammate);
        public bool CallTeammatePressed() => Input.GetKeyDown(_bindings.callTeammate);

        // Skill Move
        public bool SkillMovePressed() => Input.GetKeyDown(_bindings.skillMove);

        // Lob Pass / Cross
        public bool IsLobPassing() => Input.GetKey(_bindings.lobPass);
        public bool LobPassPressed() => Input.GetKeyDown(_bindings.lobPass);

        // Shield Ball
        public bool IsShielding() => Input.GetKey(_bindings.shieldBall);

        // Slide Tackle
        public bool SlideTacklePressed() => Input.GetKeyDown(_bindings.slideTackle);

        // Goalkeeper Rush
        public bool GoalkeeperRushPressed() => Input.GetKeyDown(_bindings.goalkeeperRush);

        // Pause
        public bool PausePressed() => Input.GetKeyDown(_bindings.pause);

        // Menu navigation
        public bool ConfirmPressed() => Input.GetKeyDown(_bindings.confirm);
        public bool CancelPressed() => Input.GetKeyDown(_bindings.cancel);

        public Vector2 GetMenuNavigation()
        {
            float x = 0f, y = 0f;
            if (Input.GetKeyDown(_bindings.menuRight)) x += 1f;
            if (Input.GetKeyDown(_bindings.menuLeft)) x -= 1f;
            if (Input.GetKeyDown(_bindings.menuDown)) y -= 1f;
            if (Input.GetKeyDown(_bindings.menuUp)) y += 1f;
            return new Vector2(x, y);
        }
        #endregion

        #region Events
        // Events for action-based input
        public UnityEvent OnPausePressed = new UnityEvent();
        public UnityEvent OnShootPressed = new UnityEvent();
        public UnityEvent OnPassPressed = new UnityEvent();
        public UnityEvent OnThroughBallPressed = new UnityEvent();
        public UnityEvent OnSwitchPlayerPressed = new UnityEvent();
        public UnityEvent OnSlideTacklePressed = new UnityEvent();
        public UnityEvent OnSkillMovePressed = new UnityEvent();
        public UnityEvent OnLobPassPressed = new UnityEvent();

        private void Update()
        {
            // Fire events for pressed actions
            if (PausePressed()) OnPausePressed?.Invoke();
            if (ShootPressed()) OnShootPressed?.Invoke();
            if (ShortPassPressed()) OnPassPressed?.Invoke();
            if (ThroughBallPressed()) OnThroughBallPressed?.Invoke();
            if (SwitchPlayerPressed()) OnSwitchPlayerPressed?.Invoke();
            if (SlideTacklePressed()) OnSlideTacklePressed?.Invoke();
            if (SkillMovePressed()) OnSkillMovePressed?.Invoke();
            if (LobPassPressed()) OnLobPassPressed?.Invoke();
        }
        #endregion
    }
}
