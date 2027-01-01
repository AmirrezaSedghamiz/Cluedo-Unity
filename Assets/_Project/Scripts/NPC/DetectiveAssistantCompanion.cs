using UnityEngine;
using UnityEngine.AI;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Player;
using TomorrowsCrime.Procedural.NPCs;
using TomorrowsCrime.Settings;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;
using TomorrowsCrime.World;

namespace TomorrowsCrime.NPC
{
    /// <summary>
    /// Companion controller for Detective Partner Arthur Finch (npc_assistant_arthur).
    /// Provides:
    /// - Optional polite Follow / Wait accompaniment through the hotel (stays ~2.6m away, never crowds doorways).
    /// - Automatic elevator floor sync when following the player across floors.
    /// - Global [H] Field Consultation hotkey so the player can request a non-spoiler nudge from Arthur anywhere.
    /// </summary>
    [RequireComponent(typeof(NPCController))]
    public class DetectiveAssistantCompanion : MonoBehaviour
    {
        public static DetectiveAssistantCompanion Instance { get; private set; }

        [Header("Companion Behavior")]
        [SerializeField] private float followStopDistance = 2.55f;
        [SerializeField] private float followResumeDistance = 3.45f;
        [SerializeField] private float teleportSyncFloorDelta = 3.6f;

        private NavMeshAgent _agent;
        private NPCController _controller;
        private NPCProceduralAnimator _animator;
        private Transform _playerTransform;
        private PlayerController _playerController;
        private bool _isFollowing;
        private float _repathTimer;
        private float _fieldHintCooldown;
        private InteractableDoor[] _cachedDoors;
        private float _doorCacheRefreshTimer;

        public bool IsFollowing => _isFollowing;
        public bool ControlsNpcMovement => true;

        private void Awake()
        {
            Instance = this;
            _agent = GetComponent<NavMeshAgent>();
            _controller = GetComponent<NPCController>();
            _animator = GetComponent<NPCProceduralAnimator>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            LocatePlayer();
        }

        public void SetFollowing(bool follow)
        {
            _isFollowing = follow;
            if (_isFollowing)
            {
                RefreshDoorCache();
            }
            if (!_isFollowing && _agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }
        }

        public bool ToggleFollow()
        {
            SetFollowing(!_isFollowing);
            return _isFollowing;
        }

        private void Update()
        {
            if (_fieldHintCooldown > 0f) _fieldHintCooldown -= Time.unscaledDeltaTime;
            if (_doorCacheRefreshTimer > 0f) _doorCacheRefreshTimer -= Time.deltaTime;

            LocatePlayer();
            HandleQuickFieldHintHotkey();

            if (!_isFollowing || _playerTransform == null) return;
            if (UIManager.Instance != null && UIManager.Instance.IsModalOpen)
            {
                if (_agent != null && _agent.isOnNavMesh && !_agent.isStopped) _agent.isStopped = true;
                return;
            }

            UpdateFollowNavigation();
        }

        private void HandleQuickFieldHintHotkey()
        {
            if (_fieldHintCooldown > 0f) return;
            if (_playerController != null && _playerController.IsInputBlocked) return;
            if (UIManager.Instance != null && (UIManager.Instance.IsModalOpen || UIManager.Instance.IsTypingInField)) return;
            if (UIManager.IsWorldRenderingSuppressed) return;
            if (TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro ||
                TomorrowsCrime.Player.CrimeSceneCinematicIntro.IsAnyPlaying) return;

            if (InputBindings.GetKeyDown(ControlAction.AskArthur))
            {
                TriggerFieldConsultation();
            }
        }

        /// <summary>
        /// Delivers a quick, non-spoiler field consultation from Partner Arthur via voice + toast.
        /// </summary>
        public void TriggerFieldConsultation()
        {
            _fieldHintCooldown = 3.2f;
            string nudge = CaseGuidanceService.GetGentleNudge();
            var progress = CaseGuidanceService.EvaluateProgress();

            AudioManager.Instance?.PlayPaperRustle();
            NPCTextToSpeechService.Speak(CaseGuidanceService.PartnerNpcId, NPCRole.DetectiveAssistant, nudge, _controller != null ? _controller.Profile : null);

            UIManager.Instance?.ShowToast(
                TomorrowsCrime.Localization.LocalizationManager.Pick(
                    $"PARTNER ARTHUR ({progress.CompletedPillars}/4 LEADS)",
                    $"دستیار آرتور ({progress.CompletedPillars}/4 سرنخ)"),
                nudge,
                UITheme.PeacockTeal);

            if (_animator != null && _playerTransform != null)
            {
                _animator.AttendToPoint(_playerTransform.position, 4.0f);
            }
        }

        private void UpdateFollowNavigation()
        {
            if (_agent == null) return;

            // If player rode the elevator to another floor while Arthur is following, sync Arthur smoothly onto the landing
            float floorDiff = Mathf.Abs(_playerTransform.position.y - transform.position.y);
            if (floorDiff > teleportSyncFloorDelta && (_playerController == null || !_playerController.IsRidingElevator))
            {
                Vector3 behindPlayer = _playerTransform.position - _playerTransform.forward * 2.1f;
                behindPlayer.y = _playerTransform.position.y;
                behindPlayer = PushClearOfDoorways(behindPlayer, -_playerTransform.forward);
                if (NavMesh.SamplePosition(behindPlayer, out NavMeshHit navHit, 3.0f, NavMesh.AllAreas))
                {
                    _agent.Warp(navHit.position);
                }
                return;
            }

            if (!_agent.isOnNavMesh) return;

            float dist = Vector3.Distance(transform.position, _playerTransform.position);
            if (dist <= followStopDistance)
            {
                if (!_agent.isStopped)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                }
                // Politely face the player while pausing nearby
                Vector3 toPlayer = _playerTransform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.05f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized), 1f - Mathf.Exp(-5f * Time.deltaTime));
                }
                return;
            }

            if (dist >= followResumeDistance || !_agent.isStopped)
            {
                _repathTimer -= Time.deltaTime;
                if (_repathTimer <= 0f)
                {
                    _repathTimer = 0.45f;
                    Vector3 flankOffset = (-_playerTransform.forward * 1.9f + _playerTransform.right * 0.85f);
                    Vector3 targetPos = PushClearOfDoorways(_playerTransform.position + flankOffset, -_playerTransform.forward);
                    if (NavMesh.SamplePosition(targetPos, out NavMeshHit hit, 2.2f, NavMesh.AllAreas))
                    {
                        _agent.isStopped = false;
                        _agent.speed = dist > 6.0f ? 4.4f : 3.2f;
                        _agent.SetDestination(hit.position);
                    }
                }
            }
        }

        private void RefreshDoorCache()
        {
            _cachedDoors = FindObjectsByType<InteractableDoor>();
            _doorCacheRefreshTimer = 5.0f;
        }

        private Vector3 PushClearOfDoorways(Vector3 candidate, Vector3 fallbackDir)
        {
            if (_cachedDoors == null || _doorCacheRefreshTimer <= 0f)
            {
                RefreshDoorCache();
            }

            if (_cachedDoors == null || _cachedDoors.Length == 0) return candidate;

            const float minDoorDist = 1.65f;
            const float pushRadius = 1.80f;
            Vector3 adjusted = candidate;

            for (int i = 0; i < _cachedDoors.Length; i++)
            {
                var door = _cachedDoors[i];
                if (door == null) continue;
                Vector3 doorPos = door.transform.position;
                if (Mathf.Abs(doorPos.y - adjusted.y) >= 2.2f) continue;

                Vector3 delta = new Vector3(adjusted.x - doorPos.x, 0f, adjusted.z - doorPos.z);
                float dist = delta.magnitude;
                if (dist < minDoorDist)
                {
                    Vector3 dir = dist > 0.01f
                        ? (delta / dist)
                        : (new Vector3(fallbackDir.x, 0f, fallbackDir.z).sqrMagnitude > 0.01f
                            ? new Vector3(fallbackDir.x, 0f, fallbackDir.z).normalized
                            : Vector3.forward);
                    adjusted.x = doorPos.x + dir.x * pushRadius;
                    adjusted.z = doorPos.z + dir.z * pushRadius;
                }
            }

            return adjusted;
        }

        private void LocatePlayer()
        {
            if (_playerTransform != null) return;
            var p = FindAnyObjectByType<PlayerController>();
            if (p != null)
            {
                _playerController = p;
                _playerTransform = p.transform;
            }
        }
    }
}
