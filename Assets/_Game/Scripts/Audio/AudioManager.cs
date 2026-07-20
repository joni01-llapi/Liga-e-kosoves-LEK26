using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using LEK26.Core;

namespace LEK26.Audio
{
    /// <summary>
    /// Manages all audio for the game including crowd ambience, commentary,
    /// sound effects (kicks, whistles, goals), and menu music.
    /// Implements the Singleton pattern for global access.
    /// Uses an AudioMixer for dynamic volume control (SFX, Music, Commentary).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        #region Singleton

        private static AudioManager _instance;
        public static AudioManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = GameObject.Find("[AudioManager]");
                    if (go == null)
                    {
                        go = new GameObject("[AudioManager]");
                        _instance = go.AddComponent<AudioManager>();
                        DontDestroyOnLoad(go);
                    }
                    else
                    {
                        _instance = go.GetComponent<AudioManager>();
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
            gameObject.name = "[AudioManager]";
            Initialize();
        }

        #endregion

        #region Audio Groups

        [System.Serializable]
        public class AudioGroup
        {
            public string name;
            public AudioSource source;
            public float volume = 1f;
            public bool isMusic;
            public AudioClip[] clips;
        }

        #endregion

        #region Properties

        [Header("Audio Mixer")]
        [SerializeField] private AudioMixer _audioMixer;
        [SerializeField] private string _masterVolumeParam = "MasterVolume";
        [SerializeField] private string _musicVolumeParam = "MusicVolume";
        [SerializeField] private string _sfxVolumeParam = "SFXVolume";
        [SerializeField] private string _commentaryVolumeParam = "CommentaryVolume";

        [Header("Audio Sources")]
        [SerializeField] private AudioGroup _sfxGroup = new AudioGroup { name = "SFX", volume = 1f };
        [SerializeField] private AudioGroup _musicGroup = new AudioGroup { name = "Music", volume = 0.7f, isMusic = true };
        [SerializeField] private AudioGroup _commentaryGroup = new AudioGroup { name = "Commentary", volume = 0.8f };
        [SerializeField] private AudioGroup _crowdGroup = new AudioGroup { name = "Crowd", volume = 0.6f };

        [Header("Sound Effect Clips")]
        [SerializeField] private AudioClip _kickSound;
        [SerializeField] private AudioClip _passSound;
        [SerializeField] private AudioClip _shootSound;
        [SerializeField] private AudioClip _whistleShort;
        [SerializeField] private AudioClip _whistleLong;
        [SerializeField] private AudioClip _goalCelebrationSound;
        [SerializeField] private AudioClip _crowdChant;
        [SerializeField] private AudioClip _crowdRoar;
        [SerializeField] private AudioClip _applause;
        [SerializeField] private AudioClip _booSound;
        [SerializeField] private AudioClip _refereeWhistle;
        [SerializeField] private AudioClip _ballHitPost;
        [SerializeField] private AudioClip _slideTackleSound;
        [SerializeField] private AudioClip _menuNavigate;
        [SerializeField] private AudioClip _menuConfirm;
        [SerializeField] private AudioClip _menuCancel;

        [Header("Music Clips")]
        [SerializeField] private AudioClip _menuMusic;
        [SerializeField] private AudioClip _matchIntroMusic;
        [SerializeField] private AudioClip _halftimeMusic;
        [SerializeField] private AudioClip _victoryMusic;
        [SerializeField] private AudioClip _defeatMusic;

        [Header("Settings")]
        [SerializeField] [Range(0f, 1f)] private float _masterVolume = 1f;
        [SerializeField] [Range(0f, 1f)] private float _sfxVolume = 1f;
        [SerializeField] [Range(0f, 1f)] private float _musicVolume = 0.7f;
        [SerializeField] [Range(0f, 1f)] private float _commentaryVolume = 0.8f;
        [SerializeField] private bool _enableCommentary = true;

        // Internal state
        private Dictionary<string, AudioGroup> _groups;
        private Dictionary<string, AudioClip> _sfxClips;
        private AudioSource _pooledSourcePrefab;
        private List<AudioSource> _sourcePool;
        private const int PoolSize = 16;

        /// <summary>
        /// Current master volume level (0.0 - 1.0).
        /// </summary>
        public float MasterVolume
        {
            get => _masterVolume;
            set
            {
                _masterVolume = Mathf.Clamp01(value);
                ApplyMixerVolume(_masterVolumeParam, _masterVolume);
            }
        }

        /// <summary>
        /// Current SFX volume level (0.0 - 1.0).
        /// </summary>
        public float SFXVolume
        {
            get => _sfxVolume;
            set
            {
                _sfxVolume = Mathf.Clamp01(value);
                ApplyMixerVolume(_sfxVolumeParam, _sfxVolume);
            }
        }

        /// <summary>
        /// Current music volume level (0.0 - 1.0).
        /// </summary>
        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                ApplyMixerVolume(_musicVolumeParam, _musicVolume);
            }
        }

        /// <summary>
        /// Whether commentary audio is enabled.
        /// </summary>
        public bool EnableCommentary
        {
            get => _enableCommentary;
            set => _enableCommentary = value;
        }

        #endregion

        #region Events

        /// <summary>
        /// Fired when any audio clip begins playing.
        /// </summary>
        public static event Action<string> OnAudioPlayed;

        /// <summary>
        /// Fired when the music track changes.
        /// </summary>
        public static event Action<string> OnMusicChanged;

        #endregion

        #region Initialization

        private void Initialize()
        {
            // Create audio source pools
            _sourcePool = new List<AudioSource>(PoolSize);

            // Create default sources if not assigned
            if (_sfxGroup.source == null)
                _sfxGroup.source = CreateAudioSource("SFX_Source", false);
            if (_musicGroup.source == null)
                _musicGroup.source = CreateAudioSource("Music_Source", true);
            if (_commentaryGroup.source == null)
                _commentaryGroup.source = CreateAudioSource("Commentary_Source", false);
            if (_crowdGroup.source == null)
                _crowdGroup.source = CreateAudioSource("Crowd_Source", false);

            // Set up spatial blend for relevant sources
            _sfxGroup.source.spatialBlend = 1f;
            _crowdGroup.source.spatialBlend = 0.3f;
            _commentaryGroup.source.spatialBlend = 0f;

            // Build groups dictionary
            _groups = new Dictionary<string, AudioGroup>
            {
                { "SFX", _sfxGroup },
                { "Music", _musicGroup },
                { "Commentary", _commentaryGroup },
                { "Crowd", _crowdGroup }
            };

            // Build SFX clips dictionary
            _sfxClips = new Dictionary<string, AudioClip>
            {
                { "Kick", _kickSound },
                { "Pass", _passSound },
                { "Shoot", _shootSound },
                { "WhistleShort", _whistleShort },
                { "WhistleLong", _whistleLong },
                { "GoalCelebration", _goalCelebrationSound },
                { "CrowdChant", _crowdChant },
                { "CrowdRoar", _crowdRoar },
                { "Applause", _applause },
                { "Boo", _booSound },
                { "RefereeWhistle", _refereeWhistle },
                { "BallHitPost", _ballHitPost },
                { "SlideTackle", _slideTackleSound },
                { "MenuNavigate", _menuNavigate },
                { "MenuConfirm", _menuConfirm },
                { "MenuCancel", _menuCancel },
                { "MenuMusic", _menuMusic },
                { "MatchIntroMusic", _matchIntroMusic },
                { "HalftimeMusic", _halftimeMusic },
                { "VictoryMusic", _victoryMusic },
                { "DefeatMusic", _defeatMusic }
            };

            // Apply initial volumes
            ApplyMixerVolume(_masterVolumeParam, _masterVolume);
            ApplyMixerVolume(_sfxVolumeParam, _sfxVolume);
            ApplyMixerVolume(_musicVolumeParam, _musicVolume);
            ApplyMixerVolume(_commentaryVolumeParam, _commentaryVolume);

            // Register with ServiceLocator
            ServiceLocator.Register<AudioManager>(this);

            Debug.Log("[AudioManager] Initialized successfully.");
        }

        /// <summary>
        /// Creates an AudioSource GameObject as a child of this manager.
        /// </summary>
        private AudioSource CreateAudioSource(string name, bool loop)
        {
            GameObject sourceGO = new GameObject(name);
            sourceGO.transform.SetParent(transform);
            AudioSource source = sourceGO.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1f;
            source.maxDistance = 50f;
            source.dopplerLevel = 0f;

            if (_audioMixer != null)
            {
                string groupName = name.StartsWith("SFX") ? "SFX" :
                                   name.StartsWith("Music") ? "Music" :
                                   name.StartsWith("Commentary") ? "Commentary" : "SFX";
                AudioMixerGroup[] groups = _audioMixer.FindMatchingGroups(groupName);
                if (groups.Length > 0)
                {
                    source.outputAudioMixerGroup = groups[0];
                }
            }

            return source;
        }

        #endregion

        #region Public Audio Methods

        /// <summary>
        /// Plays the ball kick sound effect at the ball's position in 3D space.
        /// </summary>
        /// <param name="position">World position where the kick occurred.</param>
        /// <param name="power">Kick power (affects pitch variation).</param>
        public void PlayKickSound(Vector3 position, float power = 1f)
        {
            AudioClip clip = GetSFXClip("Kick");
            if (clip != null)
            {
                float pitch = Mathf.Lerp(0.9f, 1.2f, Mathf.Clamp01(power));
                PlayOneShotAtPosition(clip, position, _sfxGroup, pitch);
                OnAudioPlayed?.Invoke("Kick");
            }
        }

        /// <summary>
        /// Plays a pass sound effect.
        /// </summary>
        public void PlayPassSound(Vector3 position, float power = 1f)
        {
            AudioClip clip = GetSFXClip("Pass");
            if (clip != null)
            {
                float pitch = Mathf.Lerp(0.95f, 1.15f, Mathf.Clamp01(power));
                PlayOneShotAtPosition(clip, position, _sfxGroup, pitch);
                OnAudioPlayed?.Invoke("Pass");
            }
        }

        /// <summary>
        /// Plays a shot sound effect with higher impact.
        /// </summary>
        public void PlayShootSound(Vector3 position, float power = 1f)
        {
            AudioClip clip = GetSFXClip("Shoot");
            if (clip != null)
            {
                float pitch = Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(power));
                PlayOneShotAtPosition(clip, position, _sfxGroup, pitch);
                OnAudioPlayed?.Invoke("Shoot");
            }
        }

        /// <summary>
        /// Plays the referee's whistle sound.
        /// Short whistle for fouls / stoppages; long whistle for half/full time.
        /// </summary>
        /// <param name="longWhistle">True for a long whistle (half/full time), false for short (foul).</param>
        public void PlayWhistle(bool longWhistle = false)
        {
            AudioClip clip = longWhistle ? GetSFXClip("WhistleLong") : GetSFXClip("WhistleShort");
            if (clip != null)
            {
                PlayOneShot(clip, _sfxGroup);
                OnAudioPlayed?.Invoke(longWhistle ? "WhistleLong" : "WhistleShort");
            }
        }

        /// <summary>
        /// Plays the goal celebration sound along with a crowd roar.
        /// </summary>
        public void PlayGoalCelebration()
        {
            AudioClip goalClip = GetSFXClip("GoalCelebration");
            if (goalClip != null)
            {
                PlayOneShot(goalClip, _sfxGroup);
            }

            // Also play crowd roar
            AudioClip roarClip = GetSFXClip("CrowdRoar");
            if (roarClip != null)
            {
                PlayOneShot(roarClip, _crowdGroup, 1.1f);
            }

            OnAudioPlayed?.Invoke("GoalCelebration");
        }

        /// <summary>
        /// Plays a looping crowd chant. Can fade in/out.
        /// </summary>
        /// <param name="fadeInDuration">Duration in seconds to fade in (0 for immediate).</param>
        public void PlayCrowdChant(float fadeInDuration = 0.5f)
        {
            AudioClip clip = GetSFXClip("CrowdChant");
            if (clip != null)
            {
                _crowdGroup.source.clip = clip;
                _crowdGroup.source.loop = true;
                _crowdGroup.source.volume = 0f;
                _crowdGroup.source.Play();

                if (fadeInDuration > 0f)
                {
                    StartCoroutine(FadeAudioSource(_crowdGroup.source, _crowdGroup.volume, fadeInDuration));
                }
                else
                {
                    _crowdGroup.source.volume = _crowdGroup.volume;
                }

                OnAudioPlayed?.Invoke("CrowdChant");
            }
        }

        /// <summary>
        /// Stops the looping crowd chant with an optional fade-out.
        /// </summary>
        public void StopCrowdChant(float fadeOutDuration = 0.5f)
        {
            if (fadeOutDuration > 0f && _crowdGroup.source.isPlaying)
            {
                StartCoroutine(FadeAudioSource(_crowdGroup.source, 0f, fadeOutDuration, true));
            }
            else
            {
                _crowdGroup.source.Stop();
            }
        }

        /// <summary>
        /// Plays the menu background music. Only one music track plays at a time.
        /// </summary>
        public void PlayMenuMusic()
        {
            AudioClip clip = GetSFXClip("MenuMusic");
            if (clip != null && clip != _musicGroup.source.clip)
            {
                _musicGroup.source.Stop();
                _musicGroup.source.clip = clip;
                _musicGroup.source.loop = true;
                _musicGroup.source.volume = _musicGroup.volume;
                _musicGroup.source.Play();
                OnMusicChanged?.Invoke("MenuMusic");
            }
        }

        /// <summary>
        /// Plays the match intro music (e.g., Champions League anthem style).
        /// </summary>
        public void PlayMatchIntroMusic()
        {
            AudioClip clip = GetSFXClip("MatchIntroMusic");
            if (clip != null)
            {
                _musicGroup.source.Stop();
                _musicGroup.source.clip = clip;
                _musicGroup.source.loop = false;
                _musicGroup.source.volume = _musicGroup.volume;
                _musicGroup.source.Play();
                OnMusicChanged?.Invoke("MatchIntroMusic");
            }
        }

        /// <summary>
        /// Plays the half-time music.
        /// </summary>
        public void PlayHalftimeMusic()
        {
            AudioClip clip = GetSFXClip("HalftimeMusic");
            if (clip != null)
            {
                _musicGroup.source.Stop();
                _musicGroup.source.clip = clip;
                _musicGroup.source.loop = false;
                _musicGroup.source.volume = _musicGroup.volume * 0.5f;
                _musicGroup.source.Play();
                OnMusicChanged?.Invoke("HalftimeMusic");
            }
        }

        /// <summary>
        /// Plays victory music at match end.
        /// </summary>
        public void PlayVictoryMusic()
        {
            AudioClip clip = GetSFXClip("VictoryMusic");
            if (clip != null)
            {
                _musicGroup.source.Stop();
                _musicGroup.source.clip = clip;
                _musicGroup.source.loop = false;
                _musicGroup.source.volume = _musicGroup.volume;
                _musicGroup.source.Play();
                OnMusicChanged?.Invoke("VictoryMusic");
            }
        }

        /// <summary>
        /// Plays defeat music at match end.
        /// </summary>
        public void PlayDefeatMusic()
        {
            AudioClip clip = GetSFXClip("DefeatMusic");
            if (clip != null)
            {
                _musicGroup.source.Stop();
                _musicGroup.source.clip = clip;
                _musicGroup.source.loop = false;
                _musicGroup.source.volume = _musicGroup.volume;
                _musicGroup.source.Play();
                OnMusicChanged?.Invoke("DefeatMusic");
            }
        }

        /// <summary>
        /// Plays a generic applause sound effect (e.g., after a good play or substitution).
        /// </summary>
        public void PlayApplause()
        {
            AudioClip clip = GetSFXClip("Applause");
            if (clip != null)
            {
                PlayOneShot(clip, _crowdGroup);
            }
        }

        /// <summary>
        /// Plays a booing sound effect (e.g., after a controversial decision).
        /// </summary>
        public void PlayBoo()
        {
            AudioClip clip = GetSFXClip("Boo");
            if (clip != null)
            {
                PlayOneShot(clip, _crowdGroup);
            }
        }

        /// <summary>
        /// Plays the ball hitting the post or crossbar sound.
        /// </summary>
        public void PlayBallHitPost(Vector3 position)
        {
            AudioClip clip = GetSFXClip("BallHitPost");
            if (clip != null)
            {
                PlayOneShotAtPosition(clip, position, _sfxGroup, 1f);
                OnAudioPlayed?.Invoke("BallHitPost");
            }
        }

        /// <summary>
        /// Plays a slide tackle sound effect.
        /// </summary>
        public void PlaySlideTackleSound(Vector3 position)
        {
            AudioClip clip = GetSFXClip("SlideTackle");
            if (clip != null)
            {
                PlayOneShotAtPosition(clip, position, _sfxGroup, UnityEngine.Random.Range(0.9f, 1.1f));
                OnAudioPlayed?.Invoke("SlideTackle");
            }
        }

        /// <summary>
        /// Plays a menu navigation sound.
        /// </summary>
        public void PlayMenuNavigate()
        {
            AudioClip clip = GetSFXClip("MenuNavigate");
            if (clip != null)
            {
                PlayOneShot(clip, _sfxGroup);
            }
        }

        /// <summary>
        /// Plays a menu confirm sound.
        /// </summary>
        public void PlayMenuConfirm()
        {
            AudioClip clip = GetSFXClip("MenuConfirm");
            if (clip != null)
            {
                PlayOneShot(clip, _sfxGroup);
            }
        }

        /// <summary>
        /// Plays a menu cancel sound.
        /// </summary>
        public void PlayMenuCancel()
        {
            AudioClip clip = GetSFXClip("MenuCancel");
            if (clip != null)
            {
                PlayOneShot(clip, _sfxGroup);
            }
        }

        /// <summary>
        /// Stops all audio (both music and SFX) with an optional fade-out.
        /// </summary>
        public void StopAllAudio(float fadeOutDuration = 0f)
        {
            foreach (var group in _groups.Values)
            {
                if (group.source != null && group.source.isPlaying)
                {
                    if (fadeOutDuration > 0f)
                    {
                        StartCoroutine(FadeAudioSource(group.source, 0f, fadeOutDuration, true));
                    }
                    else
                    {
                        group.source.Stop();
                    }
                }
            }
        }

        /// <summary>
        /// Stops all sound effects (keeps music playing).
        /// </summary>
        public void StopAllSFX()
        {
            _sfxGroup.source.Stop();
            _crowdGroup.source.Stop();
        }

        /// <summary>
        /// Stops music playback.
        /// </summary>
        public void StopMusic()
        {
            _musicGroup.source.Stop();
        }

        /// <summary>
        /// Plays a commentary line at the specified priority.
        /// Only plays if commentary is enabled.
        /// </summary>
        public void PlayCommentary(AudioClip commentaryClip)
        {
            if (!_enableCommentary || commentaryClip == null) return;

            if (_commentaryGroup.source.isPlaying)
            {
                _commentaryGroup.source.Stop();
            }

            _commentaryGroup.source.clip = commentaryClip;
            _commentaryGroup.source.volume = _commentaryGroup.volume;
            _commentaryGroup.source.Play();
        }

        /// <summary>
        /// Sets the volume for a specific audio group by name.
        /// </summary>
        public void SetGroupVolume(string groupName, float volume)
        {
            if (_groups.TryGetValue(groupName, out AudioGroup group))
            {
                group.volume = Mathf.Clamp01(volume);
                if (group.source != null)
                {
                    group.source.volume = group.volume;
                }
            }
        }

        /// <summary>
        /// Saves current audio settings to PlayerPrefs.
        /// </summary>
        public void SaveSettings()
        {
            PlayerPrefs.SetFloat("Audio_MasterVolume", _masterVolume);
            PlayerPrefs.SetFloat("Audio_SFXVolume", _sfxVolume);
            PlayerPrefs.SetFloat("Audio_MusicVolume", _musicVolume);
            PlayerPrefs.SetFloat("Audio_CommentaryVolume", _commentaryVolume);
            PlayerPrefs.SetInt("Audio_EnableCommentary", _enableCommentary ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Loads audio settings from PlayerPrefs.
        /// </summary>
        public void LoadSettings()
        {
            MasterVolume = PlayerPrefs.GetFloat("Audio_MasterVolume", 1f);
            SFXVolume = PlayerPrefs.GetFloat("Audio_SFXVolume", 1f);
            MusicVolume = PlayerPrefs.GetFloat("Audio_MusicVolume", 0.7f);
            _commentaryVolume = PlayerPrefs.GetFloat("Audio_CommentaryVolume", 0.8f);
            _enableCommentary = PlayerPrefs.GetInt("Audio_EnableCommentary", 1) == 1;
        }

        #endregion

        #region Internal Audio Methods

        /// <summary>
        /// Retrieves an SFX clip by key, with fallback logging.
        /// </summary>
        private AudioClip GetSFXClip(string key)
        {
            if (_sfxClips.TryGetValue(key, out AudioClip clip) && clip != null)
            {
                return clip;
            }
            return null;
        }

        /// <summary>
        /// Plays a one-shot audio clip on the given group's AudioSource.
        /// Optionally modifies pitch.
        /// </summary>
        private void PlayOneShot(AudioClip clip, AudioGroup group, float pitch = 1f)
        {
            if (clip == null || group.source == null) return;
            group.source.pitch = pitch;
            group.source.PlayOneShot(clip, group.volume);
        }

        /// <summary>
        /// Plays a one-shot audio clip at a specific world position using a pooled 3D AudioSource.
        /// </summary>
        private void PlayOneShotAtPosition(AudioClip clip, Vector3 position, AudioGroup group, float pitch = 1f)
        {
            if (clip == null) return;

            AudioSource source = GetPooledSource();
            if (source != null)
            {
                source.transform.position = position;
                source.clip = clip;
                source.volume = group.volume;
                source.pitch = pitch;
                source.spatialBlend = 1f;
                source.Play();

                // Return to pool after clip finishes
                StartCoroutine(ReturnSourceToPool(source, clip.length));
            }
        }

        /// <summary>
        /// Gets an AudioSource from the object pool, or creates a new one.
        /// </summary>
        private AudioSource GetPooledSource()
        {
            foreach (AudioSource source in _sourcePool)
            {
                if (!source.isPlaying)
                {
                    return source;
                }
            }

            // Create new pooled source
            if (_sourcePool.Count < PoolSize)
            {
                GameObject poolGO = new GameObject($"PooledAudio_{_sourcePool.Count}");
                poolGO.transform.SetParent(transform);
                AudioSource newSource = poolGO.AddComponent<AudioSource>();
                newSource.playOnAwake = false;
                newSource.spatialBlend = 1f;
                newSource.rolloffMode = AudioRolloffMode.Logarithmic;
                newSource.minDistance = 1f;
                newSource.maxDistance = 50f;
                newSource.dopplerLevel = 0f;

                if (_audioMixer != null)
                {
                    AudioMixerGroup[] sfxGroups = _audioMixer.FindMatchingGroups("SFX");
                    if (sfxGroups.Length > 0)
                    {
                        newSource.outputAudioMixerGroup = sfxGroups[0];
                    }
                }

                _sourcePool.Add(newSource);
                return newSource;
            }

            Debug.LogWarning("[AudioManager] Audio source pool exhausted. Consider increasing pool size.");
            return null;
        }

        /// <summary>
        /// Coroutine to return a pooled source after playback completes.
        /// </summary>
        private System.Collections.IEnumerator ReturnSourceToPool(AudioSource source, float delay)
        {
            yield return new WaitForSeconds(delay + 0.1f);
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
        }

        /// <summary>
        /// Coroutine to fade an AudioSource volume over time.
        /// </summary>
        private System.Collections.IEnumerator FadeAudioSource(AudioSource source, float targetVolume, float duration, bool stopOnComplete = false)
        {
            float startVolume = source.volume;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                source.volume = Mathf.Lerp(startVolume, targetVolume, elapsed / duration);
                yield return null;
            }

            source.volume = targetVolume;

            if (stopOnComplete && targetVolume <= 0f)
            {
                source.Stop();
                source.volume = startVolume; // Restore for next play
            }
        }

        /// <summary>
        /// Applies a volume value to an AudioMixer exposed parameter.
        /// Converts linear 0-1 to decibel range (-80 to 0).
        /// </summary>
        private void ApplyMixerVolume(string parameter, float volume)
        {
            if (_audioMixer == null) return;

            float db = volume > 0.001f ? Mathf.Log10(volume) * 20f : -80f;
            _audioMixer.SetFloat(parameter, db);
        }

        #endregion
    }
}
