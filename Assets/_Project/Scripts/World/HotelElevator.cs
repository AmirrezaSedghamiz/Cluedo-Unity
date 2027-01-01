using System;
using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Player;
using TomorrowsCrime.UI.Core;

namespace TomorrowsCrime.World
{
    public enum ElevatorState
    {
        Idle,
        DoorsOpening,
        DoorsOpen,
        DoorsClosing,
        Moving,
        ApproachingFloor,
        Aligning,
        Arrived,
        ErrorRecovery
    }

    /// <summary>
    /// State-machine-driven 4-floor luxury 1928 Art Deco hotel elevator.
    /// Synchronizes inner cabin biparting doors, outer landing biparting doors,
    /// brass floor indicator dial needles, illuminated 3D control-panel buttons,
    /// smooth S-curve travel, exact floor alignment, safe CharacterController transport,
    /// command queuing, error recovery, and dedicated spatial mechanical audio.
    /// </summary>
    public class HotelElevator : MonoBehaviour
    {
        [Header("Elevator Configuration")]
        [SerializeField] private float moveSpeed = 3.2f;
        [SerializeField] private float doorSpeed = 1.65f;
        [SerializeField] private int currentFloor = 0;
        [SerializeField] private int targetFloor = 0;
        [SerializeField] private bool isMoving = false;
        [SerializeField] private ElevatorState state = ElevatorState.Idle;

        [Header("Door Geometry Offsets (Local Z)")]
        [SerializeField] private float doorClosedZ = 0.39f;
        [SerializeField] private float doorOpenZ = 1.04f;

        private readonly float[] _floorElevations = { 0.0f, 5.0f, 10.0f, 15.0f };
        private readonly string[] _floorNames =
        {
            "Floor 0 • Grand Marble Lobby",
            "Floor 1 • Guest Suites & Library",
            "Floor 2 • Deluxe Suites & Grand Salon",
            "Floor 3 • Sky Penthouse & Observatory"
        };

        private Transform _cabinTransform;
        private Transform _cabinDoorNorth;
        private Transform _cabinDoorSouth;
        private BoxCollider _cabinDoorBarrier;

        private CharacterController _playerCharacterController;
        private PlayerController _playerController;
        private bool _isPlayerInside;
        private bool _isPlayerRiding;

        private readonly GameObject[] _landingGateBarriers = new GameObject[4];
        private readonly float[] _gateOpenAmount = new float[4];
        private readonly float[] _gateTargetOpen = new float[4];
        private float _cabinDoorOpenAmount = 1f;
        private float _cabinDoorTargetOpen = 1f;

        private readonly List<InteractableElevatorButton> _buttons = new List<InteractableElevatorButton>();
        private readonly List<Transform> _dialNeedles = new List<Transform>();

        private int _queuedFloor = -1;
        private float _tripStartY;
        private float _tripDistance = 5f;
        private float _stateTimer;
        private float _tripWatchdogTimer;
        private float _arrivalBannerTimer;
        private bool _brakeAudioPlayed;
        private bool _closeAudioPlayed;
        private bool _openAudioPlayed;

        private AudioSource _motorAudio;
        private AudioSource _sfxAudio;
        private ReflectionProbe _cabinProbe;
        private Transform _cabinVisualMesh;
        private Vector3 _cabinVisualBaseLocalPos;
        private GUIStyle _elevHeaderStyle;
        private GUIStyle _elevFloorStyle;

        public int CurrentFloor => currentFloor;
        public int TargetFloor => targetFloor;
        public bool IsMoving => isMoving;
        public ElevatorState State => state;
        public int QueuedFloor => _queuedFloor;
        public string CurrentFloorName => _floorNames[Mathf.Clamp(currentFloor, 0, 3)];

        public event Action<int> OnFloorChanged;
        public event Action<int> OnElevatorArrived;
        public event Action<ElevatorState> OnStateChanged;

        public void Initialize(Transform cabin)
        {
            _cabinTransform = cabin;
            Vector3 p = _cabinTransform.position;
            _cabinTransform.position = new Vector3(p.x, _floorElevations[Mathf.Clamp(currentFloor, 0, 3)], p.z);
            state = ElevatorState.Idle;
            isMoving = false;
            _cabinDoorOpenAmount = 1f;
            _cabinDoorTargetOpen = 1f;
            ApplyCabinDoorPositions(1f);
            if (_cabinDoorBarrier != null) _cabinDoorBarrier.isTrigger = true;
            UpdateDialNeedles();
            RefreshButtonStates();
        }

        /// <summary>
        /// Immediately docks the cabin at the specified floor with matching doors open and dial needles synced.
        /// Intended for automated verification and screenshot capture outside live motion.
        /// </summary>
        public void SetFloorImmediateForInspection(int floor)
        {
            floor = Mathf.Clamp(floor, 0, _floorElevations.Length - 1);
            currentFloor = floor;
            targetFloor = floor;
            _queuedFloor = -1;
            isMoving = false;
            state = ElevatorState.Idle;
            if (_cabinTransform == null) _cabinTransform = transform;
            Vector3 p = _cabinTransform.position;
            _cabinTransform.position = new Vector3(p.x, _floorElevations[floor], p.z);
            _cabinDoorOpenAmount = 1f;
            _cabinDoorTargetOpen = 1f;
            ApplyCabinDoorPositions(1f);
            if (_cabinDoorBarrier != null) _cabinDoorBarrier.isTrigger = true;
            for (int f = 0; f < _landingGateBarriers.Length; f++)
            {
                SetGateTarget(f, f == floor, snapImmediate: true);
            }
            UpdateDialNeedles();
            RefreshButtonStates();
            Physics.SyncTransforms();
        }

        public void RegisterCabinDoors(Transform northLeaf, Transform southLeaf, BoxCollider innerBarrier)
        {
            _cabinDoorNorth = northLeaf;
            _cabinDoorSouth = southLeaf;
            _cabinDoorBarrier = innerBarrier;
            bool startOpen = !isMoving && state != ElevatorState.DoorsClosing;
            _cabinDoorOpenAmount = startOpen ? 1f : 0f;
            _cabinDoorTargetOpen = _cabinDoorOpenAmount;
            ApplyCabinDoorPositions(_cabinDoorOpenAmount);
            if (_cabinDoorBarrier != null) _cabinDoorBarrier.isTrigger = startOpen;
        }

        public void RegisterFloorDialNeedle(Transform needle)
        {
            if (needle != null && !_dialNeedles.Contains(needle))
            {
                _dialNeedles.Add(needle);
                UpdateDialNeedle(needle, GetContinuousFloorIndex());
            }
        }

        public void RegisterButton(InteractableElevatorButton button)
        {
            if (button != null && !_buttons.Contains(button))
            {
                _buttons.Add(button);
                RefreshButtonStates();
            }
        }

        public void RegisterCabinProbe(ReflectionProbe probe)
        {
            _cabinProbe = probe;
        }

        public void RegisterCabinVisualMesh(Transform visualMesh)
        {
            _cabinVisualMesh = visualMesh;
            if (_cabinVisualMesh != null) _cabinVisualBaseLocalPos = _cabinVisualMesh.localPosition;
        }

        public void RegisterLandingGate(int floor, GameObject gateBarrier)
        {
            if (floor < 0 || floor >= _landingGateBarriers.Length) return;
            _landingGateBarriers[floor] = gateBarrier;
            bool open = (floor == currentFloor) && !isMoving;
            SetGateTarget(floor, open, snapImmediate: true);
        }

        private void Start()
        {
            if (_cabinTransform == null) _cabinTransform = transform;
            EnsureAudioSources();
            UpdateDialNeedles();
            RefreshButtonStates();
        }

        private void EnsureAudioSources()
        {
            if (_motorAudio == null)
            {
                _motorAudio = gameObject.AddComponent<AudioSource>();
                _motorAudio.loop = true;
                _motorAudio.playOnAwake = false;
                _motorAudio.spatialBlend = 1.0f;
                _motorAudio.minDistance = 1.5f;
                _motorAudio.maxDistance = 12f;
                _motorAudio.volume = 0f;
                _motorAudio.dopplerLevel = 0f;
                if (AudioManager.Instance != null && AudioManager.Instance.SfxMixerGroup != null)
                    _motorAudio.outputAudioMixerGroup = AudioManager.Instance.SfxMixerGroup;
            }
            if (_sfxAudio == null)
            {
                _sfxAudio = gameObject.AddComponent<AudioSource>();
                _sfxAudio.loop = false;
                _sfxAudio.playOnAwake = false;
                _sfxAudio.spatialBlend = 1.0f;
                _sfxAudio.minDistance = 1.5f;
                _sfxAudio.maxDistance = 14f;
                _sfxAudio.volume = 0.72f;
                _sfxAudio.dopplerLevel = 0f;
                if (AudioManager.Instance != null && AudioManager.Instance.SfxMixerGroup != null)
                    _sfxAudio.outputAudioMixerGroup = AudioManager.Instance.SfxMixerGroup;
            }
        }

        private void PlaySpatialOneShot(AudioClip clip, float volume = 0.75f)
        {
            if (clip == null) return;
            if (Application.isPlaying)
            {
                EnsureAudioSources();
                if (_sfxAudio != null) _sfxAudio.PlayOneShot(clip, volume);
            }
        }

        private void TransitionTo(ElevatorState newState)
        {
            if (state == newState) return;
            state = newState;
            _stateTimer = 0f;
            OnStateChanged?.Invoke(state);
            RefreshButtonStates();
        }

        public void MoveToFloor(int floorIndex)
        {
            if (floorIndex < 0 || floorIndex >= _floorElevations.Length) return;

            PlaySpatialOneShot(AudioManager.Instance != null ? AudioManager.Instance.ElevatorButtonClickClip : null, 0.70f);
            if (AudioManager.Instance != null && _sfxAudio == null) AudioManager.Instance.PlayElevatorButtonClick();

            // Redundant call while already docked at destination
            if (floorIndex == currentFloor && (state == ElevatorState.Idle || state == ElevatorState.DoorsOpen || state == ElevatorState.DoorsOpening || state == ElevatorState.Arrived))
            {
                SetGateTarget(currentFloor, true, snapImmediate: !Application.isPlaying);
                _cabinDoorTargetOpen = 1f;
                if (_cabinDoorBarrier != null) _cabinDoorBarrier.isTrigger = true;
                return;
            }

            // Re-open if player presses current floor while doors are closing
            if (floorIndex == currentFloor && state == ElevatorState.DoorsClosing)
            {
                targetFloor = currentFloor;
                isMoving = false;
                BeginDoorsOpening();
                return;
            }

            // If in transit or aligning, safely queue one next stop without conflicting mid-shaft reversals
            if (state == ElevatorState.Moving || state == ElevatorState.ApproachingFloor || state == ElevatorState.Aligning)
            {
                if (floorIndex != targetFloor)
                {
                    _queuedFloor = floorIndex;
                    RefreshButtonStates();
                }
                return;
            }

            // If doors are already closing toward another floor, queue the new one cleanly
            if (state == ElevatorState.DoorsClosing)
            {
                targetFloor = floorIndex;
                RefreshButtonStates();
                return;
            }

            // Standard dispatch from Idle / DoorsOpen / DoorsOpening / Arrived
            CheckPlayerInsideCabin();
            if (_isPlayerInside) _isPlayerRiding = true;

            targetFloor = floorIndex;
            _queuedFloor = -1;
            BeginDoorsClosing();
        }

        private void BeginDoorsClosing()
        {
            // Close ALL outer gates (barrier becomes solid once close progress passes 0.4f to avoid trapping player in open doorway)
            for (int f = 0; f < _landingGateBarriers.Length; f++)
            {
                SetGateTarget(f, false, snapImmediate: false, updateColliderNow: f != currentFloor);
            }
            _cabinDoorTargetOpen = 0f;

            if (!_closeAudioPlayed)
            {
                _closeAudioPlayed = true;
                _openAudioPlayed = false;
                if (Application.isPlaying)
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayElevatorDoorClose();
                }
            }
            TransitionTo(ElevatorState.DoorsClosing);
        }

        private void BeginDoorsOpening()
        {
            // Strictly enforce: only currentFloor gate may open!
            for (int f = 0; f < _landingGateBarriers.Length; f++)
            {
                if (f != currentFloor) SetGateTarget(f, false, snapImmediate: true);
            }
            SetGateTarget(currentFloor, true, snapImmediate: false);
            _cabinDoorTargetOpen = 1f;

            if (!_openAudioPlayed)
            {
                _openAudioPlayed = true;
                _closeAudioPlayed = false;
                if (Application.isPlaying)
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayElevatorDoorOpen();
                }
            }
            TransitionTo(ElevatorState.DoorsOpening);
        }

        private void BeginCabinMotion()
        {
            // Safety invariant: guarantee all doors are completely shut and solid before vertical motion
            for (int f = 0; f < _landingGateBarriers.Length; f++)
            {
                SetGateTarget(f, false, snapImmediate: true);
            }
            _cabinDoorOpenAmount = 0f;
            _cabinDoorTargetOpen = 0f;
            ApplyCabinDoorPositions(0f);
            if (_cabinDoorBarrier != null) _cabinDoorBarrier.isTrigger = false;

            CheckPlayerInsideCabin();
            if (_isPlayerInside) _isPlayerRiding = true;

            _tripStartY = _cabinTransform != null ? _cabinTransform.position.y : _floorElevations[currentFloor];
            _tripDistance = Mathf.Max(0.01f, Mathf.Abs(_floorElevations[targetFloor] - _tripStartY));
            _tripWatchdogTimer = 0f;
            _brakeAudioPlayed = false;
            isMoving = true;

            if (Application.isPlaying)
            {
                AudioManager.Instance?.PlayElevatorRelayClunk();
                EnsureAudioSources();
                if (_motorAudio != null && AudioManager.Instance != null && AudioManager.Instance.ElevatorMotorHumClip != null)
                {
                    _motorAudio.clip = AudioManager.Instance.ElevatorMotorHumClip;
                    if (!_motorAudio.isPlaying) _motorAudio.Play();
                }
            }

            string action = targetFloor > currentFloor ? "ASCENDING" : "DESCENDING";
            string actionFa = targetFloor > currentFloor ? "حرکت آسانسور به بالا" : "حرکت آسانسور به پایین";
            Debug.Log($"[HotelElevator] {action} to {_floorNames[targetFloor]} ({_floorElevations[targetFloor]}m)...");
            UIManager.Instance?.ShowToast(
                TomorrowsCrime.Localization.LocalizationManager.Pick($"ELEVATOR {action}", actionFa),
                TomorrowsCrime.Localization.LocalizationManager.Pick($"Destination: {_floorNames[targetFloor]}", $"مقصد: {GetShortFloorTitle(targetFloor, true)}"),
                UI.Styling.UITheme.BrassHighlight);

            TransitionTo(ElevatorState.Moving);
            OnFloorChanged?.Invoke(targetFloor);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _stateTimer += dt;
            if (_arrivalBannerTimer > 0f) _arrivalBannerTimer -= Time.unscaledDeltaTime;

            UpdateDoorAnimations(dt);
            UpdateMotorAudio(dt);
            UpdateDialNeedles();
            UpdateCabinTravelVibration();

            // Safety bounds guard
            if (_cabinTransform != null && (_cabinTransform.position.y < -0.5f || _cabinTransform.position.y > 15.5f))
            {
                TransitionTo(ElevatorState.ErrorRecovery);
            }

            switch (state)
            {
                case ElevatorState.Idle:
                    CheckPlayerInsideCabin();
                    break;

                case ElevatorState.DoorsClosing:
                    if (_cabinDoorOpenAmount <= 0.005f && AreAllLandingGatesClosed())
                    {
                        _cabinDoorOpenAmount = 0f;
                        ApplyCabinDoorPositions(0f);
                        BeginCabinMotion();
                    }
                    break;

                case ElevatorState.Moving:
                case ElevatorState.ApproachingFloor:
                case ElevatorState.Aligning:
                    StepCabinMotion(dt);
                    break;

                case ElevatorState.Arrived:
                    if (_stateTimer >= 0.22f)
                    {
                        BeginDoorsOpening();
                    }
                    break;

                case ElevatorState.DoorsOpening:
                    if (_cabinDoorOpenAmount >= 0.995f && _gateOpenAmount[currentFloor] >= 0.995f)
                    {
                        _cabinDoorOpenAmount = 1f;
                        ApplyCabinDoorPositions(1f);
                        if (_cabinDoorBarrier != null) _cabinDoorBarrier.isTrigger = true;
                        SetGateTarget(currentFloor, true, snapImmediate: true);
                        TransitionTo(ElevatorState.DoorsOpen);
                    }
                    break;

                case ElevatorState.DoorsOpen:
                    CheckPlayerInsideCabin();
                    if (_queuedFloor == currentFloor)
                    {
                        _queuedFloor = -1;
                    }
                    if (_queuedFloor >= 0 && _queuedFloor != currentFloor && _stateTimer >= 1.8f)
                    {
                        int next = _queuedFloor;
                        _queuedFloor = -1;
                        MoveToFloor(next);
                    }
                    else if (_queuedFloor < 0 && _stateTimer >= 0.6f)
                    {
                        TransitionTo(ElevatorState.Idle);
                    }
                    break;

                case ElevatorState.ErrorRecovery:
                    RecoverToNearestFloor();
                    break;
            }
        }

        private void StepCabinMotion(float dt)
        {
            if (_cabinTransform == null) return;
            _tripWatchdogTimer += dt;
            if (_tripWatchdogTimer > 22.0f)
            {
                Debug.LogWarning("[HotelElevator] Trip watchdog triggered -> entering ErrorRecovery.");
                TransitionTo(ElevatorState.ErrorRecovery);
                return;
            }

            float targetY = _floorElevations[Mathf.Clamp(targetFloor, 0, 3)];
            float currentY = _cabinTransform.position.y;
            float remainingDist = Mathf.Abs(targetY - currentY);
            float traveledDist = Mathf.Abs(currentY - _tripStartY);

            if (remainingDist <= 0.16f && state != ElevatorState.Aligning)
            {
                TransitionTo(ElevatorState.Aligning);
            }
            else if (remainingDist <= 1.25f && state == ElevatorState.Moving)
            {
                TransitionTo(ElevatorState.ApproachingFloor);
                if (!_brakeAudioPlayed && Application.isPlaying)
                {
                    _brakeAudioPlayed = true;
                    AudioManager.Instance?.PlayElevatorBrakeStop();
                }
            }

            // Smooth S-curve acceleration / cruise / deceleration profile
            float rampDist = 1.25f;
            float accel = Mathf.Clamp01(traveledDist / rampDist);
            float decel = Mathf.Clamp01(remainingDist / rampDist);
            float edge = Mathf.Min(accel, decel);
            float smooth = edge * edge * (3f - 2f * edge);
            float minCrawl = state == ElevatorState.Aligning ? 0.55f : (moveSpeed * 0.28f);
            float speed = Mathf.Lerp(minCrawl, moveSpeed * 1.10f, smooth);

            float newY = Mathf.MoveTowards(currentY, targetY, speed * dt);
            float deltaY = newY - currentY;

            _cabinTransform.position = new Vector3(_cabinTransform.position.x, newY, _cabinTransform.position.z);
            CarryPlayerIfRiding(newY, deltaY);

            if (Mathf.Abs(newY - targetY) <= 0.004f)
            {
                // Snap cleanly to exact structural floor elevation (zero floating/sinking!)
                float finalDelta = targetY - newY;
                _cabinTransform.position = new Vector3(_cabinTransform.position.x, targetY, _cabinTransform.position.z);
                CarryPlayerIfRiding(targetY, finalDelta);
                Physics.SyncTransforms();

                currentFloor = targetFloor;
                isMoving = false;
                if (_playerController != null) _playerController.IsRidingElevator = false;
                _isPlayerRiding = false;

                HandleArrival();
            }
        }

        private void CarryPlayerIfRiding(float cabinY, float deltaY)
        {
            if (!_isPlayerRiding) return;
            EnsurePlayerRefs();
            if (_playerCharacterController == null) return;

            if (_playerController != null) _playerController.IsRidingElevator = true;

            bool wasEnabled = _playerCharacterController.enabled;
            _playerCharacterController.enabled = false;
            Vector3 pPos = _playerCharacterController.transform.position;
            pPos.y += deltaY;
            if (pPos.y < cabinY) pPos.y = cabinY;
            _playerCharacterController.transform.position = pPos;
            _playerCharacterController.enabled = wasEnabled;
        }

        private void RecoverToNearestFloor()
        {
            int nearest = 0;
            float bestDist = float.MaxValue;
            float y = _cabinTransform != null ? _cabinTransform.position.y : 0f;
            for (int f = 0; f < _floorElevations.Length; f++)
            {
                float d = Mathf.Abs(y - _floorElevations[f]);
                if (d < bestDist) { bestDist = d; nearest = f; }
            }
            currentFloor = nearest;
            targetFloor = nearest;
            isMoving = false;
            _queuedFloor = -1;
            float prevY = _cabinTransform != null ? _cabinTransform.position.y : 0f;
            float targetY = _floorElevations[nearest];
            if (_cabinTransform != null)
            {
                _cabinTransform.position = new Vector3(_cabinTransform.position.x, targetY, _cabinTransform.position.z);
            }
            if (_isPlayerRiding && _playerController != null)
            {
                CarryPlayerIfRiding(targetY, targetY - prevY);
            }
            if (_playerController != null) _playerController.IsRidingElevator = false;
            _isPlayerRiding = false;
            Physics.SyncTransforms();
            Debug.LogWarning($"[HotelElevator] Recovered safely to {_floorNames[nearest]}.");
            BeginDoorsOpening();
        }

        private void HandleArrival()
        {
            Debug.Log($"[HotelElevator] Arrived at {_floorNames[currentFloor]}!");
            _arrivalBannerTimer = 2.4f;
            if (Application.isPlaying)
            {
                AudioManager.Instance?.PlayElevatorChime();
            }
            UIManager.Instance?.ShowToast(
                TomorrowsCrime.Localization.LocalizationManager.Pick("ELEVATOR ARRIVED", "آسانسور به مقصد رسید"),
                TomorrowsCrime.Localization.LocalizationManager.Pick($"Now at: {_floorNames[currentFloor]}", $"موقعیت فعلی: {GetShortFloorTitle(currentFloor, true)}"),
                UI.Styling.UITheme.StatusSuccess);

            TransitionTo(ElevatorState.Arrived);
            if (Application.isPlaying && _cabinProbe != null)
            {
                _cabinProbe.RenderProbe();
            }
            OnElevatorArrived?.Invoke(currentFloor);
        }

        private void UpdateCabinTravelVibration()
        {
            if (_cabinVisualMesh == null) return;
            if (state == ElevatorState.Moving || state == ElevatorState.ApproachingFloor)
            {
                float t = Time.time;
                float amp = state == ElevatorState.Moving ? 0.0022f : 0.0011f;
                float vx = Mathf.Sin(t * 47.0f) * amp * 0.6f;
                float vy = Mathf.Sin(t * 63.0f + 1.3f) * amp;
                _cabinVisualMesh.localPosition = _cabinVisualBaseLocalPos + new Vector3(vx, vy, 0f);
            }
            else if (_cabinVisualMesh.localPosition != _cabinVisualBaseLocalPos)
            {
                _cabinVisualMesh.localPosition = _cabinVisualBaseLocalPos;
            }
        }

        private void SetGateTarget(int floor, bool open, bool snapImmediate, bool updateColliderNow = true)
        {
            if (floor < 0 || floor >= _landingGateBarriers.Length) return;
            var barrier = _landingGateBarriers[floor];
            if (barrier == null) return;

            var col = barrier.GetComponent<BoxCollider>();
            if (col != null && (updateColliderNow || open || snapImmediate)) col.isTrigger = open;

            _gateTargetOpen[floor] = open ? 1f : 0f;
            if (snapImmediate || !Application.isPlaying)
            {
                _gateOpenAmount[floor] = _gateTargetOpen[floor];
                if (col != null) col.isTrigger = open;
                ApplyGatePositions(barrier, _gateOpenAmount[floor]);
            }
        }

        private bool AreAllLandingGatesClosed()
        {
            for (int f = 0; f < _landingGateBarriers.Length; f++)
            {
                if (_landingGateBarriers[f] != null && _gateOpenAmount[f] > 0.01f) return false;
            }
            return true;
        }

        private void UpdateDoorAnimations(float dt)
        {
            // Outer landing gates
            for (int f = 0; f < _landingGateBarriers.Length; f++)
            {
                var barrier = _landingGateBarriers[f];
                if (barrier == null) continue;
                float c = _gateOpenAmount[f];
                float tgt = _gateTargetOpen[f];
                if (Mathf.Abs(c - tgt) < 0.0005f) continue;
                c = Mathf.MoveTowards(c, tgt, dt * doorSpeed);
                _gateOpenAmount[f] = c;
                if (tgt <= 0.001f && c <= 0.6f)
                {
                    var col = barrier.GetComponent<BoxCollider>();
                    if (col != null && col.isTrigger) col.isTrigger = false;
                }
                ApplyGatePositions(barrier, c * c * (3f - 2f * c));
            }

            // Inner cabin biparting doors
            if (Mathf.Abs(_cabinDoorOpenAmount - _cabinDoorTargetOpen) >= 0.0005f)
            {
                _cabinDoorOpenAmount = Mathf.MoveTowards(_cabinDoorOpenAmount, _cabinDoorTargetOpen, dt * doorSpeed);
                if (_cabinDoorTargetOpen <= 0.001f && _cabinDoorOpenAmount <= 0.6f && _cabinDoorBarrier != null && _cabinDoorBarrier.isTrigger)
                {
                    _cabinDoorBarrier.isTrigger = false;
                }
                ApplyCabinDoorPositions(_cabinDoorOpenAmount * _cabinDoorOpenAmount * (3f - 2f * _cabinDoorOpenAmount));
            }
        }

        private void ApplyGatePositions(GameObject barrier, float t)
        {
            float zOffset = Mathf.Lerp(doorClosedZ, doorOpenZ, t);
            var gateL = barrier.transform.Find("Gate_Leaf_North");
            var gateR = barrier.transform.Find("Gate_Leaf_South");
            if (gateL != null) gateL.localPosition = new Vector3(0f, 0f, zOffset);
            if (gateR != null) gateR.localPosition = new Vector3(0f, 0f, -zOffset);
        }

        private void ApplyCabinDoorPositions(float t)
        {
            float zOffset = Mathf.Lerp(doorClosedZ, doorOpenZ, t);
            if (_cabinDoorNorth != null)
                _cabinDoorNorth.localPosition = new Vector3(_cabinDoorNorth.localPosition.x, _cabinDoorNorth.localPosition.y, zOffset);
            if (_cabinDoorSouth != null)
                _cabinDoorSouth.localPosition = new Vector3(_cabinDoorSouth.localPosition.x, _cabinDoorSouth.localPosition.y, -zOffset);
        }

        private void UpdateMotorAudio(float dt)
        {
            if (_motorAudio == null) return;
            float targetVol = isMoving ? (state == ElevatorState.Aligning ? 0.14f : 0.30f) : 0f;
            float targetPitch = state == ElevatorState.Moving ? 1.04f : (state == ElevatorState.ApproachingFloor ? 0.90f : 0.78f);
            _motorAudio.volume = Mathf.MoveTowards(_motorAudio.volume, targetVol, dt * 1.4f);
            _motorAudio.pitch = Mathf.Lerp(_motorAudio.pitch, targetPitch, dt * 2.5f);
            if (!isMoving && _motorAudio.isPlaying && _motorAudio.volume <= 0.005f)
            {
                _motorAudio.Stop();
            }
        }

        private float GetContinuousFloorIndex()
        {
            float y = _cabinTransform != null ? _cabinTransform.position.y : _floorElevations[currentFloor];
            return Mathf.Clamp(y / 5.0f, 0f, 3f);
        }

        private void UpdateDialNeedles()
        {
            float cf = GetContinuousFloorIndex();
            for (int i = _dialNeedles.Count - 1; i >= 0; i--)
            {
                if (_dialNeedles[i] == null) { _dialNeedles.RemoveAt(i); continue; }
                UpdateDialNeedle(_dialNeedles[i], cf);
            }
        }

        private static void UpdateDialNeedle(Transform needle, float continuousFloor)
        {
            // Maps floor 0->-60 deg (left G), 1->-20 deg, 2->+20 deg, 3->+60 deg (right 3) around local X (west-facing dial)
            float angleDeg = Mathf.Lerp(-60f, 60f, continuousFloor / 3f);
            needle.localRotation = Quaternion.Euler(angleDeg, 0f, 0f);
        }

        private void RefreshButtonStates()
        {
            bool busy = isMoving || state == ElevatorState.DoorsClosing;
            for (int i = _buttons.Count - 1; i >= 0; i--)
            {
                var btn = _buttons[i];
                if (btn == null) { _buttons.RemoveAt(i); continue; }
                bool isCurr = btn.TargetFloor == currentFloor && !busy;
                bool isTgt = (busy && btn.TargetFloor == targetFloor) || (_queuedFloor >= 0 && btn.TargetFloor == _queuedFloor);
                btn.SetVisualState(isCurr, isTgt, busy);
            }
        }

        private void EnsurePlayerRefs()
        {
            if (_playerCharacterController == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    _playerCharacterController = player.GetComponent<CharacterController>();
                    _playerController = player.GetComponent<PlayerController>();
                }
            }
            if (_playerController == null && _playerCharacterController != null)
            {
                _playerController = _playerCharacterController.GetComponent<PlayerController>();
            }
        }

        private void CheckPlayerInsideCabin()
        {
            EnsurePlayerRefs();
            if (_playerCharacterController == null || _cabinTransform == null)
            {
                _isPlayerInside = false;
                return;
            }
            Vector3 cabinPos = _cabinTransform.position;
            Vector3 playerPos = _playerCharacterController.transform.position;
            bool inX = Mathf.Abs(playerPos.x - cabinPos.x) < 1.15f;
            bool inZ = Mathf.Abs(playerPos.z - cabinPos.z) < 1.18f;
            bool inY = playerPos.y >= (cabinPos.y - 0.25f) && playerPos.y <= (cabinPos.y + 2.75f);
            _isPlayerInside = inX && inZ && inY;
            if (_isPlayerInside && isMoving) _isPlayerRiding = true;
        }

        private void OnGUI()
        {
            if (!_isPlayerRiding && !(_isPlayerInside && _arrivalBannerTimer > 0f)) return;
            var uiMgr = UIManager.Instance;
            if (uiMgr != null && uiMgr.CurrentState != UIState.InGameHUD) return;

            float w = 316f;
            float h = 68f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - h - 78f;
            Rect r = new Rect(x, y, w, h);

            float alpha = _isPlayerRiding ? 1f : Mathf.Clamp01(_arrivalBannerTimer / 0.5f);
            UI.Styling.UITheme.DrawShadow(r, 4f, 0.5f * alpha);
            UI.Styling.UITheme.DrawSolidRect(r, new Color(0.05f, 0.08f, 0.12f, 0.94f * alpha));
            UI.Styling.UITheme.DrawOrnateFrame(r,
                new Color(UI.Styling.UITheme.PolishedBrass.r, UI.Styling.UITheme.PolishedBrass.g, UI.Styling.UITheme.PolishedBrass.b, alpha),
                new Color(UI.Styling.UITheme.BrassHighlight.r, UI.Styling.UITheme.BrassHighlight.g, UI.Styling.UITheme.BrassHighlight.b, alpha), 1.5f);

            float liveY = _cabinTransform != null ? _cabinTransform.position.y : _floorElevations[currentFloor];
            int liveFloor = Mathf.Clamp(Mathf.RoundToInt(liveY / 5f), 0, 3);
            float tripProg = isMoving ? Mathf.Clamp01(Mathf.Abs(liveY - _tripStartY) / _tripDistance) : 1f;

            bool isFa = TomorrowsCrime.Localization.LocalizationManager.IsPersian;
            string statusTxt = state switch
            {
                ElevatorState.DoorsClosing => UI.Styling.UITheme.T("DOORS CLOSING", "در حال بسته‌شدن درها"),
                ElevatorState.DoorsOpening => UI.Styling.UITheme.T("DOORS OPENING", "در حال بازشدن درها"),
                ElevatorState.Aligning => UI.Styling.UITheme.T("LEVELING", "در حال تراز شدن"),
                ElevatorState.Moving or ElevatorState.ApproachingFloor => targetFloor > currentFloor
                    ? UI.Styling.UITheme.T("» ASCENDING", "» در حال بالا رفتن")
                    : UI.Styling.UITheme.T("« DESCENDING", "« در حال پایین آمدن"),
                _ => UI.Styling.UITheme.T("• ARRIVED", "• به مقصد رسید")
            };

            _elevHeaderStyle ??= new GUIStyle(UI.Styling.UITheme.BodyMutedStyle) { fontSize = 10, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            UI.Styling.UITheme.EnsureFont(_elevHeaderStyle);
            _elevHeaderStyle.alignment = TextAnchor.MiddleCenter;
            _elevHeaderStyle.normal.textColor = new Color(UI.Styling.UITheme.BrassHighlight.r, UI.Styling.UITheme.BrassHighlight.g, UI.Styling.UITheme.BrassHighlight.b, alpha);
            GUI.Label(new Rect(x, y + 6f, w, 14f), statusTxt, _elevHeaderStyle);

            _elevFloorStyle ??= new GUIStyle(UI.Styling.UITheme.HeaderStyle) { fontSize = 18, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            UI.Styling.UITheme.EnsureFont(_elevFloorStyle);
            _elevFloorStyle.alignment = TextAnchor.MiddleCenter;
            _elevFloorStyle.normal.textColor = new Color(UI.Styling.UITheme.TextIvory.r, UI.Styling.UITheme.TextIvory.g, UI.Styling.UITheme.TextIvory.b, alpha);
            GUI.Label(new Rect(x, y + 20f, w, 24f),
                UI.Styling.UITheme.T($"FLOOR {liveFloor}  ·  {GetShortFloorTitle(liveFloor, false)}", $"طبقه {liveFloor}  ·  {GetShortFloorTitle(liveFloor, true)}"),
                _elevFloorStyle);

            Rect barBg = new Rect(x + 20f, y + h - 14f, w - 40f, 4f);
            UI.Styling.UITheme.DrawSolidRect(barBg, new Color(0.18f, 0.22f, 0.28f, alpha));
            UI.Styling.UITheme.DrawSolidRect(new Rect(barBg.x, barBg.y, barBg.width * tripProg, barBg.height),
                new Color(UI.Styling.UITheme.BrassHighlight.r, UI.Styling.UITheme.BrassHighlight.g, UI.Styling.UITheme.BrassHighlight.b, alpha));
        }

        private static string GetShortFloorTitle(int floor, bool persian = false)
        {
            if (persian)
            {
                return floor switch
                {
                    0 => "همکف • لابی بزرگ",
                    1 => "سوئیت‌های مهمان",
                    2 => "تالار بزرگ",
                    3 => "پنت‌هاوس",
                    _ => "مریدین"
                };
            }
            return floor switch
            {
                0 => "GRAND LOBBY",
                1 => "GUEST SUITES",
                2 => "GRAND SALON",
                3 => "PENTHOUSE",
                _ => "MERIDIAN"
            };
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                _isPlayerInside = true;
                _playerCharacterController = other.GetComponent<CharacterController>();
                _playerController = other.GetComponent<PlayerController>();
                if (isMoving) _isPlayerRiding = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player") && !isMoving)
            {
                _isPlayerInside = false;
                _isPlayerRiding = false;
                if (_playerController != null) _playerController.IsRidingElevator = false;
            }
        }
    }
}
