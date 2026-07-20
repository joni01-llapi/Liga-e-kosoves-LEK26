using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LEK26.Core;
using LEK26.DataTypes;
using LEK26.Managers;

namespace LEK26.UI
{
    /// <summary>
    /// Central UI manager handling all in-game and menu user interface elements.
    /// Implements the Singleton pattern for global access.
    /// Manages HUD (scoreboard, timer, power bar, mini-map), menus (main, pause,
    /// match summary, career), and overlay notifications (cards, substitutions,
    /// goal celebrations).
    /// Designed to work with Unity's Canvas system.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        #region Singleton

        private static UIManager _instance;
        public static UIManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = GameObject.Find("[UIManager]");
                    if (go == null)
                    {
                        go = new GameObject("[UIManager]");
                        _instance = go.AddComponent<UIManager>();
                        DontDestroyOnLoad(go);
                    }
                    else
                    {
                        _instance = go.GetComponent<UIManager>();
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
            DontDestroyOnLoad(gameObject);
            gameObject.name = "[UIManager]";
            Initialize();
        }

        #endregion

        #region UI References

        [Header("Canvas References")]
        [SerializeField] private Canvas _mainCanvas;
        [SerializeField] private CanvasScaler _canvasScaler;

        [Header("Main Menu")]
        [SerializeField] private GameObject _mainMenuPanel;
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _careerButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private TextMeshProUGUI _gameTitleText;
        [SerializeField] private TextMeshProUGUI _versionText;

        [Header("HUD")]
        [SerializeField] private GameObject _hudPanel;
        [SerializeField] private TextMeshProUGUI _scoreboardHomeName;
        [SerializeField] private TextMeshProUGUI _scoreboardAwayName;
        [SerializeField] private TextMeshProUGUI _scoreboardHomeScore;
        [SerializeField] private TextMeshProUGUI _scoreboardAwayScore;
        [SerializeField] private TextMeshProUGUI _timerText;
        [SerializeField] private TextMeshProUGUI _halfIndicatorText;
        [SerializeField] private Image _homeTeamBadge;
        [SerializeField] private Image _awayTeamBadge;
        [SerializeField] private Slider _powerBarSlider;
        [SerializeField] private GameObject _powerBarContainer;
        [SerializeField] private RectTransform _miniMapRect;
        [SerializeField] private Image _miniMapBallIndicator;
        [SerializeField] private Image _miniMapPlayerIndicator;
        [SerializeField] private TextMeshProUGUI _staminaText;
        [SerializeField] private Slider _staminaSlider;
        [SerializeField] private TextMeshProUGUI _notificationText;
        [SerializeField] private GameObject _notificationPanel;
        [SerializeField] private Image _possessionBarHome;
        [SerializeField] private Image _possessionBarAway;
        [SerializeField] private TextMeshProUGUI _possessionPercentageText;

        [Header("Pause Menu")]
        [SerializeField] private GameObject _pauseMenuPanel;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _quitToMenuButton;
        [SerializeField] private Button _settingsFromPauseButton;

        [Header("Match Summary")]
        [SerializeField] private GameObject _matchSummaryPanel;
        [SerializeField] private TextMeshProUGUI _matchSummaryTitle;
        [SerializeField] private TextMeshProUGUI _matchSummaryScore;
        [SerializeField] private TextMeshProUGUI _matchSummaryHomeStats;
        [SerializeField] private TextMeshProUGUI _matchSummaryAwayStats;
        [SerializeField] private Button _summaryContinueButton;

        [Header("Player Card / Notification")]
        [SerializeField] private GameObject _cardNotificationPanel;
        [SerializeField] private TextMeshProUGUI _cardPlayerNameText;
        [SerializeField] private TextMeshProUGUI _cardTypeText;
        [SerializeField] private Image _cardColorImage;

        [Header("Substitution Notification")]
        [SerializeField] private GameObject _substitutionPanel;
        [SerializeField] private TextMeshProUGUI _substitutionOffText;
        [SerializeField] private TextMeshProUGUI _substitutionOnText;
        [SerializeField] private Image _substitutionArrowIcon;

        [Header("Goal Celebration Overlay")]
        [SerializeField] private GameObject _goalCelebrationPanel;
        [SerializeField] private TextMeshProUGUI _goalScorerNameText;
        [SerializeField] private TextMeshProUGUI _goalAssistText;
        [SerializeField] private TextMeshProUGUI _goalMinuteText;
        [SerializeField] private Image _goalOverlayBackground;
        [SerializeField] private Animator _goalCelebrationAnimator;
        [SerializeField] private float _goalCelebrationDuration = 3f;

        [Header("Career Menu")]
        [SerializeField] private GameObject _careerMenuPanel;
        [SerializeField] private TextMeshProUGUI _careerManagerName;
        [SerializeField] private TextMeshProUGUI _careerClubName;
        [SerializeField] private TextMeshProUGUI _careerSeasonText;
        [SerializeField] private TextMeshProUGUI _careerBudgetText;
        [SerializeField] private Button _careerContinueButton;
        [SerializeField] private Button _careerNewGameButton;

        [Header("Settings")]
        [SerializeField] private Color _yellowCardColor = Color.yellow;
        [SerializeField] private Color _redCardColor = Color.red;
        [SerializeField] private Color _notificationDefaultColor = Color.white;
        [SerializeField] private float _notificationDuration = 3f;
        [SerializeField] private float _cardNotificationDuration = 4f;
        [SerializeField] private float _substitutionNotificationDuration = 3f;

        [Header("Animation")]
        [SerializeField] private string _goalCelebrationTrigger = "Celebrate";
        [SerializeField] private float _fadeInDuration = 0.3f;
        [SerializeField] private float _fadeOutDuration = 0.2f;

        // Internal state
        private CanvasGroup[] _allCanvasGroups;
        private Dictionary<string, GameObject> _panels;
        private Coroutine _notificationCoroutine;
        private Coroutine _cardNotificationCoroutine;
        private Coroutine _substitutionCoroutine;
        private Coroutine _goalCelebrationCoroutine;
        private Queue<Action> _pendingNotifications = new Queue<Action>();

        /// <summary>
        /// Whether the HUD is currently visible.
        /// </summary>
        public bool IsHUDVisible => _hudPanel != null && _hudPanel.activeSelf;

        /// <summary>
        /// Whether any menu overlay is currently open.
        /// </summary>
        public bool IsMenuOpen
        {
            get
            {
                return (_mainMenuPanel != null && _mainMenuPanel.activeSelf)
                    || (_pauseMenuPanel != null && _pauseMenuPanel.activeSelf)
                    || (_matchSummaryPanel != null && _matchSummaryPanel.activeSelf)
                    || (_careerMenuPanel != null && _careerMenuPanel.activeSelf);
            }
        }

        #endregion

        #region Events

        /// <summary>
        /// Fired when the main menu is shown.
        /// </summary>
        public static event Action OnMainMenuShown;

        /// <summary>
        /// Fired when the HUD is shown.
        /// </summary>
        public static event Action OnHUDShown;

        /// <summary>
        /// Fired when the pause menu is shown or hidden.
        /// </summary>
        public static event Action<bool> OnPauseMenuToggled;

        /// <summary>
        /// Fired when the match summary is displayed.
        /// </summary>
        public static event Action OnMatchSummaryShown;

        /// <summary>
        /// Fired when a goal celebration overlay is shown.
        /// </summary>
        public static event Action<string> OnGoalCelebrationShown;

        /// <summary>
        /// Fired when the career menu is shown.
        /// </summary>
        public static event Action OnCareerMenuShown;

        #endregion

        #region Initialization

        private void Initialize()
        {
            // Find main canvas if not assigned
            if (_mainCanvas == null)
            {
                _mainCanvas = FindObjectOfType<Canvas>();
                if (_mainCanvas == null)
                {
                    GameObject canvasGO = new GameObject("MainCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    _mainCanvas = canvasGO.GetComponent<Canvas>();
                    _mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

                    _canvasScaler = canvasGO.GetComponent<CanvasScaler>();
                    _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    _canvasScaler.referenceResolution = new Vector2(1920, 1080);
                    _canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    _canvasScaler.matchWidthOrHeight = 0.5f;
                }
            }

            // Build panels dictionary for easy management
            _panels = new Dictionary<string, GameObject>
            {
                { "MainMenu", _mainMenuPanel },
                { "HUD", _hudPanel },
                { "PauseMenu", _pauseMenuPanel },
                { "MatchSummary", _matchSummaryPanel },
                { "CareerMenu", _careerMenuPanel },
                { "CardNotification", _cardNotificationPanel },
                { "Substitution", _substitutionPanel },
                { "GoalCelebration", _goalCelebrationPanel },
                { "Notification", _notificationPanel }
            };

            // Store all CanvasGroups for fading
            _allCanvasGroups = GetComponentsInChildren<CanvasGroup>(true);

            // Set up button listeners
            SetupButtonListeners();

            // Hide all panels initially
            HideAllPanels();

            // Register with ServiceLocator
            ServiceLocator.Register<UIManager>(this);

            Debug.Log("[UIManager] Initialized successfully.");
        }

        /// <summary>
        /// Wires up button onClick listeners for menu buttons.
        /// </summary>
        private void SetupButtonListeners()
        {
            // Main menu
            if (_playButton != null) _playButton.onClick.AddListener(() => OnPlayButtonClicked?.Invoke());
            if (_careerButton != null) _careerButton.onClick.AddListener(ShowCareerMenu);
            if (_settingsButton != null) _settingsButton.onClick.AddListener(() => OnSettingsButtonClicked?.Invoke());
            if (_quitButton != null) _quitButton.onClick.AddListener(() => OnQuitButtonClicked?.Invoke());

            // Pause menu
            if (_resumeButton != null) _resumeButton.onClick.AddListener(HidePauseMenu);
            if (_restartButton != null) _restartButton.onClick.AddListener(() => OnRestartButtonClicked?.Invoke());
            if (_quitToMenuButton != null) _quitToMenuButton.onClick.AddListener(() => OnQuitToMenuClicked?.Invoke());
            if (_settingsFromPauseButton != null) _settingsFromPauseButton.onClick.AddListener(() => OnSettingsButtonClicked?.Invoke());

            // Match summary
            if (_summaryContinueButton != null) _summaryContinueButton.onClick.AddListener(() => OnContinueFromSummaryClicked?.Invoke());

            // Career
            if (_careerContinueButton != null) _careerContinueButton.onClick.AddListener(() => OnCareerContinueClicked?.Invoke());
            if (_careerNewGameButton != null) _careerNewGameButton.onClick.AddListener(() => OnCareerNewGameClicked?.Invoke());
        }

        #endregion

        #region Button Events (for wiring to GameManager)

        /// <summary>
        /// Events that external systems (e.g., GameManager) subscribe to for button interactions.
        /// </summary>
        public static event Action OnPlayButtonClicked;
        public static event Action OnSettingsButtonClicked;
        public static event Action OnQuitButtonClicked;
        public static event Action OnRestartButtonClicked;
        public static event Action OnQuitToMenuClicked;
        public static event Action OnContinueFromSummaryClicked;
        public static event Action OnCareerContinueClicked;
        public static event Action OnCareerNewGameClicked;

        #endregion

        #region Public Methods

        /// <summary>
        /// Shows the main menu panel and hides all other panels.
        /// </summary>
        public void ShowMainMenu()
        {
            HideAllPanels();
            SetPanelActive("MainMenu", true);
            OnMainMenuShown?.Invoke();
            Debug.Log("[UIManager] Main menu shown.");
        }

        /// <summary>
        /// Shows the in-game HUD (scoreboard, timer, mini-map, power bar, etc.).
        /// Hides all other panels.
        /// </summary>
        public void ShowHUD()
        {
            HideAllPanels();
            SetPanelActive("HUD", true);

            // Reset HUD elements
            UpdateScoreboard(0, 0);
            UpdateTimer("00:00");
            SetHalfIndicator(1);
            SetStamina(100f, 100f);
            SetPossession(50);
            HideNotification();
            HideGoalCelebration();

            OnHUDShown?.Invoke();
        }

        /// <summary>
        /// Shows the pause menu overlay while keeping HUD visible behind it.
        /// </summary>
        public void ShowPauseMenu()
        {
            if (_hudPanel != null)
            {
                // Dim HUD by overlaying a semi-transparent panel
                SetPanelActive("PauseMenu", true);
            }
            else
            {
                HideAllPanels();
                SetPanelActive("PauseMenu", true);
            }

            OnPauseMenuToggled?.Invoke(true);
        }

        /// <summary>
        /// Hides the pause menu and returns to the game view.
        /// </summary>
        public void HidePauseMenu()
        {
            SetPanelActive("PauseMenu", false);
            OnPauseMenuToggled?.Invoke(false);
        }

        /// <summary>
        /// Shows the match summary screen with final score and stats.
        /// </summary>
        public void ShowMatchSummary()
        {
            HideAllPanels();
            SetPanelActive("MatchSummary", true);
            OnMatchSummaryShown?.Invoke();
        }

        /// <summary>
        /// Populates the match summary with data from a MatchResult.
        /// </summary>
        /// <param name="result">The final match result data.</param>
        public void PopulateMatchSummary(MatchResult result)
        {
            if (_matchSummaryTitle != null)
                _matchSummaryTitle.text = $"{result.homeTeamName} vs {result.awayTeamName}";

            if (_matchSummaryScore != null)
                _matchSummaryScore.text = $"{result.homeGoals} - {result.awayGoals}";

            if (_matchSummaryHomeStats != null)
            {
                _matchSummaryHomeStats.text = FormatTeamStats(result.homeStats, result.homeTeamName);
            }

            if (_matchSummaryAwayStats != null)
            {
                _matchSummaryAwayStats.text = FormatTeamStats(result.awayStats, result.awayTeamName);
            }
        }

        /// <summary>
        /// Shows the career menu panel.
        /// </summary>
        public void ShowCareerMenu()
        {
            HideAllPanels();
            SetPanelActive("CareerMenu", true);
            OnCareerMenuShown?.Invoke();
        }

        /// <summary>
        /// Updates the HUD scoreboard with current scores.
        /// </summary>
        public void UpdateScoreboard(int homeScore, int awayScore)
        {
            if (_scoreboardHomeScore != null)
                _scoreboardHomeScore.text = homeScore.ToString();

            if (_scoreboardAwayScore != null)
                _scoreboardAwayScore.text = awayScore.ToString();
        }

        /// <summary>
        /// Sets the team names on the scoreboard.
        /// </summary>
        public void SetTeamNames(string homeName, string awayName)
        {
            if (_scoreboardHomeName != null)
            {
                // Truncate long names
                _scoreboardHomeName.text = homeName.Length > 10 ? homeName.Substring(0, 10) : homeName;
            }

            if (_scoreboardAwayName != null)
            {
                _scoreboardAwayName.text = awayName.Length > 10 ? awayName.Substring(0, 10) : awayName;
            }
        }

        /// <summary>
        /// Updates the match timer display.
        /// </summary>
        /// <param name="time">Formatted time string (e.g., "45:00" or "45+2").</param>
        public void UpdateTimer(string time)
        {
            if (_timerText != null)
                _timerText.text = time;
        }

        /// <summary>
        /// Sets the half indicator text (e.g., "1st Half", "2nd Half", "ET", "PEN").
        /// </summary>
        public void SetHalfIndicator(int halfNumber)
        {
            if (_halfIndicatorText == null) return;

            _halfIndicatorText.text = halfNumber switch
            {
                1 => "1st Half",
                2 => "2nd Half",
                3 => "1st ET",
                4 => "2nd ET",
                _ => $"Half {halfNumber}"
            };
        }

        /// <summary>
        /// Shows a card notification for a booked player.
        /// </summary>
        /// <param name="playerName">Name of the player receiving the card.</param>
        /// <param name="cardType">Type of card (Yellow, Red, SecondYellow).</param>
        public void ShowCard(string playerName, CardType cardType)
        {
            if (_cardNotificationPanel == null) return;

            // Cancel any existing card notification
            if (_cardNotificationCoroutine != null)
            {
                StopCoroutine(_cardNotificationCoroutine);
            }

            if (_cardPlayerNameText != null)
                _cardPlayerNameText.text = playerName;

            if (_cardTypeText != null)
            {
                _cardTypeText.text = cardType switch
                {
                    CardType.Yellow => "Yellow Card",
                    CardType.Red => "Red Card",
                    CardType.SecondYellow => "Second Yellow\nRed Card",
                    _ => "Card"
                };
            }

            if (_cardColorImage != null)
            {
                _cardColorImage.color = cardType switch
                {
                    CardType.Yellow => _yellowCardColor,
                    CardType.Red => _redCardColor,
                    CardType.SecondYellow => _redCardColor,
                    _ => _notificationDefaultColor
                };
            }

            _cardNotificationCoroutine = StartCoroutine(ShowNotificationPanel(_cardNotificationPanel, _cardNotificationDuration));
        }

        /// <summary>
        /// Shows a substitution notification.
        /// </summary>
        /// <param name="playerOff">Name of the substituted-off player.</param>
        /// <param name="playerOn">Name of the substituted-on player.</param>
        public void ShowSubstitution(string playerOff, string playerOn)
        {
            if (_substitutionPanel == null) return;

            if (_substitutionCoroutine != null)
            {
                StopCoroutine(_substitutionCoroutine);
            }

            if (_substitutionOffText != null)
                _substitutionOffText.text = playerOff;

            if (_substitutionOnText != null)
                _substitutionOnText.text = playerOn;

            _substitutionCoroutine = StartCoroutine(ShowNotificationPanel(_substitutionPanel, _substitutionNotificationDuration));
        }

        /// <summary>
        /// Shows the goal celebration overlay with scorer information.
        /// </summary>
        /// <param name="scorerName">Name of the player who scored.</param>
        /// <param name="assistName">Name of the assisting player (empty if none).</param>
        /// <param name="minute">Match minute when the goal was scored.</param>
        public void ShowGoalCelebration(string scorerName, string assistName, int minute)
        {
            if (_goalCelebrationPanel == null) return;

            if (_goalCelebrationCoroutine != null)
            {
                StopCoroutine(_goalCelebrationCoroutine);
            }

            if (_goalScorerNameText != null)
                _goalScorerNameText.text = scorerName;

            if (_goalAssistText != null)
            {
                _goalAssistText.text = string.IsNullOrEmpty(assistName) ? "" : $"Assist: {assistName}";
                _goalAssistText.gameObject.SetActive(!string.IsNullOrEmpty(assistName));
            }

            if (_goalMinuteText != null)
                _goalMinuteText.text = $"{minute}'";

            // Trigger celebration animation
            if (_goalCelebrationAnimator != null)
            {
                _goalCelebrationAnimator.SetTrigger(_goalCelebrationTrigger);
            }

            SetPanelActive("GoalCelebration", true);
            StartCoroutine(FadeCanvasGroup(_goalCelebrationPanel, 0f, 1f, _fadeInDuration));

            _goalCelebrationCoroutine = StartCoroutine(HideGoalCelebrationAfterDelay(_goalCelebrationDuration));

            OnGoalCelebrationShown?.Invoke(scorerName);
        }

        /// <summary>
        /// Hides the goal celebration overlay.
        /// </summary>
        public void HideGoalCelebration()
        {
            if (_goalCelebrationCoroutine != null)
            {
                StopCoroutine(_goalCelebrationCoroutine);
                _goalCelebrationCoroutine = null;
            }

            StartCoroutine(FadeCanvasGroup(_goalCelebrationPanel, 1f, 0f, _fadeOutDuration, () =>
            {
                SetPanelActive("GoalCelebration", false);
            }));
        }

        /// <summary>
        /// Shows a notification text on the HUD (e.g., "Offside!", "Free Kick!").
        /// </summary>
        /// <param name="message">The notification message.</param>
        public void ShowNotification(string message)
        {
            if (_notificationPanel == null) return;

            if (_notificationCoroutine != null)
            {
                StopCoroutine(_notificationCoroutine);
            }

            if (_notificationText != null)
                _notificationText.text = message;

            _notificationCoroutine = StartCoroutine(ShowNotificationPanel(_notificationPanel, _notificationDuration));
        }

        /// <summary>
        /// Hides the in-game notification.
        /// </summary>
        public void HideNotification()
        {
            if (_notificationCoroutine != null)
            {
                StopCoroutine(_notificationCoroutine);
                _notificationCoroutine = null;
            }

            SetPanelActive("Notification", false);
        }

        /// <summary>
        /// Sets the HUD power bar fill amount.
        /// </summary>
        /// <param name="fill">Normalized fill value (0.0 - 1.0).</param>
        public void SetPowerBar(float fill)
        {
            if (_powerBarSlider != null)
            {
                _powerBarSlider.value = Mathf.Clamp01(fill);
            }
        }

        /// <summary>
        /// Shows or hides the power bar.
        /// </summary>
        public void ShowPowerBar(bool show)
        {
            if (_powerBarContainer != null)
            {
                _powerBarContainer.SetActive(show);
            }
        }

        /// <summary>
        /// Updates the stamina display on the HUD.
        /// </summary>
        public void SetStamina(float current, float max)
        {
            if (_staminaSlider != null)
            {
                _staminaSlider.value = max > 0f ? current / max : 0f;
            }

            if (_staminaText != null)
            {
                _staminaText.text = $"{Mathf.RoundToInt(current)}%";
            }
        }

        /// <summary>
        /// Updates the possession bar display.
        /// </summary>
        /// <param name="homePossessionPercentage">Home team possession as an integer percentage.</param>
        public void SetPossession(int homePossessionPercentage)
        {
            int clampedPossession = Mathf.Clamp(homePossessionPercentage, 0, 100);

            if (_possessionBarHome != null)
            {
                _possessionBarHome.fillAmount = clampedPossession / 100f;
            }

            if (_possessionBarAway != null)
            {
                _possessionBarAway.fillAmount = (100 - clampedPossession) / 100f;
            }

            if (_possessionPercentageText != null)
            {
                _possessionPercentageText.text = $"{clampedPossession}% - {100 - clampedPossession}%";
            }
        }

        /// <summary>
        /// Updates the mini-map ball indicator position relative to the pitch.
        /// </summary>
        /// <param name="ballWorldPos">Ball's world position on the pitch.</param>
        public void UpdateMiniMapBall(Vector3 ballWorldPos)
        {
            if (_miniMapBallIndicator == null || _miniMapRect == null) return;

            // Convert world position to mini-map local position
            // Pitch is ~105m x 68m centered at origin
            Vector2 normalizedPos = new Vector2(
                Mathf.Clamp(ballWorldPos.x / 34f, -1f, 1f),
                Mathf.Clamp(ballWorldPos.z / 52.5f, -1f, 1f)
            );

            Vector2 mapSize = _miniMapRect.rect.size;
            Vector2 indicatorPos = new Vector2(
                normalizedPos.x * mapSize.x * 0.5f,
                normalizedPos.y * mapSize.y * 0.5f
            );

            _miniMapBallIndicator.rectTransform.anchoredPosition = indicatorPos;
        }

        /// <summary>
        /// Updates the mini-map player indicator position.
        /// </summary>
        public void UpdateMiniMapPlayer(Vector3 playerWorldPos)
        {
            if (_miniMapPlayerIndicator == null || _miniMapRect == null) return;

            Vector2 normalizedPos = new Vector2(
                Mathf.Clamp(playerWorldPos.x / 34f, -1f, 1f),
                Mathf.Clamp(playerWorldPos.z / 52.5f, -1f, 1f)
            );

            Vector2 mapSize = _miniMapRect.rect.size;
            Vector2 indicatorPos = new Vector2(
                normalizedPos.x * mapSize.x * 0.5f,
                normalizedPos.y * mapSize.y * 0.5f
            );

            _miniMapPlayerIndicator.rectTransform.anchoredPosition = indicatorPos;
        }

        /// <summary>
        /// Sets the career menu data for display.
        /// </summary>
        public void SetCareerData(string managerName, string clubName, int season, float budget)
        {
            if (_careerManagerName != null)
                _careerManagerName.text = managerName;

            if (_careerClubName != null)
                _careerClubName.text = clubName;

            if (_careerSeasonText != null)
                _careerSeasonText.text = $"Season {season}";

            if (_careerBudgetText != null)
                _careerBudgetText.text = $"Budget: €{budget:N0}";
        }

        /// <summary>
        /// Sets the game title text on the main menu.
        /// </summary>
        public void SetGameTitle(string title)
        {
            if (_gameTitleText != null)
                _gameTitleText.text = title;
        }

        /// <summary>
        /// Sets the version text shown on the main menu.
        /// </summary>
        public void SetVersionText(string version)
        {
            if (_versionText != null)
                _versionText.text = $"v{version}";
        }

        /// <summary>
        /// Hides all UI panels.
        /// </summary>
        public void HideAllPanels()
        {
            foreach (var kvp in _panels)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.SetActive(false);
                }
            }
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// Sets a specific panel active by key.
        /// </summary>
        private void SetPanelActive(string panelKey, bool active)
        {
            if (_panels.TryGetValue(panelKey, out GameObject panel) && panel != null)
            {
                panel.SetActive(active);
            }
        }

        /// <summary>
        /// Coroutine that shows a notification panel, waits, then hides it.
        /// </summary>
        private IEnumerator ShowNotificationPanel(GameObject panel, float duration)
        {
            if (panel == null) yield break;

            panel.SetActive(true);
            yield return FadeCanvasGroup(panel, 0f, 1f, _fadeInDuration);

            yield return new WaitForSeconds(duration);

            yield return FadeCanvasGroup(panel, 1f, 0f, _fadeOutDuration);
            panel.SetActive(false);
        }

        /// <summary>
        /// Coroutine that hides the goal celebration after a delay.
        /// </summary>
        private IEnumerator HideGoalCelebrationAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            HideGoalCelebration();
        }

        /// <summary>
        /// Fades a CanvasGroup on a GameObject from one alpha to another over a duration.
        /// Optionally calls an onComplete action when finished.
        /// </summary>
        private IEnumerator FadeCanvasGroup(GameObject target, float fromAlpha, float toAlpha, float duration, Action onComplete = null)
        {
            if (target == null) yield break;

            CanvasGroup cg = target.GetComponent<CanvasGroup>();
            if (cg == null)
            {
                cg = target.AddComponent<CanvasGroup>();
            }

            cg.alpha = fromAlpha;
            target.SetActive(true);

            float elapsed = 0f;
            while (elapsed < duration && cg != null)
            {
                elapsed += Time.deltaTime;
                cg.alpha = Mathf.Lerp(fromAlpha, toAlpha, elapsed / duration);
                yield return null;
            }

            if (cg != null)
            {
                cg.alpha = toAlpha;
            }

            onComplete?.Invoke();
        }

        /// <summary>
        /// Formats team match statistics for display in the match summary.
        /// </summary>
        private string FormatTeamStats(MatchStats stats, string teamName)
        {
            if (stats == null) return $"{teamName}\nNo data";

            return $"{teamName}\n" +
                   $"Goals: {stats.goals}\n" +
                   $"Shots: {stats.shots}\n" +
                   $"Shots on Target: {stats.shotsOnTarget}\n" +
                   $"Possession: {stats.possession}%\n" +
                   $"Pass Accuracy: {stats.passAccuracy}%\n" +
                   $"Tackles: {stats.tackles}\n" +
                   $"Fouls: {stats.fouls}\n" +
                   $"Yellow Cards: {stats.yellowCards}\n" +
                   $"Red Cards: {stats.redCards}\n" +
                   $"Corners: {stats.corners}\n" +
                   $"Offsides: {stats.offsides}\n" +
                   $"Saves: {stats.saves}";
        }

        #endregion
    }
}
