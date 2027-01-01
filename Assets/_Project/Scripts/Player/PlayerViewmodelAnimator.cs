using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TomorrowsCrime.Player
{
    /// <summary>
    /// Procedural first-person detective viewmodel & tactile action animator for Tomorrow's Crime.
    /// Provides lifelike detective hands with walking/sprinting/idle motion, expressive one-shot
    /// interaction gestures (door handle turn, button press, item pickup, 3-tap knock, prop throw),
    /// two-handed prop cradling, plus 3 sculpted 1928 Art Deco detective tools:
    ///   - Left Hand: Vintage Brass Detective Flashlight ([F]) with live warm URP SpotLight
    ///   - Left Hand: Hinged Brass Pocket Watch ([T])
    ///   - Right Hand: Brass Magnifying Glass ([RMB] Focus Zoom)
    /// </summary>
    public class PlayerViewmodelAnimator : MonoBehaviour
    {
        public enum HandActionType
        {
            None,
            ReachPress,
            DoorTurn,
            PickupSwipe,
            Knock,
            ThrowProp
        }

        [Header("Viewmodel Rig")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Material coatMaterial;
        [SerializeField] private Material cuffMaterial;
        [SerializeField] private Material skinMaterial;
        [SerializeField] private Material brassMaterial;

        [Header("Breathing & Idle Sway")]
        [SerializeField] private float breatheFrequency = 1.8f;
        [SerializeField] private float breatheVerticalAmount = 0.008f;
        [SerializeField] private float breatheRotationalAmount = 0.4f;

        [Header("Walking Animation")]
        [SerializeField] private float walkBobFrequency = 8.5f;
        [SerializeField] private float walkBobHorizontal = 0.022f;
        [SerializeField] private float walkBobVertical = 0.018f;
        [SerializeField] private float walkArmPitch = 4.2f;

        [Header("Running / Sprinting Animation")]
        [SerializeField] private float runBobFrequency = 12.2f;
        [SerializeField] private float runBobHorizontal = 0.040f;
        [SerializeField] private float runBobVertical = 0.034f;
        [SerializeField] private float runArmPitch = 12.5f;

        [Header("Mouse Look Inertia Sway")]
        [SerializeField] private float swayAmount = 0.022f;
        [SerializeField] private float maxSway = 0.055f;
        [SerializeField] private float swaySmooth = 8.5f;

        private GameObject _viewmodelRoot;
        private Transform _leftArm;
        private Transform _rightArm;
        private Vector3 _baseLeftArmPos = new Vector3(-0.32f, -0.16f, -0.05f);
        private Vector3 _baseRightArmPos = new Vector3(0.32f, -0.16f, -0.05f);
        private Vector3 _baseViewmodelPos = new Vector3(0f, -0.40f, 0.38f);
        private Vector3 _currentViewmodelPos;
        private Quaternion _currentViewmodelRot = Quaternion.identity;

        // 1928 Detective Hand Tools
        private GameObject _flashlightRoot;
        private Light _flashlightSpot;
        private GameObject _pocketWatchRoot;
        private Transform _pocketWatchLid;
        private GameObject _magnifierRoot;

        // Tool & Gesture State
        private bool _flashlightOn;
        private float _flashlightBlend;
        private bool _magnifying;
        private float _magnifierBlend;
        private float _watchTimer;
        private float _watchBlend;
        private bool _holdingProp;
        private float _holdBlend;

        private HandActionType _activeAction = HandActionType.None;
        private float _actionTimer;
        private float _actionDuration = 0.38f;

        private float _animTimer = 0f;
        private float _landingDip = 0f;
        private float _landingDipVelocity = 0f;

        public bool IsFlashlightOn => _flashlightOn;
        public bool IsCheckingWatch => _watchTimer > 0f;
        public bool IsMagnifying => _magnifying;

        private void Awake()
        {
            if (cameraTransform == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraTransform = cam.transform;
            }

            if (cameraTransform != null)
            {
                BuildDetectiveHandsViewmodel();
            }

            _currentViewmodelPos = _baseViewmodelPos;
        }

        private void BuildDetectiveHandsViewmodel()
        {
            if (cameraTransform == null) return;

            if (coatMaterial == null) coatMaterial = Resources.Load<Material>("M_UniformNavy");
            if (cuffMaterial == null) cuffMaterial = Resources.Load<Material>("M_ShirtWhite");
            if (skinMaterial == null) skinMaterial = Resources.Load<Material>("M_SkinStylized");
            if (brassMaterial == null) brassMaterial = Resources.Load<Material>("M_BrassGold");

#if UNITY_EDITOR
            if (coatMaterial == null) coatMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_UniformNavy.mat");
            if (cuffMaterial == null) cuffMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_ShirtWhite.mat");
            if (skinMaterial == null) skinMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_SkinStylized.mat");
            if (brassMaterial == null) brassMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_BrassGold.mat");
#endif

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (coatMaterial == null)
            {
                coatMaterial = new Material(shader) { color = new Color(0.12f, 0.16f, 0.24f) };
                if (coatMaterial.HasProperty("_Smoothness")) coatMaterial.SetFloat("_Smoothness", 0.22f);
                _ownedRuntimeMaterials.Add(coatMaterial);
            }
            if (cuffMaterial == null)
            {
                cuffMaterial = new Material(shader) { color = new Color(0.97f, 0.97f, 0.96f) };
                _ownedRuntimeMaterials.Add(cuffMaterial);
            }
            if (skinMaterial == null)
            {
                skinMaterial = new Material(shader) { color = new Color(0.88f, 0.74f, 0.65f) };
                if (skinMaterial.HasProperty("_Smoothness")) skinMaterial.SetFloat("_Smoothness", 0.35f);
                _ownedRuntimeMaterials.Add(skinMaterial);
            }
            if (brassMaterial == null)
            {
                brassMaterial = new Material(shader) { color = new Color(0.88f, 0.74f, 0.28f) };
                if (brassMaterial.HasProperty("_Metallic")) brassMaterial.SetFloat("_Metallic", 0.85f);
                if (brassMaterial.HasProperty("_Smoothness")) brassMaterial.SetFloat("_Smoothness", 0.72f);
                _ownedRuntimeMaterials.Add(brassMaterial);
            }

            _viewmodelRoot = new GameObject("Detective_Hands_Viewmodel");
            _viewmodelRoot.transform.SetParent(cameraTransform, false);
            _viewmodelRoot.transform.localPosition = _baseViewmodelPos;
            _viewmodelRoot.transform.localRotation = Quaternion.identity;

            _leftArm = BuildArm(true, _viewmodelRoot.transform);
            _rightArm = BuildArm(false, _viewmodelRoot.transform);

            BuildFlashlightProp(_leftArm, shader);
            BuildPocketWatchProp(_leftArm, shader);
            BuildMagnifyingGlassProp(_rightArm, shader);
        }

        private Transform BuildArm(bool isLeft, Transform parent)
        {
            float side = isLeft ? -1f : 1f;
            var armRoot = new GameObject(isLeft ? "Arm_Left" : "Arm_Right");
            armRoot.transform.SetParent(parent, false);
            armRoot.transform.localPosition = isLeft ? _baseLeftArmPos : _baseRightArmPos;
            armRoot.transform.localRotation = Quaternion.Euler(8f, side * -16f, side * 12f);

            var upperArm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            upperArm.name = "UpperArm_Shoulder";
            upperArm.transform.SetParent(armRoot.transform, false);
            upperArm.transform.localPosition = new Vector3(side * 0.04f, -0.32f, -0.22f);
            upperArm.transform.localRotation = Quaternion.Euler(58f, side * -15f, side * 10f);
            upperArm.transform.localScale = new Vector3(0.12f, 0.38f, 0.12f);
            DestroyCollider(upperArm);
            if (coatMaterial != null) upperArm.GetComponent<Renderer>().sharedMaterial = coatMaterial;

            var elbow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            elbow.name = "Elbow_Joint";
            elbow.transform.SetParent(armRoot.transform, false);
            elbow.transform.localPosition = new Vector3(side * 0.02f, -0.12f, -0.04f);
            elbow.transform.localScale = new Vector3(0.125f, 0.125f, 0.125f);
            DestroyCollider(elbow);
            if (coatMaterial != null) elbow.GetComponent<Renderer>().sharedMaterial = coatMaterial;

            var sleeve = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            sleeve.name = "Forearm_Sleeve";
            sleeve.transform.SetParent(armRoot.transform, false);
            sleeve.transform.localPosition = new Vector3(0f, 0.02f, 0.14f);
            sleeve.transform.localRotation = Quaternion.Euler(64f, side * 6f, side * -4f);
            sleeve.transform.localScale = new Vector3(0.095f, 0.24f, 0.095f);
            DestroyCollider(sleeve);
            if (coatMaterial != null) sleeve.GetComponent<Renderer>().sharedMaterial = coatMaterial;

            var cuff = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cuff.name = "Shirt_Cuff";
            cuff.transform.SetParent(armRoot.transform, false);
            cuff.transform.localPosition = new Vector3(0f, 0.06f, 0.29f);
            cuff.transform.localRotation = Quaternion.Euler(66f, side * 6f, side * -4f);
            cuff.transform.localScale = new Vector3(0.082f, 0.028f, 0.082f);
            DestroyCollider(cuff);
            if (cuffMaterial != null) cuff.GetComponent<Renderer>().sharedMaterial = cuffMaterial;

            var cufflink = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cufflink.name = "Brass_Cufflink";
            cufflink.transform.SetParent(cuff.transform, false);
            cufflink.transform.localPosition = new Vector3(side * 0.46f, 0f, 0f);
            cufflink.transform.localScale = new Vector3(0.22f, 0.32f, 0.22f);
            DestroyCollider(cufflink);
            if (brassMaterial != null) cufflink.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.name = "Hand_Palm";
            hand.transform.SetParent(armRoot.transform, false);
            hand.transform.localPosition = new Vector3(0f, 0.08f, 0.36f);
            hand.transform.localRotation = Quaternion.Euler(18f, side * 12f, side * -8f);
            hand.transform.localScale = new Vector3(0.072f, 0.034f, 0.082f);
            DestroyCollider(hand);
            if (skinMaterial != null) hand.GetComponent<Renderer>().sharedMaterial = skinMaterial;

            for (int i = 0; i < 4; i++)
            {
                var finger = GameObject.CreatePrimitive(PrimitiveType.Cube);
                finger.name = $"Finger_{i}";
                finger.transform.SetParent(hand.transform, false);
                float fx = -0.34f + (i * 0.23f);
                finger.transform.localPosition = new Vector3(fx, -0.05f, 0.52f);
                finger.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
                finger.transform.localScale = new Vector3(0.18f, 0.55f, 0.38f);
                DestroyCollider(finger);
                if (skinMaterial != null) finger.GetComponent<Renderer>().sharedMaterial = skinMaterial;
            }

            var thumb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            thumb.name = "Thumb";
            thumb.transform.SetParent(hand.transform, false);
            thumb.transform.localPosition = new Vector3(side * -0.48f, 0.10f, 0.14f);
            thumb.transform.localRotation = Quaternion.Euler(14f, side * -30f, side * 20f);
            thumb.transform.localScale = new Vector3(0.22f, 0.52f, 0.34f);
            DestroyCollider(thumb);
            if (skinMaterial != null) thumb.GetComponent<Renderer>().sharedMaterial = skinMaterial;

            return armRoot.transform;
        }

        private void BuildFlashlightProp(Transform leftArm, Shader shader)
        {
            if (leftArm == null) return;
            _flashlightRoot = new GameObject("Detective_BrassFlashlight");
            _flashlightRoot.transform.SetParent(leftArm, false);
            _flashlightRoot.transform.localPosition = new Vector3(0.03f, 0.10f, 0.42f);
            _flashlightRoot.transform.localRotation = Quaternion.Euler(-10f, 10f, 0f);

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "Torch_Barrel";
            barrel.transform.SetParent(_flashlightRoot.transform, false);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.044f, 0.11f, 0.044f);
            DestroyCollider(barrel);
            barrel.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            var bezel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bezel.name = "Torch_Bezel";
            bezel.transform.SetParent(_flashlightRoot.transform, false);
            bezel.transform.localPosition = new Vector3(0f, 0f, 0.115f);
            bezel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bezel.transform.localScale = new Vector3(0.062f, 0.022f, 0.062f);
            DestroyCollider(bezel);
            bezel.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lens.name = "Torch_Lens";
            lens.transform.SetParent(_flashlightRoot.transform, false);
            lens.transform.localPosition = new Vector3(0f, 0f, 0.132f);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lens.transform.localScale = new Vector3(0.052f, 0.006f, 0.052f);
            DestroyCollider(lens);
            var lensMat = new Material(shader) { color = new Color(1f, 0.94f, 0.76f) };
            lensMat.EnableKeyword("_EMISSION");
            lensMat.SetColor("_EmissionColor", new Color(1.0f, 0.88f, 0.60f) * 2.2f);
            lens.GetComponent<Renderer>().sharedMaterial = lensMat;

            // Attach warm tungsten SpotLight to camera so beam always aims dead-center smoothly
            var spotGo = new GameObject("Detective_FlashlightSpot");
            spotGo.transform.SetParent(cameraTransform, false);
            spotGo.transform.localPosition = new Vector3(-0.18f, -0.14f, 0.25f);
            spotGo.transform.localRotation = Quaternion.identity;
            _flashlightSpot = spotGo.AddComponent<Light>();
            _flashlightSpot.type = LightType.Spot;
            _flashlightSpot.color = new Color(1.0f, 0.90f, 0.72f);
            _flashlightSpot.intensity = 0f;
            _flashlightSpot.range = 17.5f;
            _flashlightSpot.spotAngle = 56f;
            _flashlightSpot.innerSpotAngle = 28f;
            _flashlightSpot.shadows = LightShadows.None;
            _flashlightSpot.enabled = false;

            _flashlightRoot.SetActive(false);
        }

        private void BuildPocketWatchProp(Transform leftArm, Shader shader)
        {
            if (leftArm == null) return;
            _pocketWatchRoot = new GameObject("Detective_PocketWatch");
            _pocketWatchRoot.transform.SetParent(leftArm, false);
            _pocketWatchRoot.transform.localPosition = new Vector3(0.05f, 0.11f, 0.38f);
            _pocketWatchRoot.transform.localRotation = Quaternion.Euler(-56f, 18f, -10f);

            var caseBody = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            caseBody.name = "Watch_Case";
            caseBody.transform.SetParent(_pocketWatchRoot.transform, false);
            caseBody.transform.localScale = new Vector3(0.072f, 0.010f, 0.072f);
            DestroyCollider(caseBody);
            caseBody.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            var dial = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dial.name = "Watch_Dial";
            dial.transform.SetParent(_pocketWatchRoot.transform, false);
            dial.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            dial.transform.localScale = new Vector3(0.060f, 0.003f, 0.060f);
            DestroyCollider(dial);
            var dialMat = new Material(shader) { color = new Color(0.96f, 0.93f, 0.85f) };
            dial.GetComponent<Renderer>().sharedMaterial = dialMat;

            var lidPivot = new GameObject("Watch_LidPivot");
            lidPivot.transform.SetParent(_pocketWatchRoot.transform, false);
            lidPivot.transform.localPosition = new Vector3(0f, 0.011f, 0.036f);
            _pocketWatchLid = lidPivot.transform;

            var lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lid.name = "Watch_Lid";
            lid.transform.SetParent(lidPivot.transform, false);
            lid.transform.localPosition = new Vector3(0f, 0.003f, -0.036f);
            lid.transform.localScale = new Vector3(0.071f, 0.004f, 0.071f);
            DestroyCollider(lid);
            lid.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            _pocketWatchRoot.SetActive(false);
        }

        private void BuildMagnifyingGlassProp(Transform rightArm, Shader shader)
        {
            if (rightArm == null) return;
            _magnifierRoot = new GameObject("Detective_MagnifyingGlass");
            _magnifierRoot.transform.SetParent(rightArm, false);
            _magnifierRoot.transform.localPosition = new Vector3(-0.04f, 0.10f, 0.40f);
            _magnifierRoot.transform.localRotation = Quaternion.Euler(14f, -14f, 8f);

            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "Magnifier_Handle";
            handle.transform.SetParent(_magnifierRoot.transform, false);
            handle.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            handle.transform.localScale = new Vector3(0.022f, 0.075f, 0.022f);
            DestroyCollider(handle);
            handle.GetComponent<Renderer>().sharedMaterial = coatMaterial;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Magnifier_BrassRim";
            rim.transform.SetParent(_magnifierRoot.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.085f, 0f);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localScale = new Vector3(0.118f, 0.009f, 0.118f);
            DestroyCollider(rim);
            rim.GetComponent<Renderer>().sharedMaterial = brassMaterial;

            var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glass.name = "Magnifier_Lens";
            glass.transform.SetParent(_magnifierRoot.transform, false);
            glass.transform.localPosition = new Vector3(0f, 0.085f, 0f);
            glass.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            glass.transform.localScale = new Vector3(0.104f, 0.011f, 0.104f);
            DestroyCollider(glass);
            var glassMat = new Material(shader) { color = new Color(0.84f, 0.92f, 0.96f, 0.28f) };
            if (glassMat.HasProperty("_Surface")) glassMat.SetFloat("_Surface", 1f);
            if (glassMat.HasProperty("_Blend")) glassMat.SetFloat("_Blend", 0f);
            glassMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glassMat.SetOverrideTag("RenderType", "Transparent");
            glassMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glassMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glassMat.SetInt("_ZWrite", 0);
            if (glassMat.HasProperty("_Smoothness")) glassMat.SetFloat("_Smoothness", 0.95f);
            glassMat.renderQueue = 3000;
            _ownedRuntimeMaterials.Add(glassMat);
            glass.GetComponent<Renderer>().sharedMaterial = glassMat;

            _magnifierRoot.SetActive(false);
        }

        private void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        // --- Public Action & Tool Triggers ---

        public void TriggerAction(HandActionType action)
        {
            _activeAction = action;
            _actionTimer = 0f;
            _actionDuration = action switch
            {
                HandActionType.Knock => 0.56f,
                HandActionType.DoorTurn => 0.44f,
                HandActionType.PickupSwipe => 0.40f,
                HandActionType.ThrowProp => 0.34f,
                _ => 0.34f
            };
        }

        public void TriggerReachPress() => TriggerAction(HandActionType.ReachPress);
        public void TriggerDoorTurn() => TriggerAction(HandActionType.DoorTurn);
        public void TriggerPickupSwipe() => TriggerAction(HandActionType.PickupSwipe);
        public void TriggerKnockAction() => TriggerAction(HandActionType.Knock);
        public void TriggerThrowAction() => TriggerAction(HandActionType.ThrowProp);

        public void SetHoldingProp(bool holding) => _holdingProp = holding;
        public void SetMagnifying(bool magnifying) => _magnifying = magnifying;

        public void SetFlashlight(bool on)
        {
            _flashlightOn = on;
            if (_flashlightOn) _watchTimer = 0f;
        }

        public void TriggerPocketWatchCheck(float duration = 3.6f)
        {
            _watchTimer = _watchTimer > 0.2f ? 0f : duration;
        }

        public void UpdateViewmodel(bool isGrounded, bool isMoving, bool isSprinting, bool isCrouching, float mouseX, float mouseY)
        {
            if (_viewmodelRoot == null) return;

            float dt = Time.deltaTime;
            float exp8 = 1f - Mathf.Exp(-8.5f * dt);
            float exp12 = 1f - Mathf.Exp(-12.0f * dt);

            // 1. Update Tool Blend States
            if (_watchTimer > 0f) _watchTimer = Mathf.Max(0f, _watchTimer - dt);
            _flashlightBlend = Mathf.Lerp(_flashlightBlend, (_flashlightOn && _watchTimer <= 0f) ? 1f : 0f, exp8);
            _watchBlend = Mathf.Lerp(_watchBlend, _watchTimer > 0f ? 1f : 0f, exp8);
            _magnifierBlend = Mathf.Lerp(_magnifierBlend, (_magnifying && !_holdingProp) ? 1f : 0f, exp12);
            _holdBlend = Mathf.Lerp(_holdBlend, _holdingProp ? 1f : 0f, exp8);

            if (_flashlightRoot != null) _flashlightRoot.SetActive(_flashlightBlend > 0.05f);
            if (_pocketWatchRoot != null)
            {
                _pocketWatchRoot.SetActive(_watchBlend > 0.05f);
                if (_pocketWatchLid != null)
                {
                    _pocketWatchLid.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -108f, _watchBlend), 0f, 0f);
                }
            }
            if (_magnifierRoot != null) _magnifierRoot.SetActive(_magnifierBlend > 0.05f);

            if (_flashlightSpot != null)
            {
                float targetIntensity = _flashlightOn ? 28.0f : 0f;
                _flashlightSpot.intensity = Mathf.Lerp(_flashlightSpot.intensity, targetIntensity, 1f - Mathf.Exp(-16f * dt));
                _flashlightSpot.enabled = _flashlightSpot.intensity > 0.04f;
            }

            // 2. Mouse Look Inertia Sway
            float swayScale = _magnifying ? 0.35f : 1.0f;
            float swayX = Mathf.Clamp(-mouseX * swayAmount * swayScale, -maxSway, maxSway);
            float swayY = Mathf.Clamp(-mouseY * swayAmount * swayScale, -maxSway, maxSway);
            Vector3 targetSwayPos = _baseViewmodelPos + new Vector3(swayX, swayY, 0f);

            // 3. Landing Spring Damping
            _landingDip = Mathf.SmoothDamp(_landingDip, 0f, ref _landingDipVelocity, 0.18f);

            // 4. Locomotion Bobbing & Base Arm Targets
            Vector3 bobPos = Vector3.zero;
            Quaternion bobRot = Quaternion.identity;
            float armPump = 0f;

            if (isMoving && isGrounded)
            {
                float freq = isSprinting ? runBobFrequency : walkBobFrequency;
                float ampH = (isSprinting ? runBobHorizontal : walkBobHorizontal) * swayScale;
                float ampV = (isSprinting ? runBobVertical : walkBobVertical) * swayScale;
                float pitch = (isSprinting ? runArmPitch : walkArmPitch) * swayScale;

                _animTimer += dt * freq;

                float bx = Mathf.Cos(_animTimer * 0.5f) * ampH;
                float by = Mathf.Sin(_animTimer) * ampV;

                bobPos = new Vector3(bx, by, 0f);
                bobRot = Quaternion.Euler(Mathf.Sin(_animTimer) * pitch, bx * 22f, -bx * 34f);
                armPump = Mathf.Sin(_animTimer) * (isSprinting ? 7.5f : 3.2f) * swayScale;
            }
            else
            {
                _animTimer = 0f;
                float breath = Mathf.Sin(Time.time * breatheFrequency);
                bobPos = new Vector3(0f, breath * breatheVerticalAmount, 0f);
                bobRot = Quaternion.Euler(breath * breatheRotationalAmount, 0f, 0f);
            }

            // 5. Compute Left Arm Pose (Base -> Flashlight / Pocket Watch / Holding Prop)
            Vector3 leftPos = _baseLeftArmPos;
            Vector3 leftEuler = new Vector3(8f + armPump, 16f, -12f);

            if (_flashlightBlend > 0.001f)
            {
                leftPos = Vector3.Lerp(leftPos, _baseLeftArmPos + new Vector3(0.08f, 0.15f, 0.08f), _flashlightBlend);
                leftEuler = Vector3.Lerp(leftEuler, new Vector3(-2f + armPump * 0.35f, 6f, -4f), _flashlightBlend);
            }
            if (_watchBlend > 0.001f)
            {
                leftPos = Vector3.Lerp(leftPos, _baseLeftArmPos + new Vector3(0.20f, 0.22f, 0.06f), _watchBlend);
                leftEuler = Vector3.Lerp(leftEuler, new Vector3(-22f, 34f, -24f), _watchBlend);
            }
            if (_holdBlend > 0.001f)
            {
                leftPos = Vector3.Lerp(leftPos, _baseLeftArmPos + new Vector3(0.11f, 0.12f, 0.14f), _holdBlend);
                leftEuler = Vector3.Lerp(leftEuler, new Vector3(-12f, 24f, -8f), _holdBlend);
            }

            // 6. Compute Right Arm Pose (Base -> Magnifier / Holding Prop / One-Shot Gestures)
            Vector3 rightPos = _baseRightArmPos;
            Vector3 rightEuler = new Vector3(8f - armPump, -16f, 12f);

            if (_magnifierBlend > 0.001f)
            {
                rightPos = Vector3.Lerp(rightPos, _baseRightArmPos + new Vector3(-0.14f, 0.20f, 0.08f), _magnifierBlend);
                rightEuler = Vector3.Lerp(rightEuler, new Vector3(-14f, -10f, 6f), _magnifierBlend);
            }
            if (_holdBlend > 0.001f)
            {
                rightPos = Vector3.Lerp(rightPos, _baseRightArmPos + new Vector3(-0.11f, 0.12f, 0.14f), _holdBlend);
                rightEuler = Vector3.Lerp(rightEuler, new Vector3(-12f, -24f, 8f), _holdBlend);
            }

            // Evaluate active one-shot right-hand interaction gesture
            if (_activeAction != HandActionType.None)
            {
                _actionTimer += dt;
                float u = Mathf.Clamp01(_actionTimer / Mathf.Max(0.05f, _actionDuration));
                float bell = Mathf.Sin(u * Mathf.PI);

                switch (_activeAction)
                {
                    case HandActionType.ReachPress:
                        rightPos += new Vector3(-0.09f * bell, 0.11f * bell, 0.22f * bell);
                        rightEuler += new Vector3(-16f * bell, -14f * bell, -8f * bell);
                        break;

                    case HandActionType.DoorTurn:
                        float twist = Mathf.Sin(Mathf.Clamp01((u - 0.15f) / 0.65f) * Mathf.PI);
                        rightPos += new Vector3(-0.08f * bell, 0.10f * bell, 0.24f * bell);
                        rightEuler += new Vector3(-14f * bell, -10f * bell, -48f * twist);
                        break;

                    case HandActionType.PickupSwipe:
                        rightPos += new Vector3(-0.13f * bell, -0.05f * bell + 0.09f * u * (1f - u) * 4f, 0.18f * bell);
                        rightEuler += new Vector3(22f * bell, -22f * bell, 18f * bell);
                        break;

                    case HandActionType.Knock:
                        // Three distinct realistic knuckle raps!
                        float rap = Mathf.Pow(Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)), 1.6f);
                        float lift = Mathf.Sin(u * Mathf.PI);
                        rightPos += new Vector3(-0.11f * lift, 0.15f * lift, 0.15f * lift + 0.09f * rap);
                        rightEuler += new Vector3(-28f * lift + 14f * rap, -12f * lift, -16f * lift);
                        break;

                    case HandActionType.ThrowProp:
                        float surge = Mathf.Sin(u * Mathf.PI);
                        rightPos += new Vector3(-0.06f * surge, 0.09f * surge, 0.28f * surge);
                        rightEuler += new Vector3(-28f * surge, -10f * surge, 0f);
                        leftPos += new Vector3(0.05f * surge, 0.06f * surge, 0.18f * surge);
                        leftEuler += new Vector3(-20f * surge, 10f * surge, 0f);
                        break;
                }

                if (_actionTimer >= _actionDuration)
                {
                    _activeAction = HandActionType.None;
                }
            }

            if (_leftArm != null)
            {
                _leftArm.localPosition = Vector3.Lerp(_leftArm.localPosition, leftPos, exp12);
                _leftArm.localRotation = Quaternion.Slerp(_leftArm.localRotation, Quaternion.Euler(leftEuler), exp12);
            }
            if (_rightArm != null)
            {
                _rightArm.localPosition = Vector3.Lerp(_rightArm.localPosition, rightPos, exp12);
                _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, Quaternion.Euler(rightEuler), exp12);
            }

            // Apply Landing Compression Dip & Root Smoothing
            bobPos.y += _landingDip;
            Vector3 finalTargetPos = targetSwayPos + bobPos;
            if (isCrouching) finalTargetPos.y -= 0.04f;

            float rootT = 1f - Mathf.Exp(-swaySmooth * dt);
            _currentViewmodelPos = Vector3.Lerp(_currentViewmodelPos, finalTargetPos, rootT);
            _currentViewmodelRot = Quaternion.Slerp(_currentViewmodelRot, bobRot, rootT);

            _viewmodelRoot.transform.localPosition = _currentViewmodelPos;
            _viewmodelRoot.transform.localRotation = _currentViewmodelRot;
        }

        private readonly List<Material> _ownedRuntimeMaterials = new();

        public void TriggerLandingImpact(float impactVelocity)
        {
            _landingDip = -Mathf.Clamp(Mathf.Abs(impactVelocity) * 0.012f, 0.03f, 0.09f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedRuntimeMaterials.Count; i++)
            {
                if (_ownedRuntimeMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_ownedRuntimeMaterials[i]);
                else DestroyImmediate(_ownedRuntimeMaterials[i]);
            }
            _ownedRuntimeMaterials.Clear();
        }
    }
}
