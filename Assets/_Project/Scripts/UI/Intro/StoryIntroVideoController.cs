using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Player;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Intro
{
    /// <summary>
    /// Plays the opening cinematic story video (Assets/StreamingAssets/Videos/Intro_Story_Cinematic.mp4)
    /// at the beginning of a session or on demand from the Main Menu.
    /// Temporarily pauses the investigation clock, blocks player input, mutes competing scene AudioSources,
    /// renders the letterboxed HD RenderTexture fullscreen, and supports instant Skip via Space / Esc / Button.
    /// </summary>
    public class StoryIntroVideoController : MonoBehaviour
    {
        public const string VideoRelativePath = "Videos/Intro_Story_Cinematic.mp4";
        public const string VideoRelativePathPersian = "Videos/Intro_Story_Cinematic_FA.mp4";
        private const float PrepareTimeoutSeconds = 6.0f;
        private const float SkipDebounceSeconds = 0.65f;
        private const float FadeInDuration = 0.55f;

        private static StoryIntroVideoController _instance;
        private static GameLanguage? _lastPlayedLanguage;
        public static bool HasPlayedSessionIntro { get; private set; }
        public static bool IsPlayingIntro => _instance != null && _instance._isPlaying;

        private VideoPlayer _videoPlayer;
        private AudioSource _videoAudioSource;
        private RenderTexture _renderTexture;
        private Action _onComplete;

        private bool _isPlaying;
        private bool _isPrepared;
        private float _elapsed;
        private float _prepareElapsed;
        private PlayerController _playerController;
        private readonly Dictionary<AudioSource, bool> _mutedSceneAudio = new();

        private GUIStyle _skipBtnStyle;
        private GUIStyle _loadingStyle;

        public static string GetVideoFilePath()
        {
            return GetVideoFilePath(LocalizationManager.CurrentLanguage);
        }

        public static string GetVideoFilePath(GameLanguage language)
        {
            if (language == GameLanguage.Persian)
            {
                string faPath = Path.Combine(Application.streamingAssetsPath, "Videos", "Intro_Story_Cinematic_FA.mp4");
                if (File.Exists(faPath)) return faPath;
            }
            return Path.Combine(Application.streamingAssetsPath, "Videos", "Intro_Story_Cinematic.mp4");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            HasPlayedSessionIntro = false;
            _lastPlayedLanguage = null;
            _instance = null;
        }

        public static bool ShouldPlaySessionIntro()
        {
            GameLanguage activeLang = LocalizationManager.CurrentLanguage;
            bool languageChanged = _lastPlayedLanguage.HasValue && _lastPlayedLanguage.Value != activeLang;
            return !HasPlayedSessionIntro || languageChanged;
        }

        public static void PlayStoryIntro(Action onComplete = null, bool forceReplay = false)
        {
            GameLanguage activeLang = LocalizationManager.CurrentLanguage;
            if (!forceReplay && !ShouldPlaySessionIntro())
            {
                onComplete?.Invoke();
                return;
            }

            string videoPath = GetVideoFilePath(activeLang);
            if (!File.Exists(videoPath))
            {
                Debug.LogWarning($"[StoryIntroVideoController] Intro video not found at '{videoPath}'. Proceeding directly to game.");
                HasPlayedSessionIntro = true;
                onComplete?.Invoke();
                return;
            }

            if (_instance == null)
            {
                var go = new GameObject("[StoryIntroVideoController]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<StoryIntroVideoController>();
            }

            _lastPlayedLanguage = activeLang;
            _instance.BeginPlayback(videoPath, onComplete);
        }

        private void BeginPlayback(string videoPath, Action onComplete)
        {
            CleanupPlayback(invokeCallback: false);

            HasPlayedSessionIntro = true;
            _onComplete = onComplete;
            _isPlaying = true;
            _isPrepared = false;
            _elapsed = 0f;
            _prepareElapsed = 0f;

            // Pause simulation clock while intro video plays
            if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
            {
                SimulationManager.Instance.Clock.SetPaused(true);
            }

            // Block first-person input while cinema is playing
            _playerController = FindAnyObjectByType<PlayerController>();
            if (_playerController != null)
            {
                _playerController.SetInputBlocked(true);
            }

            // Suppress 3D world rendering behind fullscreen video via shared ref-counted gate
            // (keeps Display 1 active so "No cameras rendering" never shows and MainMenu state is preserved!)
            UIManager.SetWorldRenderingSuppressed("StoryIntroVideo", true);

            // Show cursor so player can click Skip button if desired
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Create dedicated stereo AudioSource for the intro video
            if (_videoAudioSource == null)
            {
                _videoAudioSource = gameObject.AddComponent<AudioSource>();
                _videoAudioSource.playOnAwake = false;
                _videoAudioSource.loop = false;
                _videoAudioSource.spatialBlend = 0f;
                _videoAudioSource.volume = 1.0f;
            }

            // Temporarily mute all other scene AudioSources so hotel ambience & clock ticks don't clash with the film mix
            MuteOtherSceneAudioSources();

            // Allocate 1280x720 RenderTexture
            _renderTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32)
            {
                name = "StoryIntro_RT",
                filterMode = FilterMode.Bilinear
            };
            _renderTexture.Create();

            if (_videoPlayer == null)
            {
                _videoPlayer = gameObject.AddComponent<VideoPlayer>();
            }

            _videoPlayer.source = VideoSource.Url;
            _videoPlayer.url = new Uri(videoPath).AbsoluteUri;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _renderTexture;
            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = false;
            _videoPlayer.waitForFirstFrame = true;
            _videoPlayer.skipOnDrop = true;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _videoPlayer.EnableAudioTrack(0, true);
            _videoPlayer.SetTargetAudioSource(0, _videoAudioSource);

            _videoPlayer.prepareCompleted -= OnVideoPrepared;
            _videoPlayer.loopPointReached -= OnVideoFinished;
            _videoPlayer.errorReceived -= OnVideoError;
            _videoPlayer.prepareCompleted += OnVideoPrepared;
            _videoPlayer.loopPointReached += OnVideoFinished;
            _videoPlayer.errorReceived += OnVideoError;

            Debug.Log($"[StoryIntroVideoController] Preparing story intro cinematic: {videoPath}");
            _videoPlayer.Prepare();
        }

        private void MuteOtherSceneAudioSources()
        {
            var sources = FindObjectsByType<AudioSource>();
            foreach (var src in sources)
            {
                if (src == null || src == _videoAudioSource) continue;
                if (_mutedSceneAudio.ContainsKey(src)) continue;
                _mutedSceneAudio[src] = src.mute;
                src.mute = true;
            }
        }

        private void RestoreOtherSceneAudioSources()
        {
            foreach (var kvp in _mutedSceneAudio)
            {
                if (kvp.Key != null)
                {
                    kvp.Key.mute = kvp.Value;
                }
            }
            _mutedSceneAudio.Clear();
        }

        private void OnVideoPrepared(VideoPlayer source)
        {
            if (!_isPlaying) return;
            _isPrepared = true;
            MuteOtherSceneAudioSources(); // Catch any late-spawned ambience sources
            source.Play();
            Debug.Log($"[StoryIntroVideoController] Story intro started ({source.length:F1}s).");
        }

        private void OnVideoFinished(VideoPlayer source)
        {
            if (!_isPlaying) return;
            Debug.Log("[StoryIntroVideoController] Story intro completed.");
            CleanupPlayback(invokeCallback: true);
        }

        private void OnVideoError(VideoPlayer source, string message)
        {
            if (!_isPlaying) return;
            Debug.LogWarning($"[StoryIntroVideoController] Video playback error: {message}. Continuing cleanly to gameplay.");
            CleanupPlayback(invokeCallback: true);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            // Keep simulation clock firmly paused even if GameSessionManager resets simulation immediately after starting us
            if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null && !SimulationManager.Instance.Clock.IsPaused)
            {
                SimulationManager.Instance.Clock.SetPaused(true);
            }

            if (_playerController != null)
            {
                _playerController.SetInputBlocked(true);
            }

            _elapsed += Time.unscaledDeltaTime;

            if (!_isPrepared)
            {
                _prepareElapsed += Time.unscaledDeltaTime;
                if (_prepareElapsed > PrepareTimeoutSeconds)
                {
                    Debug.LogWarning("[StoryIntroVideoController] Timed out preparing intro video. Skipping cleanly.");
                    CleanupPlayback(invokeCallback: true);
                    return;
                }
            }
            else if (_videoPlayer != null && _videoPlayer.length > 0.5 && _elapsed > (float)_videoPlayer.length + 8.0f)
            {
                Debug.LogWarning("[StoryIntroVideoController] Playback watchdog expired before loopPointReached. Finishing cleanly.");
                CleanupPlayback(invokeCallback: true);
                return;
            }

            // Allow instant skip after brief startup debounce
            if (_elapsed >= SkipDebounceSeconds)
            {
                if (Input.GetKeyDown(KeyCode.Space) ||
                    Input.GetKeyDown(KeyCode.Escape) ||
                    Input.GetKeyDown(KeyCode.Return))
                {
                    Debug.Log("[StoryIntroVideoController] Story intro skipped by player.");
                    CleanupPlayback(invokeCallback: true);
                }
            }
        }

        private void CleanupPlayback(bool invokeCallback, bool isTeardown = false)
        {
            bool wasPlaying = _isPlaying;
            _isPlaying = false;
            _isPrepared = false;

            if (_videoPlayer != null)
            {
                _videoPlayer.prepareCompleted -= OnVideoPrepared;
                _videoPlayer.loopPointReached -= OnVideoFinished;
                _videoPlayer.errorReceived -= OnVideoError;
                if (_videoPlayer.isPlaying) _videoPlayer.Stop();
                _videoPlayer.targetTexture = null;
                _videoPlayer.url = string.Empty;
                Destroy(_videoPlayer);
                _videoPlayer = null;
            }

            UIManager.SetWorldRenderingSuppressed("StoryIntroVideo", false);

            if (_videoAudioSource != null && _videoAudioSource.isPlaying)
            {
                _videoAudioSource.Stop();
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }

            RestoreOtherSceneAudioSources();

            if (wasPlaying && !isTeardown)
            {
                UIState uiState = UIManager.Instance != null ? UIManager.Instance.CurrentState : UIState.InGameHUD;
                bool inGameplay = uiState == UIState.InGameHUD && !CrimeSceneCinematicIntro.IsAnyPlaying;

                if (inGameplay)
                {
                    if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
                    {
                        SimulationManager.Instance.Clock.SetPaused(false);
                    }
                    if (_playerController != null)
                    {
                        _playerController.SetInputBlocked(false);
                    }
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                else if (!CrimeSceneCinematicIntro.IsAnyPlaying)
                {
                    if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
                    {
                        SimulationManager.Instance.Clock.SetPaused(true);
                    }
                    if (_playerController != null)
                    {
                        _playerController.SetInputBlocked(true);
                    }
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }

            var callback = _onComplete;
            _onComplete = null;
            if (invokeCallback)
            {
                callback?.Invoke();
            }
        }

        private void OnGUI()
        {
            if (!_isPlaying) return;

            GUI.depth = -250;

            // Pitch-black theater backdrop covering the entire viewport
            Rect full = new Rect(0f, 0f, Screen.width, Screen.height);
            UITheme.DrawSolidRect(full, new Color(0.01f, 0.012f, 0.02f, 1f));

            if (_isPrepared && _renderTexture != null)
            {
                // Preserve exact 16:9 aspect ratio cleanly on any monitor or docked Unity Game view
                float videoAspect = 16f / 9f;
                float screenAspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
                Rect drawRect;
                if (screenAspect > videoAspect)
                {
                    float h = Screen.height;
                    float w = h * videoAspect;
                    drawRect = new Rect((Screen.width - w) * 0.5f, 0f, w, h);
                }
                else
                {
                    float w = Screen.width;
                    float h = w / videoAspect;
                    drawRect = new Rect(0f, (Screen.height - h) * 0.5f, w, h);
                }

                GUI.DrawTexture(drawRect, _renderTexture, ScaleMode.StretchToFill, alphaBlend: false);

                // Smooth black fade-in on opening 0.45s
                float fadeIn = 1f - Mathf.Clamp01(_elapsed / FadeInDuration);
                if (fadeIn > 0.005f)
                {
                    UITheme.DrawSolidRect(full, new Color(0.01f, 0.012f, 0.02f, fadeIn));
                }
            }
            else
            {
                _loadingStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 14,
                    normal = { textColor = UITheme.BrassHighlight }
                };
                UITheme.EnsureFont(_loadingStyle);
                _loadingStyle.alignment = TextAnchor.MiddleCenter;
                GUI.Label(full, UITheme.T("MERIDIAN HOUSE  ·  1928", "هتل مریدین  ·  1928"), _loadingStyle);
            }

            // Sleek bottom-right Art Deco Skip Intro button (appears softly after debounce)
            if (_elapsed >= SkipDebounceSeconds)
            {
                float btnAlpha = Mathf.Clamp01((_elapsed - SkipDebounceSeconds) / 0.5f);
                float btnW = 205f;
                float btnH = 34f;
                Rect btnRect = new Rect(Screen.width - btnW - 24f, Screen.height - btnH - 18f, btnW, btnH);

                Color prevBg = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, btnAlpha * 0.88f);
                UITheme.DrawSolidRect(btnRect, new Color(0.05f, 0.07f, 0.11f, 0.84f));
                UITheme.DrawOrnateFrame(btnRect, UITheme.PolishedBrass, UITheme.BrassHighlight, 1.2f);

                _skipBtnStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = UITheme.BrassHighlight },
                    hover = { textColor = UITheme.TextIvory }
                };
                UITheme.EnsureFont(_skipBtnStyle);
                _skipBtnStyle.alignment = TextAnchor.MiddleCenter;

                if (GUI.Button(btnRect, UITheme.T("SKIP INTRO  [SPACE / ESC]", "رد کردن ویدیو  [SPACE / ESC]"), _skipBtnStyle))
                {
                    Debug.Log("[StoryIntroVideoController] Story intro skipped via Skip button.");
                    CleanupPlayback(invokeCallback: true);
                }
                GUI.color = prevBg;
            }
        }

        private void OnDestroy()
        {
            CleanupPlayback(invokeCallback: false, isTeardown: true);
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
