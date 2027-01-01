using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Settings;

namespace TomorrowsCrime.World
{
    /// <summary>
    /// Interactive 3D Art Deco button for calling the elevator or selecting a destination floor.
    /// Features tactile press-in spring animation, backlit emissive floor state synchronization,
    /// and crisp first-person interaction feedback.
    /// </summary>
    public class InteractableElevatorButton : MonoBehaviour, IInteractable
    {
        [Header("Elevator Link")]
        [SerializeField] private HotelElevator elevator;
        [SerializeField] private int targetFloor = 0;
        [SerializeField] private string floorDisplayName = "Grand Marble Lobby";
        [SerializeField] private bool isCallButton = false;

        [Header("3D Visual Feedback")]
        [SerializeField] private Transform buttonCapTransform;
        [SerializeField] private Renderer buttonCapRenderer;
        [SerializeField] private Vector3 localPressOffset = new Vector3(0f, 0f, 0.012f);

        private Vector3 _restLocalPos;
        private bool _hasCapturedRestPos;
        private float _pressAnimTimer;
        private Material _runtimeMat;
        private bool _visualCurrent;
        private bool _visualTarget;
        private bool _visualBusy;

        public HotelElevator Elevator
        {
            get => elevator;
            set
            {
                elevator = value;
                if (elevator != null) elevator.RegisterButton(this);
            }
        }

        public int TargetFloor
        {
            get => targetFloor;
            set => targetFloor = value;
        }

        public string FloorDisplayName
        {
            get => floorDisplayName;
            set => floorDisplayName = value;
        }

        public bool IsCallButton
        {
            get => isCallButton;
            set => isCallButton = value;
        }

        public void ConfigureVisuals(Transform capTransform, Renderer capRenderer, Vector3 pressOffset)
        {
            buttonCapTransform = capTransform;
            buttonCapRenderer = capRenderer;
            localPressOffset = pressOffset;
            if (buttonCapTransform != null)
            {
                _restLocalPos = buttonCapTransform.localPosition;
                _hasCapturedRestPos = true;
            }
            if (buttonCapRenderer != null && buttonCapRenderer.sharedMaterial != null)
            {
                _runtimeMat = new Material(buttonCapRenderer.sharedMaterial)
                {
                    name = $"{buttonCapRenderer.sharedMaterial.name}_BtnInst_{targetFloor}_{(isCallButton ? "Call" : "Cab")}"
                };
                buttonCapRenderer.sharedMaterial = _runtimeMat;
            }
            ApplyVisualColors();
        }

        private void Awake()
        {
            if (buttonCapTransform == null) buttonCapTransform = transform;
            if (buttonCapRenderer == null) buttonCapRenderer = GetComponentInChildren<Renderer>();
            if (buttonCapTransform != null && !_hasCapturedRestPos)
            {
                _restLocalPos = buttonCapTransform.localPosition;
                _hasCapturedRestPos = true;
            }
        }

        private void Start()
        {
            if (elevator != null)
            {
                elevator.RegisterButton(this);
            }
        }

        private void Update()
        {
            if (_pressAnimTimer > 0f && buttonCapTransform != null && _hasCapturedRestPos)
            {
                _pressAnimTimer = Mathf.Max(0f, _pressAnimTimer - Time.deltaTime);
                float norm = 1f - (_pressAnimTimer / 0.22f);
                // Quick inward depress then smooth spring return
                float depth = norm < 0.28f ? (norm / 0.28f) : (1f - (norm - 0.28f) / 0.72f);
                depth = Mathf.Clamp01(depth);
                buttonCapTransform.localPosition = _restLocalPos + localPressOffset * (depth * depth * (3f - 2f * depth));
                if (_pressAnimTimer <= 0f)
                {
                    buttonCapTransform.localPosition = _restLocalPos;
                }
            }
        }

        public void SetVisualState(bool isCurrentFloor, bool isTargetFloor, bool isBusy)
        {
            if (_visualCurrent == isCurrentFloor && _visualTarget == isTargetFloor && _visualBusy == isBusy) return;
            _visualCurrent = isCurrentFloor;
            _visualTarget = isTargetFloor;
            _visualBusy = isBusy;
            ApplyVisualColors();
        }

        private void ApplyVisualColors()
        {
            Material mat = _runtimeMat != null ? _runtimeMat : (buttonCapRenderer != null ? buttonCapRenderer.sharedMaterial : null);
            if (mat == null) return;

            Color emissionCol;
            Color tintCol;
            if (_visualTarget)
            {
                // Active destination: luminous warm amber-gold
                emissionCol = new Color(1.0f, 0.76f, 0.24f) * 2.1f;
                tintCol = new Color(1.0f, 0.96f, 0.86f);
            }
            else if (_visualCurrent && !_visualBusy)
            {
                // Docked at this floor: soft ivory-emerald glow
                emissionCol = new Color(0.72f, 0.95f, 0.68f) * 0.85f;
                tintCol = new Color(0.96f, 1.0f, 0.95f);
            }
            else
            {
                // Idle / dim warm backlight so numerals stay readable in dim corridors
                emissionCol = new Color(0.52f, 0.40f, 0.22f) * 0.28f;
                tintCol = Color.white;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tintCol);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionCol);
            }
        }

        public string InteractionPrompt
        {
            get
            {
                if (elevator == null) return "Elevator Button";
                if (isCallButton)
                {
                    if (elevator.CurrentFloor == targetFloor && !elevator.IsMoving && elevator.State != ElevatorState.DoorsClosing)
                        return $"Floor {targetFloor} • Elevator Here";
                    if (elevator.TargetFloor == targetFloor && elevator.IsMoving)
                        return $"Elevator En Route to Floor {targetFloor}...";
                    string eTagCall = InputBindings.GetBracketTag(ControlAction.Interact);
                    return $"Call Elevator to Floor {targetFloor} {eTagCall}";
                }

                if (elevator.CurrentFloor == targetFloor && !elevator.IsMoving && elevator.State != ElevatorState.DoorsClosing)
                    return $"Floor {targetFloor}: {floorDisplayName} (Current)";
                if (elevator.IsMoving && elevator.TargetFloor == targetFloor)
                    return $"Heading to Floor {targetFloor}: {floorDisplayName}";
                string eTagCab = InputBindings.GetBracketTag(ControlAction.Interact);
                return elevator.IsMoving
                    ? $"Queue Floor {targetFloor}: {floorDisplayName} {eTagCab}"
                    : $"Go to Floor {targetFloor}: {floorDisplayName} {eTagCab}";
            }
        }

        public bool CanInteract => elevator != null;

        public void Interact(GameObject interactor)
        {
            if (elevator == null) return;
            TriggerPressAnimation();
            elevator.MoveToFloor(targetFloor);
        }

        public void TriggerPressAnimation()
        {
            if (!_hasCapturedRestPos && buttonCapTransform != null)
            {
                _restLocalPos = buttonCapTransform.localPosition;
                _hasCapturedRestPos = true;
            }
            _pressAnimTimer = 0.22f;
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                if (Application.isPlaying) Destroy(_runtimeMat);
                else DestroyImmediate(_runtimeMat);
                _runtimeMat = null;
            }
        }
    }
}
