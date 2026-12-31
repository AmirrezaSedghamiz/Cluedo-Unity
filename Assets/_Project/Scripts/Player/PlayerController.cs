using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Core;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;

namespace TomorrowsCrime.Player
{
    /// <summary>
    /// Robust First-Person Player Controller using CharacterController with realistic physics,
    /// momentum-based locomotion, jumping, crouching, dynamic head bobbing, push physics,
    /// strafe camera tilt, distance footstep audio, and animated viewmodel integration.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour, ILoopResetReceiver
    {
        [Header("Locomotion & Momentum")]
        [SerializeField] private float walkSpeed = 3.8f;
        [SerializeField] private float sprintSpeed = 6.4f;
        [SerializeField] private float crouchSpeed = 2.0f;
        [SerializeField] private float acceleration = 12.0f;
        [SerializeField] private float brakingDeceleration = 14.0f;

        [Header("Jump & Vertical Physics")]
        [SerializeField] private float jumpForce = 5.6f;
        [SerializeField] private float gravity = -18.0f;
        [SerializeField] private float airControl = 0.5f;

        [Header("Push Physics")]
        [SerializeField] private float pushPower = 2.4f;

        [Header("Crouch Configuration")]
        [SerializeField] private float standingHeight = 2.0f;
        [SerializeField] private float crouchingHeight = 1.15f;
        [SerializeField] private float standingEyeHeight = 1.75f;
        [SerializeField] private float crouchingEyeHeight = 0.95f;
        [SerializeField] private float crouchTransitionSpeed = 8f;

        [Header("Head Bobbing & Camera Tilt")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float bobFrequency = 9.0f;
        [SerializeField] private float bobHorizontalAmplitude = 0.035f;
        [SerializeField] private float bobVerticalAmplitude = 0.045f;
        [SerializeField] private float strafeCameraTilt = 1.6f;

        [Header("Mouse Look")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float mouseSensitivity = 2.0f;
        [SerializeField] private float maxPitch = 85.0f;
        [SerializeField] private float minPitch = -85.0f;

        private CharacterController _characterController;
        private PlayerViewmodelAnimator _viewmodelAnimator;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;
        private float _verticalVelocity;
        private float _cameraPitch;
        private float _cameraRoll;

        // Locomotion & Physics State
        private Vector3 _currentPlanarVelocity = Vector3.zero;
        private bool _isCrouching = false;
        private bool _wasGroundedLastFrame = true;
        private float _currentEyeHeight;
        private float _bobTimer = 0f;
        private float _footstepDistanceCounter = 0f;
        private Vector3 _lastPosition;
        private float _lastMouseX = 0f;
        private float _lastMouseY = 0f;
        private Camera _playerCamera;
        private float _baseFov = 60f;
        private Vector3 _cameraPunchEuler;
        private Vector3 _cameraPunchVelocity;

        // Seated & Detective Tool State
        private bool _isSeated;
        private Vector3 _seatTargetPos;
        private Vector3 _standReturnPos;
        private string _seatedSurfaceName;
        private bool _isFlashlightOn;
        private bool _isMagnifying;

        private static float ExpDamp(float rate) => 1f - Mathf.Exp(-rate * Time.deltaTime);

        // Current Room Detection
        public string CurrentRoomName { get; private set; } = "Meridian House • Grand Lobby";

        public bool IsCrouching => _isCrouching;
        public bool IsSeated => _isSeated;
        public string SeatedSurfaceName => _seatedSurfaceName;
        public bool IsFlashlightOn => _isFlashlightOn;
        public bool IsMagnifying => _isMagnifying;
        public bool IsCheckingWatch => _viewmodelAnimator != null && _viewmodelAnimator.IsCheckingWatch;
        public bool IsGrounded => _characterController != null && _characterController.isGrounded;
        public Vector3 Velocity => _characterController != null ? _characterController.velocity : Vector3.zero;
        public bool IsRidingElevator { get; set; }
        public PlayerViewmodelAnimator ViewmodelAnimator => _viewmodelAnimator;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();

            // Ensure safe spawn elevation inside Grand Lobby
            if (transform.position.y < 0.1f || transform.position.z < -6.0f)
            {
                transform.position = new Vector3(0f, 0.15f, -2.0f);
            }

            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
            _lastPosition = transform.position;
            _currentEyeHeight = standingEyeHeight;

            if (cameraTransform == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }
            if (cameraTransform != null)
            {
                _playerCamera = cameraTransform.GetComponent<Camera>();
                if (_playerCamera != null) _baseFov = _playerCamera.fieldOfView;
            }

            // Ensure PlayerViewmodelAnimator is attached for animated hands
            _viewmodelAnimator = GetComponent<PlayerViewmodelAnimator>();
            if (_viewmodelAnimator == null && cameraTransform != null)
            {
                _viewmodelAnimator = gameObject.AddComponent<PlayerViewmodelAnimator>();
            }
        }

        private void Start()
        {
            bool inMenuOrModal = IsInputBlocked ||
                                 (TomorrowsCrime.UI.Core.UIManager.Instance != null && TomorrowsCrime.UI.Core.UIManager.Instance.IsModalOpen);
            if (inMenuOrModal)
            {
                IsInputBlocked = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.RegisterResetReceiver(this);
            }
        }

        public bool IsInputBlocked { get; set; }

        public void SetSpawnPose(Vector3 position, Quaternion rotation)
        {
            if (_characterController == null) _characterController = GetComponent<CharacterController>();
            if (_characterController != null) _characterController.enabled = false;
            transform.position = position;
            transform.rotation = rotation;
            _spawnPosition = position;
            _spawnRotation = rotation;
            _verticalVelocity = 0f;
            _currentPlanarVelocity = Vector3.zero;
            _cameraPitch = 15f; // Slight downward angle toward the body on the floor
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(_cameraPitch, 0f, 0f);
            }
            if (_characterController != null) _characterController.enabled = true;
        }

        public void SetInputBlocked(bool blocked)
        {
            IsInputBlocked = blocked;
            if (blocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            // Void Fall Safety Guard: Prevent player from ever falling through the floor into the void
            if (transform.position.y < -1.0f)
            {
                _characterController.enabled = false;
                transform.position = new Vector3(_spawnPosition.x, 0.15f, _spawnPosition.z);
                _verticalVelocity = 0f;
                _characterController.enabled = true;
            }

            if (IsInputBlocked)
            {
                if (_isMagnifying)
                {
                    _isMagnifying = false;
                    _viewmodelAnimator?.SetMagnifying(false);
                }
                return;
            }

            HandleDetectiveTools();
            HandleMouseLook();
            if (_isSeated)
            {
                HandleSeatedState();
            }
            else
            {
                HandleCrouch();
                HandleMovement();
                HandleHeadBob();
            }
            _lastPosition = transform.position;
            UpdateRoomDetection();
            HandleCursorToggle();
        }

        public void TriggerCameraNudge(Vector3 punchEuler)
        {
            _cameraPunchEuler += punchEuler;
        }

        public void SitOn(Vector3 seatWorldPos, Quaternion seatRotation, Vector3 standReturnWorldPos, string surfaceName)
        {
            if (_isSeated) return;
            _isSeated = true;
            _isCrouching = false;
            _seatTargetPos = seatWorldPos;
            _standReturnPos = standReturnWorldPos;
            _seatedSurfaceName = surfaceName;
            _currentPlanarVelocity = Vector3.zero;
            _verticalVelocity = 0f;

            // Face cleanly outward from the chair/sofa
            Vector3 fwd = seatRotation * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }

            if (_characterController != null) _characterController.enabled = false;
            AudioManager.Instance?.PlayFootstep(false, FootstepSurface.Carpet);
            TriggerCameraNudge(new Vector3(2.2f, 0f, 0f));
        }

        public void StandUp()
        {
            if (!_isSeated) return;
            _isSeated = false;
            _seatedSurfaceName = null;
            transform.position = _standReturnPos;
            if (_characterController != null) _characterController.enabled = true;
            AudioManager.Instance?.PlayFootstep(false, DetectFloorSurface());
            TriggerCameraNudge(new Vector3(-1.8f, 0f, 0f));
        }

        private void HandleSeatedState()
        {
            transform.position = Vector3.Lerp(transform.position, _seatTargetPos, ExpDamp(9f));
            _currentEyeHeight = Mathf.Lerp(_currentEyeHeight, 0.88f, ExpDamp(9f));
            if (cameraTransform != null)
            {
                float breath = Mathf.Sin(Time.time * 1.6f) * 0.008f;
                cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, new Vector3(0f, _currentEyeHeight + breath, 0f), ExpDamp(8f));
            }
            if (_playerCamera != null)
            {
                float targetFov = _isMagnifying ? 38.0f : _baseFov;
                _playerCamera.fieldOfView = Mathf.Lerp(_playerCamera.fieldOfView, targetFov, ExpDamp(8f));
            }
            _viewmodelAnimator?.UpdateViewmodel(true, false, false, false, _lastMouseX, _lastMouseY);

            if (InputBindings.GetKeyDown(ControlAction.Jump) || InputBindings.GetKeyDown(ControlAction.Crouch)
                || (!InputBindings.IsKeyBound(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.LeftControl))
                || InputBindings.GetKeyDown(ControlAction.Interact) || Mathf.Abs(InputBindings.GetVerticalAxis()) > 0.5f)
            {
                StandUp();
            }
        }

        private void HandleDetectiveTools()
        {
            // Toggle Vintage Brass Detective Flashlight
            if (InputBindings.GetKeyDown(ControlAction.Flashlight))
            {
                _isFlashlightOn = !_isFlashlightOn;
                _viewmodelAnimator?.SetFlashlight(_isFlashlightOn);
                AudioManager.Instance?.PlayFlashlightClick();
            }

            // Check Art Deco Brass Pocket Watch
            if (InputBindings.GetKeyDown(ControlAction.PocketWatch))
            {
                _viewmodelAnimator?.TriggerPocketWatchCheck(3.6f);
                AudioManager.Instance?.PlayPocketWatchOpen();
                if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
                {
                    float rem = SimulationManager.Instance.Clock.RemainingSeconds;
                    int mins = (int)(rem / 60f);
                    int secs = (int)(rem % 60f);
                    UIManager.Instance?.ShowToast("POCKET WATCH", $"Time remaining before suspects disperse: {mins:D2}:{secs:D2}.", TomorrowsCrime.UI.Styling.UITheme.BrassHighlight);
                }
            }

            // Detective Magnifying Glass Focus (when not carrying a physics prop)
            var grabber = GetComponent<TomorrowsCrime.PhysicsEngine.PlayerPhysicsGrabber>();
            bool holdingProp = grabber != null && grabber.IsHoldingProp;
            bool wantMag = !holdingProp && InputBindings.GetKey(ControlAction.Magnifier);
            if (wantMag != _isMagnifying)
            {
                _isMagnifying = wantMag;
                _viewmodelAnimator?.SetMagnifying(_isMagnifying);
            }
        }

        private void HandleMouseLook()
        {
            float activeSensitivity = GameSettingsManager.Instance != null
                ? GameSettingsManager.Instance.MouseSensitivity
                : mouseSensitivity;
            if (_isMagnifying) activeSensitivity *= 0.58f;

            float mouseX = Input.GetAxisRaw("Mouse X") * activeSensitivity;
            float mouseY = Input.GetAxisRaw("Mouse Y") * activeSensitivity;
            _lastMouseX = mouseX;
            _lastMouseY = mouseY;

            transform.Rotate(Vector3.up * mouseX);

            _cameraPitch -= mouseY;
            _cameraPitch = Mathf.Clamp(_cameraPitch, minPitch, maxPitch);

            // Dynamic camera roll into strafing motion + damped physical interaction recoil
            float horizontalInput = _isSeated ? 0f : InputBindings.GetHorizontalAxis();
            float targetRoll = -horizontalInput * strafeCameraTilt;
            _cameraRoll = Mathf.Lerp(_cameraRoll, targetRoll, ExpDamp(7f));
            _cameraPunchEuler = Vector3.SmoothDamp(_cameraPunchEuler, Vector3.zero, ref _cameraPunchVelocity, 0.14f);

            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(_cameraPitch + _cameraPunchEuler.x, _cameraPunchEuler.y, _cameraRoll + _cameraPunchEuler.z);
            }
        }

        private void HandleCrouch()
        {
            if (InputBindings.GetKeyDown(ControlAction.Crouch) || (!InputBindings.IsKeyBound(KeyCode.LeftControl) && Input.GetKeyDown(KeyCode.LeftControl)))
            {
                _isCrouching = !_isCrouching;
            }

            float targetHeight = _isCrouching ? crouchingHeight : standingHeight;
            float targetEyeHeight = _isCrouching ? crouchingEyeHeight : standingEyeHeight;

            float t = ExpDamp(crouchTransitionSpeed);
            _characterController.height = Mathf.Lerp(_characterController.height, targetHeight, t);
            _characterController.center = new Vector3(0f, _characterController.height * 0.5f, 0f);
            _currentEyeHeight = Mathf.Lerp(_currentEyeHeight, targetEyeHeight, t);
        }

        private void HandleMovement()
        {
            bool isGrounded = _characterController.isGrounded;

            // Landing Impact Detection
            if (!_wasGroundedLastFrame && isGrounded)
            {
                if (_verticalVelocity < -2.0f)
                {
                    _viewmodelAnimator?.TriggerLandingImpact(_verticalVelocity);
                    AudioManager.Instance?.PlayFootstep(false, DetectFloorSurface());
                }
            }
            _wasGroundedLastFrame = isGrounded;

            float horizontal = InputBindings.GetHorizontalAxis();
            float vertical = InputBindings.GetVerticalAxis();

            bool isSprinting = !_isCrouching && InputBindings.GetKey(ControlAction.Sprint);
            float targetSpeed = _isCrouching ? crouchSpeed : (isSprinting ? sprintSpeed : walkSpeed);

            Vector3 inputDirection = (transform.forward * vertical + transform.right * horizontal);
            if (inputDirection.sqrMagnitude > 1.0f) inputDirection.Normalize();

            Vector3 targetPlanarVelocity = inputDirection * targetSpeed;

            // Smooth Kinematic Momentum (frame-rate independent exponential inertia)
            float accelRate = inputDirection.sqrMagnitude > 0.001f ? acceleration : brakingDeceleration;
            if (!isGrounded) accelRate *= airControl;

            _currentPlanarVelocity = Vector3.Lerp(_currentPlanarVelocity, targetPlanarVelocity, ExpDamp(accelRate));

            // Unified smooth FOV controller (Magnifying Glass Zoom <-> Normal <-> Sprint)
            if (_playerCamera != null)
            {
                bool activeSprint = isSprinting && inputDirection.sqrMagnitude > 0.05f && isGrounded && !_isMagnifying;
                float targetFov = _isMagnifying ? 38.0f : (activeSprint ? _baseFov + 5.0f : _baseFov);
                _playerCamera.fieldOfView = Mathf.Lerp(_playerCamera.fieldOfView, targetFov, ExpDamp(_isMagnifying ? 9.5f : 6.5f));
            }

            // Vertical Jump Physics & Gravity
            if (IsRidingElevator)
            {
                _verticalVelocity = 0f;
            }
            else if (isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -1.5f;

                if (InputBindings.GetKeyDown(ControlAction.Jump) && !_isCrouching)
                {
                    _verticalVelocity = jumpForce;
                    AudioManager.Instance?.PlayFootstep(true, DetectFloorSurface());
                }
            }
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 fullVelocity = _currentPlanarVelocity;
            fullVelocity.y = IsRidingElevator ? 0f : _verticalVelocity;

            _characterController.Move(fullVelocity * Time.deltaTime);

            // Handle Footstep Audio
            Vector3 horizontalMove = transform.position - _lastPosition;
            horizontalMove.y = 0f;
            float distMoved = horizontalMove.magnitude;

            if (isGrounded && !IsRidingElevator && distMoved > 0.001f)
            {
                _footstepDistanceCounter += distMoved;
                float stepThreshold = _isCrouching ? 2.1f : (isSprinting ? 1.35f : 1.75f);

                if (_footstepDistanceCounter >= stepThreshold)
                {
                    _footstepDistanceCounter = 0f;
                    AudioManager.Instance?.PlayFootstep(isSprinting, DetectFloorSurface());
                }
            }

            // Update Viewmodel Animated Hands
            bool hasMoveInput = inputDirection.sqrMagnitude > 0.01f;
            if (_viewmodelAnimator != null)
            {
                _viewmodelAnimator.UpdateViewmodel(isGrounded, hasMoveInput, isSprinting, _isCrouching, _lastMouseX, _lastMouseY);
            }
        }

        private FootstepSurface DetectFloorSurface()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.35f))
            {
                string hitName = hit.collider.gameObject.name.ToLower();
                var rend = hit.collider.GetComponent<Renderer>();
                string matName = (rend != null && rend.sharedMaterial != null) ? rend.sharedMaterial.name.ToLower() : "";

                if (hitName.Contains("carpet") || hitName.Contains("runner") || hitName.Contains("rug")
                    || matName.Contains("carpet") || matName.Contains("velvet") || matName.Contains("wool"))
                    return FootstepSurface.Carpet;

                if (matName.Contains("marble") || matName.Contains("checker") || hitName.Contains("lobby"))
                    return FootstepSurface.Marble;

                if (matName.Contains("slate") || matName.Contains("stone") || hitName.Contains("kitchen") || hitName.Contains("tile"))
                    return FootstepSurface.Slate;
            }
            return FootstepSurface.Wood;
        }

        private void HandleHeadBob()
        {
            if (!enableHeadBob || cameraTransform == null) return;

            Vector3 horizontalMove = transform.position - _lastPosition;
            horizontalMove.y = 0f;
            bool isMoving = _characterController.isGrounded && (InputBindings.GetHorizontalAxis() != 0f || InputBindings.GetVerticalAxis() != 0f);

            if (isMoving)
            {
                bool isSprinting = !_isCrouching && InputBindings.GetKey(ControlAction.Sprint);
                float speedMultiplier = isSprinting ? 1.4f : (_isCrouching ? 0.7f : 1.0f);
                _bobTimer += Time.deltaTime * bobFrequency * speedMultiplier;

                float bobX = Mathf.Cos(_bobTimer * 0.5f) * bobHorizontalAmplitude * (isSprinting ? 1.3f : 1.0f);
                float bobY = Mathf.Sin(_bobTimer) * bobVerticalAmplitude * (isSprinting ? 1.3f : 1.0f);

                cameraTransform.localPosition = new Vector3(bobX, _currentEyeHeight + bobY, 0f);
            }
            else
            {
                _bobTimer = 0f;
                cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, new Vector3(0f, _currentEyeHeight, 0f), ExpDamp(7f));
            }
        }

        /// <summary>
        /// Push physical Rigidbody objects upon collision.
        /// </summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var body = hit.collider.attachedRigidbody;
            if (body == null || body.isKinematic) return;

            // Do not push objects we are standing directly on top of
            if (hit.moveDirection.y < -0.3f) return;

            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            float speed = _currentPlanarVelocity.magnitude;
            float force = pushPower * Mathf.Max(speed, 1.0f);

            body.AddForceAtPosition(pushDir * force, hit.point, ForceMode.Impulse);
        }

        private void UpdateRoomDetection()
        {
            Vector3 pos = transform.position;

            // 1. Dynamic check against active procedural room bounds if present
            var currentInv = Procedural.Core.GameSessionManager.Instance?.CurrentInvestigation;
            if (currentInv != null && currentInv.Rooms != null)
            {
                foreach (var room in currentInv.Rooms)
                {
                    var b = room.Bounds;
                    if (pos.x >= b.min.x && pos.x <= b.max.x &&
                        pos.z >= b.min.z && pos.z <= b.max.z &&
                        pos.y >= (room.FloorIndex * 5.0f - 0.5f) && pos.y < ((room.FloorIndex + 1) * 5.0f - 0.5f))
                    {
                        CurrentRoomName = $"Meridian House • {room.DisplayName}";
                        return;
                    }
                }
            }

            // 2. Spatial bounding classifier across 4 floors
            if (pos.y >= 14.5f)
            {
                if (pos.x < -10f && pos.z > 4f) CurrentRoomName = "Meridian House • Presidential Master Bedroom";
                else if (pos.x < -10f && pos.z < -4f) CurrentRoomName = "Meridian House • Presidential Private Study";
                else if (pos.x < -10f) CurrentRoomName = "Meridian House • Crown Penthouse Salon";
                else if (pos.z > 5f && Mathf.Abs(pos.x) < 7f) CurrentRoomName = "Meridian House • Clock Tower Observatory";
                else if (pos.z < -5f && pos.x < 0f) CurrentRoomName = "Meridian House • Rooftop Solarium & Terrace";
                else if (pos.z < -5f && pos.x >= 0f) CurrentRoomName = "Meridian House • Roof Garden Lookout";
                else if (pos.x > 10f && pos.z > 2f) CurrentRoomName = "Meridian House • Royal Penthouse Suite 301";
                else if (pos.x > 10f && pos.z < -2f) CurrentRoomName = "Meridian House • Royal Penthouse Suite 302";
                else CurrentRoomName = "Meridian House • Floor 3 Sky Foyer";
            }
            else if (pos.y >= 9.5f)
            {
                if (pos.x < -10f && pos.z > 4f) CurrentRoomName = "Meridian House • Deluxe Suite 201 - Ambassador";
                else if (pos.x < -10f && pos.z < -4f) CurrentRoomName = "Meridian House • Deluxe Suite 203 - Professor";
                else if (pos.x < -10f) CurrentRoomName = "Meridian House • Billiards & Game Hall";
                else if (pos.z > 5f && Mathf.Abs(pos.x) < 7f) CurrentRoomName = "Meridian House • Meridian Grand Music Salon";
                else if (pos.z < -5f && pos.x < 0f) CurrentRoomName = "Meridian House • Velvet Cigar & Cognac Den";
                else if (pos.z < -5f && pos.x >= 0f) CurrentRoomName = "Meridian House • Floor 2 Service Annex";
                else if (pos.x > 10f && pos.z > 2f) CurrentRoomName = "Meridian House • Deluxe Suite 202 - Countess";
                else if (pos.x > 10f && pos.z < -2f) CurrentRoomName = "Meridian House • Deluxe Suite 204 - Captain";
                else CurrentRoomName = "Meridian House • Floor 2 Promenade";
            }
            else if (pos.y >= 4.5f)
            {
                if (pos.x < -10f && pos.z > 4f) CurrentRoomName = "Meridian House • Guest Suite 101 - Lord Harrington";
                else if (pos.x < -10f && pos.z < -4f) CurrentRoomName = "Meridian House • Guest Suite 103 - Dr. Sterling";
                else if (pos.x < -10f) CurrentRoomName = "Meridian House • Meridian Grand Library";
                else if (pos.x > 10f && pos.z > 2f) CurrentRoomName = "Meridian House • VIP Suite 102 - Crime Scene";
                else if (pos.x > 10f && pos.z < -2f) CurrentRoomName = "Meridian House • Housekeeping Central Storage";
                else if (pos.z < -5f && pos.x < 0f) CurrentRoomName = "Meridian House • Gentleman's Card Room";
                else if (pos.z < -5f && pos.x >= 0f) CurrentRoomName = "Meridian House • Floor 1 Linen Annex";
                else if (pos.z > 5f && Mathf.Abs(pos.x) < 7f) CurrentRoomName = "Meridian House • North Reading Parlor";
                else CurrentRoomName = "Meridian House • Floor 1 Mezzanine Gallery";
            }
            else
            {
                if (pos.z > 3.0f && pos.z < 8.0f && Mathf.Abs(pos.x) < 5.0f) CurrentRoomName = "Meridian House • Front Reception Desk";
                else if (pos.z >= 8.0f && Mathf.Abs(pos.x) < 5.0f) CurrentRoomName = "Meridian House • Room 102 Grand Entrance";
                else if (pos.x < -7f && pos.z > 5f) CurrentRoomName = "Meridian House • Hotel Kitchen & Scullery";
                else if (pos.x < -7f && pos.z < -5f) CurrentRoomName = "Meridian House • Winter Garden Conservatory";
                else if (pos.x < -7f) CurrentRoomName = "Meridian House • Grand Dining Hall";
                else if (pos.x > 7f && pos.z > 5f) CurrentRoomName = "Meridian House • Manager's Executive Office";
                else if (pos.x > 7f && pos.z < -5f) CurrentRoomName = "Meridian House • Maintenance & Boiler Utility";
                else if (pos.x > 7f) CurrentRoomName = "Meridian House • Central Grand Staircase Hub";
                else if (pos.z < -5f && pos.x < 0f) CurrentRoomName = "Meridian House • The Golden Quill Bar & Lounge";
                else if (pos.z < -5f && pos.x >= 0f) CurrentRoomName = "Meridian House • Luggage & Bellhop Storage";
                else CurrentRoomName = "Meridian House • Central Marble Lobby";
            }
        }

        private void HandleCursorToggle()
        {
            if (UIManager.Instance != null) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = (Cursor.lockState == CursorLockMode.Locked) ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            }
        }

        public void OnLoopReset()
        {
            _isSeated = false;
            _seatedSurfaceName = null;
            _isMagnifying = false;
            _viewmodelAnimator?.SetMagnifying(false);
            _characterController.enabled = false;
            transform.position = _spawnPosition.y < 0.1f ? new Vector3(_spawnPosition.x, 0.15f, _spawnPosition.z) : _spawnPosition;
            transform.rotation = _spawnRotation;
            _lastPosition = _spawnPosition;
            _cameraPitch = 0f;
            _cameraRoll = 0f;
            _isCrouching = false;
            _currentEyeHeight = standingEyeHeight;
            _currentPlanarVelocity = Vector3.zero;

            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.identity;
                cameraTransform.localPosition = new Vector3(0f, standingEyeHeight, 0f);
            }
            _verticalVelocity = 0f;
            _characterController.enabled = true;

            Debug.Log("[PlayerController] Player returned to initial spawn position for loop turnover.");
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
