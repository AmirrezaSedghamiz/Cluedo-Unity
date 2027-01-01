using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Core;

namespace TomorrowsCrime.Simulation
{
    /// <summary>
    /// Frame-rate independent simulation controller.
    /// Drives the 20-minute SimulationClockModel and coordinates loop turnover
    /// events with all registered ILoopResetReceiver instances.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SimulationManager : MonoBehaviour
    {
        public static SimulationManager Instance { get; private set; }

        [Header("Clock Settings")]
        [Tooltip("Duration of a single investigation round in seconds. Default is 1200 (20 minutes).")]
        [SerializeField] private float caseDurationSeconds = 1200f;

        [Header("Runtime State")]
        [SerializeField] private float initialTimeScale = 1.0f;

        public SimulationClockModel Clock { get; private set; }

        public bool IsPaused
        {
            get => Clock != null && Clock.IsPaused;
            set => Clock?.SetPaused(value);
        }

        private readonly List<ILoopResetReceiver> _resetReceivers = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Clock = new SimulationClockModel(caseDurationSeconds);
            Clock.SetTimeScale(initialTimeScale);
            Clock.OnTimeExpired += HandleTimeExpired;
        }

        private void Start()
        {
            // Auto-discover existing reset receivers present in the scene
            var allMonoBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
            foreach (var mb in allMonoBehaviours)
            {
                if (mb is ILoopResetReceiver receiver && !_resetReceivers.Contains(receiver))
                {
                    _resetReceivers.Add(receiver);
                }
            }
        }

        private void Update()
        {
            Clock?.Tick(Time.deltaTime);

            // Developer speed & debug hotkeys (Editor/Debug builds only, never during typing/menus/cinematics)
            if (Application.isEditor || Debug.isDebugBuild)
            {
                var uiMgr = TomorrowsCrime.UI.Core.UIManager.Instance;
                bool uiBlocksHotkeys = uiMgr != null &&
                    (uiMgr.IsTypingInField ||
                     uiMgr.CurrentState == TomorrowsCrime.UI.Core.UIState.MainMenu ||
                     uiMgr.CurrentState == TomorrowsCrime.UI.Core.UIState.PauseMenu);
                bool cinematicActive = TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro ||
                    TomorrowsCrime.Player.CrimeSceneCinematicIntro.IsAnyPlaying;

                if (!uiBlocksHotkeys && !cinematicActive)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1)) Clock?.SetTimeScale(1.0f);
                    if (Input.GetKeyDown(KeyCode.Alpha2)) Clock?.SetTimeScale(2.0f);
                    if (Input.GetKeyDown(KeyCode.Alpha5)) Clock?.SetTimeScale(5.0f);
                    if (Input.GetKeyDown(KeyCode.P)) Clock?.TogglePause();
                }
            }
        }

        public void RegisterResetReceiver(ILoopResetReceiver receiver)
        {
            if (receiver != null && !_resetReceivers.Contains(receiver))
            {
                _resetReceivers.Add(receiver);
            }
        }

        public void UnregisterResetReceiver(ILoopResetReceiver receiver)
        {
            _resetReceivers.Remove(receiver);
        }

        public void ForceResetLoop()
        {
            Debug.Log("[SimulationManager] Loop reset triggered — notifying reset receivers.");
            Clock?.TriggerLoopTurnover();
            NotifyResetReceivers();
        }

        public void ResetSimulation()
        {
            Clock?.ResetToBeginning();
        }

        /// <summary>
        /// Resets the clock back to 00:00 and restores all registered ILoopResetReceiver
        /// objects (doors, keys, NPCs, world state) to their baseline states while preserving
        /// persistent investigation knowledge.
        /// </summary>
        public void ResetLoopAndReceivers()
        {
            Debug.Log("[SimulationManager] Restarting round and resetting all registered receivers.");
            Clock?.ResetToBeginning();
            NotifyResetReceivers();
        }

        private void NotifyResetReceivers()
        {
            // Snapshot to avoid InvalidOperationException if a receiver registers/unregisters during reset
            var receiversSnapshot = new List<ILoopResetReceiver>(_resetReceivers);
            foreach (var receiver in receiversSnapshot)
            {
                if (receiver == null) continue;
                if (receiver is UnityEngine.Object unityObj && unityObj == null) continue;
                receiver.OnLoopReset();
            }
        }

        private void HandleTimeExpired()
        {
            Debug.Log("[SimulationManager] 20-minute investigation timer expired.");
            var uiMgr = TomorrowsCrime.UI.Core.UIManager.Instance;
            if (uiMgr != null && uiMgr.CurrentState != TomorrowsCrime.UI.Core.UIState.CaseResolutionModal)
            {
                var accService = TomorrowsCrime.Investigation.CaseAccusationService.Instance;
                var truth = accService != null ? accService.CurrentGroundTruth : null;
                var expiredResult = new TomorrowsCrime.Investigation.AccusationResult
                {
                    IsCorrect = false,
                    Title = TomorrowsCrime.Localization.LocalizationManager.Pick(
                        "TIME EXPIRED — THE TRAIL HAS GONE COLD",
                        "زمان به پایان رسید — ردّ ماجرا سرد شد"),
                    DetailedResolution = truth != null
                        ? TomorrowsCrime.Localization.LocalizationManager.Pick(
                            $"Twenty minutes elapsed before you could close the case on '{truth.CaseTitle}'.\n\nThe killer slipped away into the London fog before an arrest warrant could be issued.",
                            $"بیست دقیقه گذشت پیش از آن‌که پرونده «{TomorrowsCrime.Localization.LocalizationManager.TranslateDynamicTerms(truth.CaseTitle)}» را ببندید.\n\nقاتل پیش از صدور حکم بازداشت در مه لندن ناپدید شد.")
                        : TomorrowsCrime.Localization.LocalizationManager.Pick(
                            "Twenty minutes elapsed before you could solve the mystery. The trail has gone cold.",
                            "بیست دقیقه گذشت پیش از آن‌که معما حل شود. ردّ ماجرا سرد شده است."),
                    RebuttalReason = TomorrowsCrime.Localization.LocalizationManager.Pick(
                        "The 20-minute investigation window expired.",
                        "مهلت ۲۰ دقیقه‌ای تحقیق به پایان رسید."),
                    SimSeconds = Clock != null ? Clock.ElapsedSeconds : 1200f,
                    LoopsElapsed = 1
                };
                uiMgr.ShowCaseResolutionModal(expiredResult);
            }
        }

        private void OnDestroy()
        {
            if (Clock != null)
            {
                Clock.OnTimeExpired -= HandleTimeExpired;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
