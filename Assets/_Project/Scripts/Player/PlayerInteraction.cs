using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.PhysicsEngine;
using TomorrowsCrime.Settings;
using TomorrowsCrime.World;

namespace TomorrowsCrime.Player
{
    /// <summary>
    /// First-person raycast interaction handler with tactile hand gesture feedback,
    /// door knocking ([K]), grabbable prop hints ([G]), and magnifying-glass range boost.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Raycast Settings")]
        [Tooltip("Maximum distance in meters at which the player can interact with objects.")]
        [SerializeField] private float interactionRange = 3.1f;

        [Tooltip("Layer mask filter for interactable geometry.")]
        [SerializeField] private LayerMask interactableLayers = ~0;

        [Header("References")]
        [SerializeField] private Camera playerCamera;

        public IInteractable CurrentInteractable { get; private set; }
        public string CurrentPrompt { get; private set; }
        public string SecondaryPrompt { get; private set; }
        public bool HasInteractable => CurrentInteractable != null && CurrentInteractable.CanInteract;

        private PlayerController _playerController;
        private PlayerPhysicsGrabber _grabber;
        private InteractableDoor _hoveredDoor;
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

        private void Awake()
        {
            _playerController = GetComponent<PlayerController>();
            _grabber = GetComponent<PlayerPhysicsGrabber>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }
        }

        private void Update()
        {
            if ((_playerController != null && _playerController.IsInputBlocked) ||
                (TomorrowsCrime.UI.Core.UIManager.Instance != null && TomorrowsCrime.UI.Core.UIManager.Instance.IsModalOpen))
            {
                CurrentInteractable = null;
                CurrentPrompt = null;
                SecondaryPrompt = null;
                _hoveredDoor = null;
                return;
            }

            if (_playerController != null && _playerController.IsSeated)
            {
                CurrentInteractable = null;
                CurrentPrompt = $"Seated in {_playerController.SeatedSurfaceName ?? "Chair"}";
                SecondaryPrompt = $"[{InputBindings.GetKeyLabel(ControlAction.Jump)} / {InputBindings.GetKeyLabel(ControlAction.Interact)} / {InputBindings.GetKeyLabel(ControlAction.MoveForward)}] Stand Up";
                _hoveredDoor = null;
                return;
            }

            DetectInteractable();
            HandleInteractionInput();
        }

        private void DetectInteractable()
        {
            if (playerCamera == null) return;

            CurrentInteractable = null;
            CurrentPrompt = null;
            SecondaryPrompt = null;
            _hoveredDoor = null;

            float effectiveRange = (_playerController != null && _playerController.IsMagnifying)
                ? interactionRange + 0.9f
                : interactionRange;

            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            int hitCount = Physics.RaycastNonAlloc(ray, _hitBuffer, effectiveRange, interactableLayers, QueryTriggerInteraction.Collide);
            // Zero-allocation in-place insertion sort by distance
            for (int i = 1; i < hitCount; i++)
            {
                RaycastHit key = _hitBuffer[i];
                int j = i - 1;
                while (j >= 0 && _hitBuffer[j].distance > key.distance)
                {
                    _hitBuffer[j + 1] = _hitBuffer[j];
                    j--;
                }
                _hitBuffer[j + 1] = key;
            }

            for (int hi = 0; hi < hitCount; hi++)
            {
                var hit = _hitBuffer[hi];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;

                // Skip objects currently held in front of the camera so they never block interacting with doors/NPCs
                var heldProp = hit.collider.GetComponentInParent<PhysicsProp>();
                if (heldProp != null && heldProp.IsHeld) continue;

                var heldKey = hit.collider.GetComponentInParent<InteractableKey>();
                if (heldKey != null && heldKey.IsHeld) continue;

                // Prefer direct small props (like Banker's Lamp or Reception Service Bell) before parent furniture
                var interactable = hit.collider.GetComponent<IInteractable>() ?? hit.collider.GetComponentInParent<IInteractable>();
                if (interactable != null && interactable.CanInteract)
                {
                    CurrentInteractable = interactable;
                    CurrentPrompt = interactable.InteractionPrompt;

                    if (interactable is InteractableDoor door && door.IsClosed)
                    {
                        _hoveredDoor = door;
                        SecondaryPrompt = $"{InputBindings.GetBracketTag(ControlAction.KnockDoor)} Knock on Door";
                    }
                    break;
                }
            }

            // Show contextual physics-grabber hints cleanly when applicable
            if (_grabber != null)
            {
                if (_grabber.IsHoldingProp)
                {
                    SecondaryPrompt = $"[LMB] Throw  •  [RMB / {InputBindings.GetKeyLabel(ControlAction.DropProp)}] Set Down  •  [Scroll] Distance";
                }
                else if (string.IsNullOrEmpty(SecondaryPrompt) && _grabber.HoveredGrabbableProp != null)
                {
                    SecondaryPrompt = $"{InputBindings.GetBracketTag(ControlAction.GrabProp)} Pick Up {_grabber.HoveredGrabbableProp.DisplayName}";
                }
            }
        }

        private void HandleInteractionInput()
        {
            if (InputBindings.GetKeyDown(ControlAction.Interact) && HasInteractable)
            {
                try
                {
                    TriggerMatchingHandGesture(CurrentInteractable);
                    CurrentInteractable.Interact(gameObject);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[PlayerInteraction] Error during interaction with {CurrentInteractable}: {ex}");
                }
            }
            else if (InputBindings.GetKeyDown(ControlAction.KnockDoor) && _hoveredDoor != null && _hoveredDoor.IsClosed)
            {
                _playerController?.ViewmodelAnimator?.TriggerKnockAction();
                _playerController?.TriggerCameraNudge(new Vector3(1.1f, 0f, 0.6f));
                _hoveredDoor.Knock(gameObject);
            }
        }

        private void TriggerMatchingHandGesture(IInteractable target)
        {
            var vm = _playerController != null ? _playerController.ViewmodelAnimator : null;
            if (vm == null || target == null) return;

            if (target is InteractableDoor)
            {
                vm.TriggerDoorTurn();
                _playerController.TriggerCameraNudge(new Vector3(0.8f, 0f, -0.5f));
            }
            else if (target is InteractableKey)
            {
                vm.TriggerPickupSwipe();
                _playerController.TriggerCameraNudge(new Vector3(1.2f, 0f, 0f));
            }
            else if (target is InteractableElevatorButton || target is InteractableLamp
                  || target is InteractableServiceBell || target is InteractableDrawer
                  || target is InspectableEvidence)
            {
                vm.TriggerReachPress();
                _playerController.TriggerCameraNudge(new Vector3(0.5f, 0f, 0f));
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (playerCamera != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawRay(playerCamera.transform.position, playerCamera.transform.forward * interactionRange);
            }
        }
    }
}
