using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.NPC;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;

namespace TomorrowsCrime.World
{
    /// <summary>
    /// Interactive hotel door with smooth physically damped hinge swing, smart push-away
    /// opening direction, locked-door handle rattle animation, realistic latch audio,
    /// and a Knock ([K]) interaction that alerts nearby NPCs inside the room.
    /// Resets deterministically to locked/closed baseline on loop turnover.
    /// </summary>
    [ExecuteAlways]
    public class InteractableDoor : MonoBehaviour, IInteractable, ILoopResetReceiver
    {
        [Header("Configuration")]
        [SerializeField] private string doorId = "door_room_102";
        [SerializeField] private string doorDisplayName = "Room 102";
        [SerializeField] private string requiredKeyId = "key_room_102";
        [SerializeField] private Transform doorHingeTransform;
        [SerializeField] private Transform doorHingeRightTransform;

        [Header("State")]
        [SerializeField] private DoorLockState lockState = DoorLockState.Locked;
        [SerializeField] private DoorOpenState openState = DoorOpenState.Closed;
        [SerializeField] private float openAngle = 90f;
        [SerializeField] private bool isCrimeSceneDoor;

        private Quaternion _closedRotation;
        private Quaternion _openRotation;
        private UnityEngine.AI.NavMeshObstacle _navObstacle;

        // Smooth physical hinge animation state
        private float _currentSwingAngle;
        private float _targetSwingAngle;
        private float _swingVelocity;
        private float _swingSign = 1f;
        private bool _pendingLatchSound;
        private float _rattleTimer;
        private float _knockCooldown;

        public Transform DoorHingeTransform
        {
            get => doorHingeTransform;
            set => doorHingeTransform = value;
        }

        public Transform DoorHingeRightTransform
        {
            get => doorHingeRightTransform;
            set => doorHingeRightTransform = value;
        }

        public string DoorDisplayName
        {
            get => doorDisplayName;
            set => doorDisplayName = value;
        }

        public string DoorIdProp
        {
            get => doorId;
            set => doorId = value;
        }

        public DoorLockState LockStateProp
        {
            get => lockState;
            set => lockState = value;
        }

        public DoorOpenState OpenStateProp
        {
            get => openState;
            set => openState = value;
        }

        public string DoorId => doorId;
        public UnityEngine.AI.NavMeshObstacle NavObstacle => _navObstacle;
        public string RequiredKeyId
        {
            get => requiredKeyId;
            set => requiredKeyId = value;
        }
        public DoorLockState LockState => lockState;
        public DoorOpenState OpenState => openState;
        public float OpenAngle
        {
            get => openAngle;
            set => openAngle = value;
        }
        public bool IsClosed => openState == DoorOpenState.Closed;
        public bool IsCrimeSceneDoor
        {
            get => isCrimeSceneDoor;
            set => isCrimeSceneDoor = value;
        }
        public WorldStateRegistry WorldStateRegistryOverride { get; set; }

        public string InteractionPrompt
        {
            get
            {
                string eTag = InputBindings.GetBracketTag(ControlAction.Interact);
                if (lockState == DoorLockState.Locked)
                {
                    bool hasKey = PlayerHasRequiredKey();
                    return hasKey
                        ? $"Unlock {doorDisplayName} {eTag} (Using Keycard)"
                        : $"Try Handle: {doorDisplayName} (Locked) {eTag}";
                }
                return openState == DoorOpenState.Open
                    ? $"Close {doorDisplayName} {eTag}"
                    : $"Open {doorDisplayName} {eTag}";
            }
        }

        public bool CanInteract => true;

        private static readonly HashSet<string> MasterKeyUnlockedDoorKeys = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
        {
            "key_housekeeping", "key_utility_room", "key_motor_room",
            "key_room_105", "key_room_201", "key_room_202", "key_room_203",
            "key_room_204", "key_room_205", "key_vip_301", "key_vip_302"
        };

        private bool PlayerHasRequiredKey()
        {
            if (string.IsNullOrEmpty(requiredKeyId)) return true;
            var registry = WorldStateRegistryOverride ?? (WorldStateManager.Instance != null ? WorldStateManager.Instance.Registry : null);
            if (registry == null) return false;

            if (registry.TryGetState<PropLocationState>(requiredKeyId, out var state) && state == PropLocationState.HeldByPlayer)
            {
                return true;
            }

            if (MasterKeyUnlockedDoorKeys.Contains(requiredKeyId))
            {
                if ((registry.TryGetState<PropLocationState>("obj_key_staff_office", out var masterObjState) && masterObjState == PropLocationState.HeldByPlayer) ||
                    (registry.TryGetState<PropLocationState>("key_staff_office", out var masterKeyState) && masterKeyState == PropLocationState.HeldByPlayer))
                {
                    return true;
                }
            }

            return false;
        }

        public void EnsureNavObstacle()
        {
            if (_navObstacle == null) _navObstacle = GetComponent<UnityEngine.AI.NavMeshObstacle>();
            if (_navObstacle == null) _navObstacle = gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            _navObstacle.carving = true;
            _navObstacle.size = new Vector3(2.2f, 2.8f, 0.4f);
            _navObstacle.center = new Vector3(0f, 1.4f, 0f);
            _navObstacle.enabled = (openState == DoorOpenState.Closed);
        }

        private void Awake()
        {
            if (doorHingeTransform == null)
            {
                var h = transform.Find("Hinge");
                if (h == null) h = transform.Find("Hinge_Left");
                doorHingeTransform = h;
            }
            if (doorHingeRightTransform == null)
            {
                doorHingeRightTransform = transform.Find("Hinge_Right");
            }
            _closedRotation = Quaternion.identity;
            _openRotation = Quaternion.Euler(0f, openAngle, 0f);

            _currentSwingAngle = openState == DoorOpenState.Open ? openAngle : 0f;
            _targetSwingAngle = _currentSwingAngle;
            ApplyHingeAngle(_currentSwingAngle);

            EnsureNavObstacle();
        }

        private void Start()
        {
            RegisterWithManagers();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (_knockCooldown > 0f) _knockCooldown -= Time.deltaTime;

            bool needsUpdate = Mathf.Abs(_currentSwingAngle - _targetSwingAngle) > 0.05f || _rattleTimer > 0f;
            if (!needsUpdate) return;

            // Smooth spring-damped hinge swing (realistic inertia & gentle deceleration)
            float smoothTime = openState == DoorOpenState.Open ? 0.19f : 0.16f;
            _currentSwingAngle = Mathf.SmoothDamp(_currentSwingAngle, _targetSwingAngle, ref _swingVelocity, smoothTime, 320f, Time.deltaTime);

            float rattleOffset = 0f;
            if (_rattleTimer > 0f)
            {
                _rattleTimer = Mathf.Max(0f, _rattleTimer - Time.deltaTime);
                float norm = _rattleTimer / 0.32f;
                rattleOffset = Mathf.Sin(norm * Mathf.PI * 6f) * 2.1f * norm;
            }

            if (Mathf.Abs(_currentSwingAngle - _targetSwingAngle) <= 0.25f)
            {
                _currentSwingAngle = _targetSwingAngle;
                _swingVelocity = 0f;
                if (_pendingLatchSound && openState == DoorOpenState.Closed)
                {
                    _pendingLatchSound = false;
                    TomorrowsCrime.Audio.AudioManager.Instance?.PlayDoorLatchClose();
                }
            }

            ApplyHingeAngle(_currentSwingAngle + rattleOffset);
        }

        private void ApplyHingeAngle(float angleDeg)
        {
            if (doorHingeTransform != null && doorHingeTransform != transform)
            {
                doorHingeTransform.localRotation = Quaternion.Euler(0f, angleDeg, 0f);
            }
            if (doorHingeRightTransform != null && doorHingeRightTransform != transform)
            {
                doorHingeRightTransform.localRotation = Quaternion.Euler(0f, -angleDeg, 0f);
            }
        }

        private void RegisterWithManagers()
        {
            if (WorldStateManager.Instance != null && !WorldStateManager.Instance.Registry.HasEntry(doorId))
            {
                var initialLock = (string.IsNullOrEmpty(requiredKeyId) || isCrimeSceneDoor)
                    ? DoorLockState.Unlocked
                    : lockState;
                WorldStateManager.Instance.Registry.RegisterEntry(doorId, initialLock);
            }

            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.RegisterResetReceiver(this);
            }
        }

        /// <summary>
        /// Marks this door as the active crime-scene entrance and forces it unlocked and open,
        /// synchronizing hinge animation state, NavMesh obstacle, and WorldStateRegistry.
        /// Remains unlocked and open across 20-minute round restarts so the player is never trapped inside.
        /// </summary>
        public void ForceUnlockAndOpenAsCrimeScene()
        {
            isCrimeSceneDoor = true;
            lockState = DoorLockState.Unlocked;
            openState = DoorOpenState.Open;
            _swingSign = 1f;
            _swingVelocity = 0f;
            _rattleTimer = 0f;
            _pendingLatchSound = false;
            _currentSwingAngle = openAngle;
            _targetSwingAngle = openAngle;
            ApplyHingeAngle(openAngle);

            EnsureNavObstacle();
            if (_navObstacle != null)
            {
                _navObstacle.enabled = false;
            }

            if (WorldStateManager.Instance != null && WorldStateManager.Instance.Registry.HasEntry(doorId))
            {
                WorldStateManager.Instance.Registry.SetState(doorId, DoorLockState.Unlocked);
            }
        }

        public void Interact(GameObject interactor)
        {
            if (lockState == DoorLockState.Locked)
            {
                if (PlayerHasRequiredKey())
                {
                    SetSwingDirectionFromInteractor(interactor);
                    UnlockAndOpen();
                    TomorrowsCrime.UI.Core.UIManager.Instance?.ShowToast("DOOR UNLOCKED", $"{doorDisplayName} unlocked using keycard.", TomorrowsCrime.UI.Styling.UITheme.StatusSuccess);
                    return;
                }
                else
                {
                    _rattleTimer = 0.32f;
                    Debug.Log($"[InteractableDoor] {doorDisplayName} is locked. Keycard '{requiredKeyId}' required.");
                    TomorrowsCrime.Audio.AudioManager.Instance?.PlayLockedDoorRattle();
                    string kTag = InputBindings.GetBracketTag(ControlAction.KnockDoor);
                    TomorrowsCrime.UI.Core.UIManager.Instance?.ShowToast("DOOR LOCKED", $"{doorDisplayName} is bolted shut. Find its keycard or press {kTag} to knock.", TomorrowsCrime.UI.Styling.UITheme.StatusAmber);
                    return;
                }
            }

            if (openState == DoorOpenState.Closed)
            {
                SetSwingDirectionFromInteractor(interactor);
            }
            ToggleOpen();
        }

        /// <summary>
        /// Knocks realistically three times on a closed door and alerts any nearby NPC on the other side.
        /// </summary>
        public void Knock(GameObject knocker)
        {
            if (_knockCooldown > 0f || openState != DoorOpenState.Closed) return;
            _knockCooldown = 1.15f;
            _rattleTimer = 0.24f;

            TomorrowsCrime.Audio.AudioManager.Instance?.PlayDoorKnock();

            // Check if any NPC is within hearing distance on the same floor
            NPCController nearestNpc = null;
            float bestDist = 8.5f;
            var allNpcs = Object.FindObjectsByType<NPCController>();
            foreach (var npc in allNpcs)
            {
                if (npc == null) continue;
                if (Mathf.Abs(npc.transform.position.y - transform.position.y) > 2.2f) continue;
                float d = Vector3.Distance(npc.transform.position, transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearestNpc = npc;
                }
            }

            if (nearestNpc != null)
            {
                var anim = nearestNpc.GetComponent<NPCProceduralAnimator>();
                anim?.AttendToPoint(transform.position, 4.5f);

                string response = lockState == DoorLockState.Locked
                    ? $"Muffled footsteps pause behind {doorDisplayName} — {nearestNpc.CharacterDisplayName} is nearby."
                    : $"Someone stirs inside {doorDisplayName}. The door is unlocked.";
                TomorrowsCrime.UI.Core.UIManager.Instance?.ShowToast("DOOR KNOCK", response, TomorrowsCrime.UI.Styling.UITheme.BrassHighlight);
            }
            else
            {
                TomorrowsCrime.UI.Core.UIManager.Instance?.ShowToast("DOOR KNOCK", $"No answer from behind {doorDisplayName}.", TomorrowsCrime.UI.Styling.UITheme.TextMuted);
            }
        }

        private void SetSwingDirectionFromInteractor(GameObject interactor)
        {
            // Double doors always open symmetrically along configured openAngle
            if (doorHingeRightTransform != null || interactor == null)
            {
                _swingSign = 1f;
                return;
            }

            Vector3 toInteractor = interactor.transform.position - transform.position;
            float side = Vector3.Dot(transform.forward, toInteractor);
            // Push cleanly away from whichever side the detective approaches from
            _swingSign = side >= 0f ? -1f : 1f;
        }

        public void SetStateImmediate(DoorLockState newLockState, DoorOpenState newOpenState)
        {
            lockState = newLockState;
            openState = newOpenState;
            _swingVelocity = 0f;
            _rattleTimer = 0f;
            _pendingLatchSound = false;
            _currentSwingAngle = openState == DoorOpenState.Open ? (openAngle * _swingSign) : 0f;
            _targetSwingAngle = _currentSwingAngle;
            ApplyHingeAngle(_currentSwingAngle);

            if (_navObstacle != null)
            {
                _navObstacle.enabled = (openState == DoorOpenState.Closed);
            }

            if (WorldStateManager.Instance != null && WorldStateManager.Instance.Registry.HasEntry(doorId))
            {
                WorldStateManager.Instance.Registry.SetState(doorId, lockState);
            }
        }

        public void UnlockAndOpen()
        {
            lockState = DoorLockState.Unlocked;
            openState = DoorOpenState.Open;
            _targetSwingAngle = openAngle * _swingSign;
            _pendingLatchSound = false;

            if (!Application.isPlaying)
            {
                _currentSwingAngle = openAngle;
                ApplyHingeAngle(_currentSwingAngle);
            }

            if (_navObstacle != null)
            {
                _navObstacle.enabled = false;
            }

            if (WorldStateManager.Instance != null && WorldStateManager.Instance.Registry.HasEntry(doorId))
            {
                WorldStateManager.Instance.Registry.SetState(doorId, DoorLockState.Unlocked);
            }

            TomorrowsCrime.Audio.AudioManager.Instance?.PlayLockClick();
            TomorrowsCrime.Audio.AudioManager.Instance?.PlayDoorCreak();
            Debug.Log($"[InteractableDoor] {doorDisplayName} unlocked and opened.");
        }

        public void LockAndClose()
        {
            lockState = DoorLockState.Locked;
            openState = DoorOpenState.Closed;
            _targetSwingAngle = 0f;
            _pendingLatchSound = Application.isPlaying;

            if (!Application.isPlaying)
            {
                _currentSwingAngle = 0f;
                ApplyHingeAngle(0f);
            }

            if (_navObstacle != null)
            {
                _navObstacle.enabled = true;
            }

            if (WorldStateManager.Instance != null && WorldStateManager.Instance.Registry.HasEntry(doorId))
            {
                WorldStateManager.Instance.Registry.SetState(doorId, DoorLockState.Locked);
            }
        }

        public void ToggleOpen()
        {
            openState = openState == DoorOpenState.Closed ? DoorOpenState.Open : DoorOpenState.Closed;
            _targetSwingAngle = openState == DoorOpenState.Open ? (openAngle * _swingSign) : 0f;
            _pendingLatchSound = Application.isPlaying && openState == DoorOpenState.Closed;

            if (!Application.isPlaying)
            {
                _currentSwingAngle = _targetSwingAngle;
                ApplyHingeAngle(_currentSwingAngle);
            }

            if (_navObstacle != null)
            {
                _navObstacle.enabled = (openState == DoorOpenState.Closed);
            }
            TomorrowsCrime.Audio.AudioManager.Instance?.PlayDoorCreak();
        }

        public void OnLoopReset()
        {
            if (isCrimeSceneDoor)
            {
                ForceUnlockAndOpenAsCrimeScene();
                Debug.Log($"[InteractableDoor] {doorDisplayName} kept unlocked & open (active crime scene door).");
                return;
            }

            _swingSign = 1f;
            _swingVelocity = 0f;
            _rattleTimer = 0f;
            _pendingLatchSound = false;

            if (string.IsNullOrEmpty(requiredKeyId))
            {
                lockState = DoorLockState.Unlocked;
                openState = DoorOpenState.Closed;
                _currentSwingAngle = 0f;
                _targetSwingAngle = 0f;
                ApplyHingeAngle(0f);
                if (_navObstacle != null) _navObstacle.enabled = true;
                if (WorldStateManager.Instance != null && WorldStateManager.Instance.Registry.HasEntry(doorId))
                {
                    WorldStateManager.Instance.Registry.SetState(doorId, DoorLockState.Unlocked);
                }
            }
            else
            {
                lockState = DoorLockState.Locked;
                openState = DoorOpenState.Closed;
                _currentSwingAngle = 0f;
                _targetSwingAngle = 0f;
                ApplyHingeAngle(0f);
                if (_navObstacle != null) _navObstacle.enabled = true;

                if (WorldStateManager.Instance != null && WorldStateManager.Instance.Registry.HasEntry(doorId))
                {
                    WorldStateManager.Instance.Registry.SetState(doorId, DoorLockState.Locked);
                }
            }

            Debug.Log($"[InteractableDoor] {doorDisplayName} restored to baseline on loop reset.");
        }

        private void OnDestroy()
        {
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.UnregisterResetReceiver(this);
            }
        }
    }
}
