using System;
using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Core;
using TomorrowsCrime.Events;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Procedural.Hotel;
using TomorrowsCrime.Procedural.NPCs;
using TomorrowsCrime.Procedural.Objects;
using TomorrowsCrime.Procedural.Mystery;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Intro;

namespace TomorrowsCrime.Procedural.Core
{
    public enum SessionGameMode
    {
        ProceduralHotelCase,
        ClassicLobbyPrototype
    }

    /// <summary>
    /// Master investigation session coordinator.
    /// Bridges the procedural generation pipeline with runtime gameplay,
    /// instantiating multi-floor hotel architecture, populating clue items,
    /// binding NPC ecosystem routines, and initializing ground truth for accusation resolution.
    /// </summary>
    public class GameSessionManager : MonoBehaviour, ILoopResetReceiver
    {
        private static GameSessionManager _instance;
        public static GameSessionManager Instance => _instance;

        [Header("Mode Configuration")]
        [SerializeField] private SessionGameMode activeMode = SessionGameMode.ProceduralHotelCase;

        [Header("Active Case State")]
        [SerializeField] private string activeSeedCode = "TC-1A2B3C4D";
        private GeneratedInvestigation _currentInvestigation;
        private GameObject _spawnedWorldRoot;

        [Serializable]
        public struct NamedMaterial
        {
            public string Key;
            public Material Material;
        }

        [Header("Material Library (Standalone Build Support)")]
        [SerializeField] private List<NamedMaterial> bakedMaterials = new();

        public GeneratedInvestigation CurrentInvestigation => _currentInvestigation;
        public string ActiveSeedCode => activeSeedCode;
        public SessionGameMode ActiveMode => activeMode;

        public void SetBakedMaterials(Dictionary<string, Material> mats)
        {
            bakedMaterials.Clear();
            if (mats == null) return;
            foreach (var kvp in mats)
            {
                if (kvp.Value != null)
                {
                    bakedMaterials.Add(new NamedMaterial { Key = kvp.Key, Material = kvp.Value });
                }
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
        }

        private void Start()
        {
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.RegisterResetReceiver(this);
            }

            // If starting in procedural mode, initialize baseline world silently behind the Main Menu
            if (activeMode == SessionGameMode.ProceduralHotelCase && _currentInvestigation == null)
            {
                var seed = InvestigationSeed.FromCode(activeSeedCode);
                bool showMainMenuFirst = !Application.isBatchMode &&
                                         (UIManager.Instance == null || UIManager.Instance.CurrentState == UIState.MainMenu);
                InitializeInvestigation(seed, playFanfare: false, triggerIntroCinematics: false);
                if (showMainMenuFirst)
                {
                    if (UIManager.Instance != null) UIManager.Instance.SetState(UIState.MainMenu);
                    if (SimulationManager.Instance != null) SimulationManager.Instance.IsPaused = true;
                }
            }
        }

        private void OnDestroy()
        {
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.UnregisterResetReceiver(this);
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private bool _hasEnteredGameplayOnce;
        public bool HasEnteredGameplayOnce => _hasEnteredGameplayOnce;

        public void PrepareNewCaseOnMenu()
        {
            var seed = InvestigationSeed.GenerateRandom();
            activeSeedCode = seed.SeedCode;
            activeMode = SessionGameMode.ProceduralHotelCase;
            InitializeInvestigation(seed, playFanfare: false, triggerIntroCinematics: false);
            if (SimulationManager.Instance != null) SimulationManager.Instance.IsPaused = true;
        }

        public void LaunchGameplayFromMenu(bool startFreshCase)
        {
            bool shouldTriggerCinematic = startFreshCase || !_hasEnteredGameplayOnce;
            _hasEnteredGameplayOnce = true;

            if (startFreshCase || _currentInvestigation == null)
            {
                UIManager.Instance?.SetState(UIState.InGameHUD);
                var seed = InvestigationSeed.GenerateRandom();
                activeSeedCode = seed.SeedCode;
                activeMode = SessionGameMode.ProceduralHotelCase;
                InitializeInvestigation(seed, playFanfare: true, triggerIntroCinematics: true);
                return;
            }

            UIManager.Instance?.SetState(UIState.InGameHUD);
            if (shouldTriggerCinematic)
            {
                SimulationManager.Instance?.ResetSimulation();
                TriggerOpeningCinematicsForActiveCase();
            }
        }

        public void StartNewProceduralCase(InvestigationSeed specificSeed = null)
        {
            var seed = specificSeed ?? InvestigationSeed.GenerateRandom();
            activeSeedCode = seed.SeedCode;
            activeMode = SessionGameMode.ProceduralHotelCase;
            _hasEnteredGameplayOnce = true;

            InitializeInvestigation(seed, playFanfare: true, triggerIntroCinematics: true);
        }

        public void InitializeInvestigation(InvestigationSeed seed, bool playFanfare = true, bool triggerIntroCinematics = false)
        {
            if (seed == null) seed = InvestigationSeed.GenerateRandom();
            activeSeedCode = seed.SeedCode;

            Debug.Log($"[GameSessionManager] Initializing investigation with Seed '{seed.SeedCode}'...");

            // 1. Generate Investigation Data Payload
            _currentInvestigation = GenerationPipeline.GenerateInvestigation(seed);

            // 2. Setup Ground Truth in CaseAccusationService
            if (CaseAccusationService.Instance != null)
            {
                CaseAccusationService.Instance.SetGroundTruth(_currentInvestigation.GroundTruth);
            }

            // 3. Bind Causal Events to Event Engine (re-bound with resolved door ID after world build in ProceduralHotelCase mode)
            var eventScheduler = FindAnyObjectByType<CausalEventScheduler>();
            string resolvedDoorId = null;

            // 4. Update Developer Inspector UI if present
            var inspector = TomorrowsCrime.Procedural.Debugging.GenerationInspectorUI.Instance;
            if (inspector != null)
            {
                inspector.SetInvestigation(_currentInvestigation);
            }

            // 5. Build physical 4-floor procedural hotel environment
            if (activeMode == SessionGameMode.ProceduralHotelCase)
            {
                if (_spawnedWorldRoot != null)
                {
                    _spawnedWorldRoot.SetActive(false);
                    Destroy(_spawnedWorldRoot);
                }

                // Deactivate static prototype lobby if present
                var staticLobby = GameObject.Find("[Environment_HotelLobby]");
                if (staticLobby != null)
                {
                    staticLobby.SetActive(false);
                }

                // Clear stale door/key baselines from any previous case so locked doors never leak across cases
                World.WorldStateManager.Instance?.Registry.Clear();

                var mats = ResolveMaterials();
                _spawnedWorldRoot = GenerationPipeline.BuildPlayableWorld(_currentInvestigation, null, mats);
                resolvedDoorId = FindMatchingDoorId(_spawnedWorldRoot, _currentInvestigation.GroundTruth);

                // Position player at the active crime scene beside the victim's body in a doorway-safe, collision-free spot
                Vector3 bodyPos = _currentInvestigation.GroundTruth.CrimeSceneBodyPosition;
                Vector3 spawnPos = NPCPopulationGenerator.GetCrimeScenePlayerSpawnPosition(_currentInvestigation.GroundTruth, _currentInvestigation.Rooms);
                Quaternion spawnRot = Quaternion.LookRotation((bodyPos - spawnPos).normalized, Vector3.up);
                spawnRot = Quaternion.Euler(0f, spawnRot.eulerAngles.y, 0f);

                var player = FindAnyObjectByType<Player.PlayerController>();
                if (player != null)
                {
                    player.SetSpawnPose(spawnPos, spawnRot);
                    if (triggerIntroCinematics)
                    {
                        TriggerOpeningCinematicsForActiveCase();
                    }
                }
            }

            // 5b. Schedule compiled causal events using the resolved procedural door ID
            if (eventScheduler != null)
            {
                var compiledEvents = ScenarioEventBridge.CompileScenarioEvents(_currentInvestigation.GroundTruth, resolvedDoorId);
                eventScheduler.ClearScheduledEvents();
                foreach (var evt in compiledEvents)
                {
                    eventScheduler.ScheduleEvent(evt);
                }
                Debug.Log($"[GameSessionManager] Bound {compiledEvents.Count} procedural scenario events to scheduler (doorId='{resolvedDoorId ?? "default"}').");
            }

            // 6. Reset simulation clock to 00:00 (20-minute investigation window)
            SimulationManager.Instance?.ResetSimulation();
            if (SimulationManager.Instance != null && (triggerIntroCinematics || playFanfare))
            {
                SimulationManager.Instance.IsPaused = false;
            }

            if (playFanfare)
            {
                if (!StoryIntroVideoController.IsPlayingIntro)
                {
                    AudioManager.Instance?.PlayEvidenceDiscovery();
                }
                UIManager.Instance?.ShowToast(
                    TomorrowsCrime.Localization.LocalizationManager.Pick("NEW CASE INITIATED", "پرونده جدید آغاز شد"),
                    TomorrowsCrime.Localization.LocalizationManager.Pick(
                        $"Meridian House generated for Seed: {seed.SeedCode}. Case: '{_currentInvestigation.GroundTruth.CaseTitle}'.",
                        $"هتل مریدین برای کد پرونده {seed.SeedCode} آماده شد."),
                    TomorrowsCrime.UI.Styling.UITheme.BrassHighlight);
            }
        }

        private void TriggerOpeningCinematicsForActiveCase()
        {
            if (_currentInvestigation == null || _currentInvestigation.GroundTruth == null) return;
            var player = FindAnyObjectByType<Player.PlayerController>();
            if (player == null) return;

            var intro = player.GetComponent<Player.CrimeSceneCinematicIntro>();
            if (intro == null) intro = player.gameObject.AddComponent<Player.CrimeSceneCinematicIntro>();
            var capturedTruth = _currentInvestigation.GroundTruth;
            Vector3 capturedBodyPos = capturedTruth.CrimeSceneBodyPosition;

            if (!StoryIntroVideoController.HasPlayedSessionIntro)
            {
                StoryIntroVideoController.PlayStoryIntro(() =>
                {
                    UIManager.Instance?.SetState(UIState.InGameHUD);
                    if (player != null)
                    {
                        player.SetInputBlocked(false);
                    }
                    if (SimulationManager.Instance != null)
                    {
                        SimulationManager.Instance.IsPaused = false;
                    }
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    UIManager.Instance?.ShowToast(
                        TomorrowsCrime.Localization.LocalizationManager.Pick("CRIME SCENE SECURED", "صحنه جرم ایمن‌سازی شد"),
                        TomorrowsCrime.Localization.LocalizationManager.Pick(
                            "Examine the body, question the officers on scene, and solve the case within 20 minutes.",
                            "جسد را بررسی کنید، از مأموران بازجویی کنید و ظرف ۲۰ دقیقه پرونده را حل نمایید."),
                        TomorrowsCrime.UI.Styling.UITheme.BrassHighlight
                    );
                });
            }
            else
            {
                intro.PlayIntro(capturedTruth, capturedBodyPos, player);
            }
        }

        private static string FindMatchingDoorId(GameObject worldRoot, MysteryGroundTruth truth)
        {
            if (worldRoot == null || truth == null) return null;
            string requiredAccessKeyId = truth.RequiredAccessKeyId ?? string.Empty;
            string expectedKeyId = requiredAccessKeyId.Replace("obj_", "");
            string roomToken = (truth.CrimeSceneRoomId ?? string.Empty) switch
            {
                "room_guest_101" => "room101",
                "room_guest_102" => "room102",
                "room_guest_103" => "room103",
                "room_staff_office" => "office",
                "room_utility" => "utility",
                _ => string.Empty
            };
            var doors = worldRoot.GetComponentsInChildren<TomorrowsCrime.World.InteractableDoor>(true);
            foreach (var door in doors)
            {
                if (door == null) continue;
                if (!string.IsNullOrEmpty(expectedKeyId) &&
                    (door.RequiredKeyId == expectedKeyId || door.RequiredKeyId == requiredAccessKeyId))
                {
                    return door.DoorId;
                }
            }
            foreach (var door in doors)
            {
                if (door == null) continue;
                if (!string.IsNullOrEmpty(roomToken) && !string.IsNullOrEmpty(door.DoorId) &&
                    door.DoorId.IndexOf(roomToken, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return door.DoorId;
                }
            }
            return null;
        }

        private Dictionary<string, Material> ResolveMaterials()
        {
            var dict = new Dictionary<string, Material>();

            // 1. Prefer serialized material library (works in standalone builds & Editor)
            if (bakedMaterials != null && bakedMaterials.Count > 0)
            {
                foreach (var entry in bakedMaterials)
                {
                    if (!string.IsNullOrEmpty(entry.Key) && entry.Material != null)
                    {
                        dict[entry.Key] = entry.Material;
                    }
                }
                if (dict.Count > 0) return dict;
            }

            // 2. Fallback to Resources/Materials if authored in a standalone build
            var resourceMats = Resources.LoadAll<Material>("Materials");
            if (resourceMats != null && resourceMats.Length > 0)
            {
                foreach (var mat in resourceMats)
                {
                    if (mat == null) continue;
                    string key = mat.name.StartsWith("M_") ? mat.name.Substring(2) : mat.name;
                    dict[key] = mat;
                }
                if (dict.Count > 0) return dict;
            }

#if UNITY_EDITOR
            // 3. Editor fallback: generate or load from ArtAssetSetup
            var type = System.Type.GetType("TomorrowsCrime.EditorTools.ArtAssetSetup, TomorrowsCrime.Editor");
            if (type != null)
            {
                var method = type.GetMethod("CreateOrUpdateMaterials", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (method != null)
                {
                    return method.Invoke(null, null) as Dictionary<string, Material> ?? dict;
                }
            }
#else
            Debug.LogWarning("[GameSessionManager] No baked or Resources materials found for standalone build.");
#endif
            return dict;
        }

        public void OnLoopReset()
        {
            // Keep active crime scene entrance door unlocked & open across 20-minute round restarts
            if (_spawnedWorldRoot != null && _currentInvestigation != null && _currentInvestigation.GroundTruth != null)
            {
                CrimeSceneBuilder.UnlockCrimeSceneDoor(_spawnedWorldRoot.transform, _currentInvestigation.GroundTruth, _currentInvestigation.Rooms);
            }
            Debug.Log($"[GameSessionManager] Resetting case states for Loop turnover (crime scene door preserved open).");
        }
    }
}
