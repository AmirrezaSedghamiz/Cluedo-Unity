using System;
using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Player;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;

namespace TomorrowsCrime.UI.Core
{
    [Serializable]
    public class NotificationToast
    {
        public string Title { get; set; }
        public string Message { get; set; }
        public float TimeRemaining { get; set; }
        public float TotalDuration { get; set; }
        public Color AccentColor { get; set; }
    }

    /// <summary>
    /// Central manager for UI presentation, screen state transitions, cursor arbitration,
    /// and player input coordination.
    /// Ensures modal views do not leak inputs into first-person gameplay.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class UIManager : MonoBehaviour, ILoopResetReceiver
    {
        private static UIManager _instance;
        public static UIManager Instance => _instance;

        private static readonly HashSet<string> _worldRenderSuppressionReasons = new();
        private static Camera _suppressedWorldCamera;
        private static int _savedWorldCullingMask = ~0;
        private static CameraClearFlags _savedWorldClearFlags = CameraClearFlags.Skybox;
        private static Color _savedWorldBgColor = Color.black;

        public static bool IsWorldRenderingSuppressed => _worldRenderSuppressionReasons.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCameraGate()
        {
            _worldRenderSuppressionReasons.Clear();
            _suppressedWorldCamera = null;
            _savedWorldCullingMask = ~0;
            _savedWorldClearFlags = CameraClearFlags.Skybox;
            _savedWorldBgColor = Color.black;
        }

        public static void SetWorldRenderingSuppressed(string reason, bool suppressed)
        {
            if (string.IsNullOrEmpty(reason)) return;

            if (suppressed)
            {
                _worldRenderSuppressionReasons.Add(reason);
                EnsureWorldCameraSuppressed();
            }
            else
            {
                _worldRenderSuppressionReasons.Remove(reason);
                if (_worldRenderSuppressionReasons.Count == 0 && _suppressedWorldCamera != null)
                {
                    _suppressedWorldCamera.cullingMask = _savedWorldCullingMask;
                    _suppressedWorldCamera.clearFlags = _savedWorldClearFlags;
                    _suppressedWorldCamera.backgroundColor = _savedWorldBgColor;
                    _suppressedWorldCamera = null;
                }
            }
        }

        private static void EnsureWorldCameraSuppressed()
        {
            Camera cam = Camera.main ?? FindAnyObjectByType<Camera>();
            if (cam == null) return;
            if (_suppressedWorldCamera == cam && cam.cullingMask == 0) return;

            if (_suppressedWorldCamera != null && _suppressedWorldCamera != cam)
            {
                _suppressedWorldCamera.cullingMask = _savedWorldCullingMask;
                _suppressedWorldCamera.clearFlags = _savedWorldClearFlags;
                _suppressedWorldCamera.backgroundColor = _savedWorldBgColor;
            }

            _suppressedWorldCamera = cam;
            if (cam.cullingMask != 0)
            {
                _savedWorldCullingMask = cam.cullingMask;
                _savedWorldClearFlags = cam.clearFlags;
                _savedWorldBgColor = cam.backgroundColor;
            }
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }

        [Header("State")]
        [SerializeField] private UIState currentState = UIState.MainMenu;
        [SerializeField] private bool startInMainMenu = true;

        public UIState CurrentState => currentState;
        public bool IsModalOpen => currentState != UIState.InGameHUD;
        public bool IsTypingInField { get; set; }

        public event Action<UIState, UIState> OnStateChanged;

        private UIState _previousState = UIState.InGameHUD;
        private PlayerController _playerController;
        private EvidenceDefinition _currentInspectedEvidence;
        private TomorrowsCrime.NPC.NPCController _currentInteractingNpc;
        private readonly List<NotificationToast> _activeToasts = new();

        public IReadOnlyList<NotificationToast> ActiveToasts => _activeToasts.AsReadOnly();
        public EvidenceDefinition CurrentInspectedEvidence => _currentInspectedEvidence;
        public TomorrowsCrime.NPC.NPCController CurrentInteractingNpc => _currentInteractingNpc;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (startInMainMenu || !Application.isBatchMode)
            {
                currentState = UIState.MainMenu;
            }
        }

        private void Start()
        {
            FindPlayerController();

            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.RegisterResetReceiver(this);
            }

            SubscribeToInvestigationEvents();

            // Always launch cleanly into the AAA Start Menu when entering Play Mode (even if currentState was already MainMenu)
            UIState initialState = (startInMainMenu || !Application.isBatchMode) ? UIState.MainMenu : UIState.InGameHUD;
            currentState = initialState;
            ApplyStateSideEffects(UIState.InGameHUD, initialState);
        }

        private void OnDestroy()
        {
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.UnregisterResetReceiver(this);
            }

            UnsubscribeFromInvestigationEvents();

            if (_instance == this)
            {
                SetWorldRenderingSuppressed("MainMenu", false);
                SetWorldRenderingSuppressed("StoryIntroVideo", false);
                _instance = null;
            }
        }

        private void FindPlayerController()
        {
            if (_playerController == null)
            {
                _playerController = FindAnyObjectByType<PlayerController>();
            }
        }

        private void SubscribeToInvestigationEvents()
        {
            var knowledge = InvestigationKnowledgeService.Instance;
            if (knowledge != null)
            {
                knowledge.OnNewEvidenceDiscoveredNotification += HandleNewEvidenceDiscovered;
                knowledge.OnObservationNotification += HandleObservationNotification;
            }
        }

        private void UnsubscribeFromInvestigationEvents()
        {
            var knowledge = InvestigationKnowledgeService.Instance;
            if (knowledge != null)
            {
                knowledge.OnNewEvidenceDiscoveredNotification -= HandleNewEvidenceDiscovered;
                knowledge.OnObservationNotification -= HandleObservationNotification;
            }
        }

        private void Update()
        {
            UpdateToasts(Time.unscaledDeltaTime);
            HandleGlobalShortcuts();

            if (IsWorldRenderingSuppressed)
            {
                EnsureWorldCameraSuppressed();
            }

            // Self-healing cursor unlock guard so menus/modals never stay trapped with a locked cursor
            if (currentState != UIState.InGameHUD)
            {
                if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                if (_playerController == null) FindPlayerController();
                if (_playerController != null && !_playerController.IsInputBlocked)
                {
                    _playerController.SetInputBlocked(true);
                }
            }
        }

        private void UpdateToasts(float deltaTime)
        {
            for (int i = _activeToasts.Count - 1; i >= 0; i--)
            {
                _activeToasts[i].TimeRemaining -= deltaTime;
                if (_activeToasts[i].TimeRemaining <= 0f)
                {
                    _activeToasts.RemoveAt(i);
                }
            }
        }

        private void HandleGlobalShortcuts()
        {
            if (IsTypingInField ||
                InputBindings.IsListeningForRebind ||
                TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro ||
                TomorrowsCrime.Player.CrimeSceneCinematicIntro.IsAnyPlaying)
            {
                return;
            }

            // Notebook toggle shortcut (rebindable, plus N fallback when N isn't bound elsewhere)
            if (InputBindings.GetKeyDown(ControlAction.CaseDossier) || (!InputBindings.IsKeyBound(KeyCode.N) && Input.GetKeyDown(KeyCode.N)))
            {
                if (currentState == UIState.InGameHUD)
                {
                    SetState(UIState.InvestigationNotebook);
                }
                else if (currentState == UIState.InvestigationNotebook)
                {
                    SetState(UIState.InGameHUD);
                }
            }

            // Escape navigation
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleEscape();
            }
        }

        public void HandleEscape()
        {
            switch (currentState)
            {
                case UIState.InGameHUD:
                    SetState(UIState.PauseMenu);
                    break;

                case UIState.PauseMenu:
                    SetState(UIState.InGameHUD);
                    break;

                case UIState.SettingsMenu:
                    SetState(_previousState == UIState.MainMenu ? UIState.MainMenu : UIState.PauseMenu);
                    break;

                case UIState.InvestigationNotebook:
                    SetState(UIState.InGameHUD);
                    break;

                case UIState.EvidenceDetailModal:
                    CloseModal();
                    break;

                case UIState.NPCDialogueModal:
                    CloseModal();
                    break;

                case UIState.CaseResolutionModal:
                    CloseModal();
                    break;

                case UIState.LoopSummaryOverlay:
                    SetState(UIState.InGameHUD);
                    break;
            }
        }

        public void SetState(UIState newState)
        {
            if (currentState == newState) return;

            UIState oldState = currentState;
            _previousState = oldState;
            currentState = newState;
            IsTypingInField = false;

            ApplyStateSideEffects(oldState, newState);
            OnStateChanged?.Invoke(oldState, newState);
        }

        private void ApplyStateSideEffects(UIState oldState, UIState newState)
        {
            FindPlayerController();

            // 1. Cursor & Input Management
            bool inCinematic = TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro ||
                               TomorrowsCrime.Player.CrimeSceneCinematicIntro.IsAnyPlaying;
            if (newState == UIState.InGameHUD)
            {
                if (!inCinematic)
                {
                    if (_playerController != null)
                    {
                        _playerController.SetInputBlocked(false);
                    }
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
            else
            {
                if (_playerController != null)
                {
                    _playerController.SetInputBlocked(true);
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                if (newState == UIState.InvestigationNotebook || newState == UIState.EvidenceDetailModal)
                {
                    TomorrowsCrime.Audio.AudioManager.Instance?.PlayPaperRustle();
                }
            }

            // 2. Simulation Pause Management (Pause clock on Main Menu, Pause Menu, and Settings)
            bool suppressForMenu = newState == UIState.MainMenu ||
                                   (newState == UIState.SettingsMenu && _previousState == UIState.MainMenu);
            SetWorldRenderingSuppressed("MainMenu", suppressForMenu);

            bool shouldPauseSim = newState == UIState.MainMenu ||
                                  newState == UIState.PauseMenu ||
                                  (newState == UIState.SettingsMenu && (_previousState == UIState.PauseMenu || _previousState == UIState.MainMenu));
            if (shouldPauseSim)
            {
                if (SimulationManager.Instance != null)
                {
                    SimulationManager.Instance.IsPaused = true;
                }
            }
            else if (newState == UIState.InGameHUD)
            {
                if (SimulationManager.Instance != null && !inCinematic)
                {
                    SimulationManager.Instance.IsPaused = false;
                }
            }
        }

        public void ShowEvidenceModal(EvidenceDefinition definition)
        {
            if (definition == null) return;
            _currentInspectedEvidence = definition;
            SetState(UIState.EvidenceDetailModal);
        }

        public void ShowDialogueModal(TomorrowsCrime.NPC.NPCController npc)
        {
            if (npc == null) return;
            _currentInteractingNpc = npc;
            SetState(UIState.NPCDialogueModal);
            TomorrowsCrime.Audio.AudioManager.Instance?.PlayPaperRustle();
        }

        public void ShowCaseResolutionModal(TomorrowsCrime.Investigation.AccusationResult result)
        {
            if (result == null) return;
            var resolutionView = FindAnyObjectByType<TomorrowsCrime.UI.Modals.CaseResolutionModalView>();
            if (resolutionView != null)
            {
                resolutionView.SetResult(result);
            }
            SetState(UIState.CaseResolutionModal);
        }

        public void CloseModal()
        {
            if (_currentInteractingNpc != null)
            {
                _currentInteractingNpc.EndConversation();
                _currentInteractingNpc = null;
            }
            _currentInspectedEvidence = null;
            SetState(_previousState == UIState.InvestigationNotebook ? UIState.InvestigationNotebook : UIState.InGameHUD);
        }

        public void ShowToast(string title, string message, Color accentColor, float duration = 4.5f)
        {
            // Deduplicate identical active toasts by refreshing their timer & accent
            for (int i = 0; i < _activeToasts.Count; i++)
            {
                if (_activeToasts[i].Title == title && _activeToasts[i].Message == message)
                {
                    var t = _activeToasts[i];
                    t.TimeRemaining = duration;
                    t.TotalDuration = duration;
                    t.AccentColor = accentColor;
                    _activeToasts[i] = t;
                    return;
                }
            }

            _activeToasts.Insert(0, new NotificationToast
            {
                Title = title,
                Message = message,
                TimeRemaining = duration,
                TotalDuration = duration,
                AccentColor = accentColor
            });

            if (_activeToasts.Count > 3)
            {
                _activeToasts.RemoveAt(_activeToasts.Count - 1);
            }
        }

        private void HandleNewEvidenceDiscovered(DiscoveredEvidenceRecord record)
        {
            string itemTitle = TomorrowsCrime.UI.Styling.UITheme.FormatReadableText(record.Definition.DisplayName);
            string dossierTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);
            ShowToast(
                TomorrowsCrime.Localization.LocalizationManager.Pick("EVIDENCE CATALOGED", "سرنخ جدید ثبت شد"),
                TomorrowsCrime.Localization.LocalizationManager.Pick(
                    $"{itemTitle} has been added to your investigation notebook. {dossierTag}",
                    $"«{itemTitle}» به پرونده تحقیقات شما اضافه شد. {dossierTag}"),
                new Color(0.71f, 0.60f, 0.38f, 1.0f) // Muted Brass
            );
        }

        private void HandleObservationNotification(string description)
        {
            ShowToast(
                TomorrowsCrime.Localization.LocalizationManager.Pick("EVENT WITNESSED", "مشاهده جدید ثبت شد"),
                TomorrowsCrime.UI.Styling.UITheme.FormatReadableText(description),
                new Color(0.43f, 0.61f, 0.60f, 1.0f) // Desaturated Teal
            );
        }

        public void TriggerLoopResetFromMenu()
        {
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.ResetLoopAndReceivers();
                SetState(UIState.InGameHUD);
                ShowToast(
                    TomorrowsCrime.Localization.LocalizationManager.Pick("ROUND RESET", "شروع مجدد نوبت"),
                    TomorrowsCrime.Localization.LocalizationManager.Pick(
                        "The 20-minute round has returned to baseline. Persistent investigation data preserved.",
                        "زمان ۲۰ دقیقه‌ای پرونده از نو آغاز شد. تمام سرنخ‌های کشف‌شده شما حفظ شده است."),
                    new Color(0.85f, 0.60f, 0.29f, 1.0f));
            }
        }

        public void OnLoopReset()
        {
            // Close any open transient inspection modals on reset
            if (currentState == UIState.EvidenceDetailModal)
            {
                CloseModal();
            }

            ShowToast(
                TomorrowsCrime.Localization.LocalizationManager.Pick("LOOP RESTARTED", "بازگشت زمان پرونده"),
                TomorrowsCrime.Localization.LocalizationManager.Pick(
                    "Time reverted to 12:00:00. Meridian House returned to baseline conditions.",
                    "زمان به نیمه‌شب بازگشت و هتل مریدین به وضعیت اولیه برگشت."),
                new Color(0.85f, 0.60f, 0.29f, 1.0f));
        }
    }
}
