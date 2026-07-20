using UnityEngine;
using UnityEngine.SceneManagement;
using LEK26.Data.ScriptableObjects;
using LEK26.Managers;
using LEK26.DataTypes;

namespace LEK26.Core
{
    /// <summary>
    /// Central GameManager singleton that orchestrates all game systems.
    /// Handles game state, scene transitions, and system initialization.
    /// Follows Singleton pattern with lazy initialization.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        #region Singleton
        private static GameManager _instance;
        public static GameManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("[GameManager]");
                    _instance = go.AddComponent<GameManager>();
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
            InitializeSystems();
        }
        #endregion

        #region Game State
        public enum GameState
        {
            Boot,
            MainMenu,
            CareerMode,
            ClassicMatch,
            LeagueMode,
            TournamentMode,
            TrainingMode,
            PracticeArena,
            Settings,
            MatchInProgress,
            MatchPaused,
            MatchReplay
        }

        [Header("Game State")]
        [SerializeField] private GameState _currentState = GameState.Boot;
        public GameState CurrentState => _currentState;

        [Header("Configuration")]
        [SerializeField] private LeagueDataSO _leagueData;
        [SerializeField] private MatchConfigSO _matchConfig;
        public LeagueDataSO LeagueData => _leagueData;
        public MatchConfigSO MatchConfig => _matchConfig;

        [Header("Match Setup")]
        public ClubDataSO homeClub;
        public ClubDataSO awayClub;
        public bool isHomeMatch = true;
        public int matchMinute;
        public int matchHalf;

        [Header("Career")]
        public string managerName = "Manager";
        public ClubDataSO playerClub;
        public int currentSeason = 1;
        public int currentMatchWeek = 1;
        public float careerBudget = 5000000f;
        #endregion

        #region System References
        private bool _systemsInitialized = false;
        #endregion

        #region Initialization
        /// <summary>
        /// Initializes all game systems in correct order.
        /// </summary>
        private void InitializeSystems()
        {
            if (_systemsInitialized) return;

            Debug.Log("[GameManager] Initializing LEK26 systems...");

            // Load configuration
            LoadConfiguration();

            // Register services
            RegisterServices();

            _systemsInitialized = true;
            Debug.Log("[GameManager] All systems initialized successfully.");

            // Load main menu
            if (_currentState == GameState.Boot)
            {
                TransitionToState(GameState.MainMenu);
            }
        }

        /// <summary>
        /// Loads or creates required configuration assets.
        /// </summary>
        private void LoadConfiguration()
        {
            if (_matchConfig == null)
            {
                _matchConfig = Resources.Load<MatchConfigSO>("Config/MatchConfig");
                if (_matchConfig == null)
                {
                    _matchConfig = ScriptableObject.CreateInstance<MatchConfigSO>();
                    Debug.LogWarning("[GameManager] MatchConfig not found, using defaults.");
                }
            }

            if (_leagueData == null)
            {
                _leagueData = Resources.Load<LeagueDataSO>("Data/LeagueData");
                if (_leagueData == null)
                {
                    _leagueData = ScriptableObject.CreateInstance<LeagueDataSO>();
                    _leagueData.InitializeKosovoLeague();
                    Debug.Log("[GameManager] Created default Kosovo Super League data.");
                }
            }
        }

        /// <summary>
        /// Registers all core services with the ServiceLocator.
        /// </summary>
        private void RegisterServices()
        {
            ServiceLocator.Register<GameManager>(this);
            ServiceLocator.Register<LeagueDataSO>(_leagueData);
            ServiceLocator.Register<MatchConfigSO>(_matchConfig);
        }
        #endregion

        #region State Management
        /// <summary>
        /// Transitions game to a new state with cleanup and setup.
        /// </summary>
        public void TransitionToState(GameState newState)
        {
            Debug.Log($"[GameManager] State transition: {_currentState} -> {newState}");
            GameState previousState = _currentState;
            _currentState = newState;

            switch (newState)
            {
                case GameState.MainMenu:
                    SceneManager.LoadScene("MainMenu");
                    break;
                case GameState.MatchInProgress:
                    SceneManager.LoadScene("MatchScene");
                    break;
                case GameState.CareerMode:
                    SceneManager.LoadScene("CareerScene");
                    break;
                case GameState.Settings:
                    // Can overlay or load settings scene
                    break;
            }

            // Notify all listeners
            OnGameStateChanged?.Invoke(previousState, newState);
        }

        /// <summary>
        /// Returns to main menu from any state.
        /// </summary>
        public void ReturnToMainMenu()
        {
            TransitionToState(GameState.MainMenu);
        }

        /// <summary>
        /// Begins a match with selected clubs and settings.
        /// </summary>
        public void StartMatch(ClubDataSO home, ClubDataSO away, bool homeMatch)
        {
            homeClub = home;
            awayClub = away;
            isHomeMatch = homeMatch;
            matchMinute = 0;
            matchHalf = 1;
            TransitionToState(GameState.MatchInProgress);
        }

        /// <summary>
        /// Quits the application.
        /// </summary>
        public void QuitGame()
        {
            Debug.Log("[GameManager] Quitting game...");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        #endregion

        #region Events
        public delegate void GameStateChangedHandler(GameState previous, GameState current);
        public static event GameStateChangedHandler OnGameStateChanged;
        #endregion

        private void Update()
        {
            // Global escape to pause
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_currentState == GameState.MatchInProgress)
                {
                    TransitionToState(GameState.MatchPaused);
                }
                else if (_currentState == GameState.MatchPaused)
                {
                    TransitionToState(GameState.MatchInProgress);
                }
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
