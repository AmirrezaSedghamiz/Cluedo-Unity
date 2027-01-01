using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Procedural.NPCs;
using TomorrowsCrime.UI.Core;

namespace TomorrowsCrime.NPC
{
    public enum NPCEmotion
    {
        Neutral,
        WarmSmile,
        Happy,
        Sad,
        Angry,
        Surprised,
        Suspicious,
        Nervous
    }

    /// <summary>
    /// Procedural humanoid locomotion, BlendShape facial emotion, and real multi-viseme lip-sync controller
    /// for Tomorrow's Crime NPCs. Drives 9 sculpted Blender BlendShapes (Mouth_Open_AA, Mouth_Wide_EE,
    /// Mouth_Round_OO, Mouth_Closed_MBP, Expr_Smile, Expr_Sad, Expr_Angry, Expr_Surprised, Expr_Suspicious)
    /// synchronized with spoken English/Persian text phonemes, live TTS audio amplitude, eyebrow pose,
    /// eyelid aperture, blinking, eye micro-saccades, and conversational head/hand gestures.
    /// </summary>
    public class NPCProceduralAnimator : MonoBehaviour
    {
        private enum VisemeKind { Rest, OpenAA, WideEE, RoundOO, ClosedMBP }

        private struct VisemeStep
        {
            public VisemeKind Kind;
            public float Duration;
            public float Strength;
        }

        [Header("Locomotion Tuning")]
        [SerializeField] private float walkStrideRate = 3.2f;
        [SerializeField] private float runStrideRate = 4.2f;
        [SerializeField] private float walkLegAngle = 28.0f;
        [SerializeField] private float runLegAngle = 44.0f;
        [SerializeField] private float walkArmAngle = 22.0f;
        [SerializeField] private float runArmAngle = 38.0f;
        [SerializeField] private float verticalBobAmount = 0.04f;

        [Header("Head & Eye Tracking")]
        [SerializeField] private bool enableHeadLookAt = true;
        [SerializeField] private float lookAtDistance = 8.0f;
        [SerializeField] private float maxLookAtAngle = 88.0f;
        [SerializeField] private float proximityBodyTurnDistance = 4.2f;
        [SerializeField] private float maxEyeYaw = 15.0f;
        [SerializeField] private float maxEyePitch = 9.0f;

        // Limb Transforms
        private Transform _headTransform;
        private Transform _torsoTransform;
        private Transform _leftLegTransform;
        private Transform _rightLegTransform;
        private Transform _leftArmTransform;
        private Transform _rightArmTransform;

        // Facial Animation Transforms (Blender Anatomical Heads)
        private Transform _eyeL;
        private Transform _eyeR;
        private Transform _eyelidUpperL;
        private Transform _eyelidUpperR;
        private Transform _eyebrowL;
        private Transform _eyebrowR;
        private Transform _mustache;

        // SkinnedMeshRenderer & 9 Blender Facial BlendShape Indices
        private float _playerLookupTimer;
        private SkinnedMeshRenderer _faceMesh;
        private int _bsOpenAA = -1;
        private int _bsWideEE = -1;
        private int _bsRoundOO = -1;
        private int _bsClosedMBP = -1;
        private int _bsSmile = -1;
        private int _bsSad = -1;
        private int _bsAngry = -1;
        private int _bsSurprised = -1;
        private int _bsSuspicious = -1;

        // Smoothed BlendShape weights (0..100)
        private float _wOpenAA, _wWideEE, _wRoundOO, _wClosedMBP;
        private float _wSmile, _wSad, _wAngry, _wSurprised, _wSuspicious;

        // Emotion state
        private NPCEmotion _baseEmotion = NPCEmotion.Neutral;
        private float _baseEmotionIntensity = 0.28f;
        private NPCEmotion _activeEmotion = NPCEmotion.Neutral;
        private float _activeEmotionIntensity;
        private float _emotionHoldTimer;

        // Text-synchronized multi-viseme lip-sync sequence (English + Persian)
        private readonly List<VisemeStep> _visemeQueue = new List<VisemeStep>(128);
        private int _visemeIndex;
        private float _visemeElapsed;
        private float _textSpeechFallbackTimer;

        // Pivot anchors for anatomical hip and shoulder rotation
        private Transform _leftHipPivot;
        private Transform _rightHipPivot;
        private Transform _leftShoulderPivot;
        private Transform _rightShoulderPivot;

        // Baseline transforms
        private Quaternion _baseHeadRot;
        private Quaternion _baseTorsoRot;
        private Vector3 _baseTorsoPos;
        private Quaternion _baseEyeLRot = Quaternion.identity;
        private Quaternion _baseEyeRRot = Quaternion.identity;
        private Quaternion _baseLidLRot = Quaternion.identity;
        private Quaternion _baseLidRRot = Quaternion.identity;
        private Vector3 _baseBrowLPos;
        private Vector3 _baseBrowRPos;
        private Quaternion _baseBrowLRot = Quaternion.identity;
        private Quaternion _baseBrowRRot = Quaternion.identity;
        private Vector3 _baseMustachePos;

        // Blink & Saccade State
        private float _blinkCountdown = 3.2f;
        private float _blinkTimer = -1f;
        private bool _pendingDoubleBlink;
        private float _saccadeTimer = 1.4f;
        private Vector2 _saccadeOffset;
        private float _talkPhase;
        private Vector3 _attentionWorldPoint;
        private float _attentionTimer;

        private NavMeshAgent _agent;
        private NPCController _controller;
        private Transform _playerTransform;
        private Transform _playerRootTransform;
        private bool _playerRefIsCamera;
        private Vector3 _lastWorldPos;
        private float _stridePhase;
        private float _currentSpeed;
        private float _smoothedSpeed;
        private float _personaSeed;

        public NPCEmotion CurrentEmotion => _emotionHoldTimer > 0f ? _activeEmotion : _baseEmotion;
        public bool HasFacialBlendShapes => _faceMesh != null && (_bsOpenAA >= 0 || _bsSmile >= 0);
        public bool IsLookingAtPlayer { get; private set; }
        public float LookAtDistance => lookAtDistance;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _controller = GetComponent<NPCController>();
            _lastWorldPos = transform.position;
            _personaSeed = Mathf.Abs(gameObject.name.GetHashCode() % 1000) * 0.013f;
            _blinkCountdown = 1.6f + (_personaSeed % 3.5f);

            LocateLimbsAndSetupPivots();
            ConfigurePersonalityBaseline();
        }

        private void Start()
        {
            EnsurePlayerRef();
            if (_faceMesh == null) LocateFacialBlendShapes();
            ConfigurePersonalityBaseline();
        }

        private void ConfigurePersonalityBaseline()
        {
            if (_controller == null || _controller.Profile == null) return;
            switch (_controller.Profile.Role)
            {
                case NPCRole.Concierge:
                case NPCRole.Receptionist:
                case NPCRole.DetectiveAssistant:
                    _baseEmotion = NPCEmotion.WarmSmile;
                    _baseEmotionIntensity = 0.36f;
                    break;
                case NPCRole.SocietyLady:
                    _baseEmotion = NPCEmotion.WarmSmile;
                    _baseEmotionIntensity = 0.44f;
                    break;
                case NPCRole.HousekeepingMaid:
                    _baseEmotion = NPCEmotion.Nervous;
                    _baseEmotionIntensity = 0.30f;
                    break;
                case NPCRole.HeadChef:
                case NPCRole.WealthyGuest:
                    _baseEmotion = NPCEmotion.Suspicious;
                    _baseEmotionIntensity = 0.34f;
                    break;
                case NPCRole.MaintenanceEngineer:
                case NPCRole.HotelManager:
                case NPCRole.JournalistGuest:
                    _baseEmotion = NPCEmotion.Suspicious;
                    _baseEmotionIntensity = 0.28f;
                    break;
                default:
                    _baseEmotion = NPCEmotion.Neutral;
                    _baseEmotionIntensity = 0.18f;
                    break;
            }
        }

        private void LocateLimbsAndSetupPivots()
        {
            var allTransforms = GetComponentsInChildren<Transform>(true);
            Transform shoeL = null;
            Transform shoeR = null;

            foreach (var t in allTransforms)
            {
                string raw = t.name;
                string lower = raw.ToLower();
                if (_headTransform == null && lower == "head") _headTransform = t;
                else if (_torsoTransform == null && lower.Contains("torso")) _torsoTransform = t;
                else if (_leftLegTransform == null && (lower.Contains("leftleg") || lower.Contains("leg_l"))) _leftLegTransform = t;
                else if (_rightLegTransform == null && (lower.Contains("rightleg") || lower.Contains("leg_r"))) _rightLegTransform = t;
                else if (_leftArmTransform == null && (lower.Contains("arm_l") || lower.Contains("leftarm"))) _leftArmTransform = t;
                else if (_rightArmTransform == null && (lower.Contains("arm_r") || lower.Contains("rightarm"))) _rightArmTransform = t;

                if (shoeL == null && (lower.Contains("shoe_l") || lower.Contains("foot_l") || lower.Contains("shoe.l"))) shoeL = t;
                else if (shoeR == null && (lower.Contains("shoe_r") || lower.Contains("foot_r") || lower.Contains("shoe.r"))) shoeR = t;

                // Facial animation anchors
                if (_eyeL == null && raw == "Eye_L") _eyeL = t;
                else if (_eyeR == null && raw == "Eye_R") _eyeR = t;
                else if (_eyelidUpperL == null && raw == "Eyelid_Upper_L") _eyelidUpperL = t;
                else if (_eyelidUpperR == null && raw == "Eyelid_Upper_R") _eyelidUpperR = t;
                else if (_eyebrowL == null && raw == "Eyebrow_L") _eyebrowL = t;
                else if (_eyebrowR == null && raw == "Eyebrow_R") _eyebrowR = t;
                else if (_mustache == null && lower.Contains("mustache")) _mustache = t;
            }

            if (_headTransform == null)
            {
                foreach (var t in allTransforms)
                {
                    if (t.name.ToLower().Contains("head")) { _headTransform = t; break; }
                }
            }

            if (shoeL != null && _leftLegTransform != null && shoeL.parent != _leftLegTransform)
                shoeL.SetParent(_leftLegTransform, true);
            if (shoeR != null && _rightLegTransform != null && shoeR.parent != _rightLegTransform)
                shoeR.SetParent(_rightLegTransform, true);

            if (_leftLegTransform != null && _leftHipPivot == null)
                _leftHipPivot = CreatePivotAnchor(_leftLegTransform, "Pivot_Hip_L", new Vector3(0f, 0.45f, 0f));
            if (_rightLegTransform != null && _rightHipPivot == null)
                _rightHipPivot = CreatePivotAnchor(_rightLegTransform, "Pivot_Hip_R", new Vector3(0f, 0.45f, 0f));
            if (_leftArmTransform != null && _leftShoulderPivot == null)
                _leftShoulderPivot = CreatePivotAnchor(_leftArmTransform, "Pivot_Shoulder_L", new Vector3(0f, 0.32f, 0f));
            if (_rightArmTransform != null && _rightShoulderPivot == null)
                _rightShoulderPivot = CreatePivotAnchor(_rightArmTransform, "Pivot_Shoulder_R", new Vector3(0f, 0.32f, 0f));

            if (_headTransform != null) _baseHeadRot = _headTransform.localRotation;
            if (_torsoTransform != null)
            {
                _baseTorsoRot = _torsoTransform.localRotation;
                _baseTorsoPos = _torsoTransform.localPosition;
            }
            if (_eyeL != null) _baseEyeLRot = _eyeL.localRotation;
            if (_eyeR != null) _baseEyeRRot = _eyeR.localRotation;
            if (_eyelidUpperL != null) _baseLidLRot = _eyelidUpperL.localRotation;
            if (_eyelidUpperR != null) _baseLidRRot = _eyelidUpperR.localRotation;
            if (_eyebrowL != null)
            {
                _baseBrowLPos = _eyebrowL.localPosition;
                _baseBrowLRot = _eyebrowL.localRotation;
            }
            if (_eyebrowR != null)
            {
                _baseBrowRPos = _eyebrowR.localPosition;
                _baseBrowRRot = _eyebrowR.localRotation;
            }
            if (_mustache != null) _baseMustachePos = _mustache.localPosition;

            LocateFacialBlendShapes();
        }

        public void LocateFacialBlendShapes()
        {
            var skinned = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in skinned)
            {
                if (smr == null || smr.sharedMesh == null || smr.sharedMesh.blendShapeCount <= 0) continue;
                var m = smr.sharedMesh;
                int openIdx = FindBlendShapeIndex(m, "Mouth_Open_AA");
                int smileIdx = FindBlendShapeIndex(m, "Expr_Smile");
                if (openIdx >= 0 || smileIdx >= 0)
                {
                    _faceMesh = smr;
                    _faceMesh.updateWhenOffscreen = false;
                    _bsOpenAA = openIdx;
                    _bsWideEE = FindBlendShapeIndex(m, "Mouth_Wide_EE");
                    _bsRoundOO = FindBlendShapeIndex(m, "Mouth_Round_OO");
                    _bsClosedMBP = FindBlendShapeIndex(m, "Mouth_Closed_MBP");
                    _bsSmile = smileIdx;
                    _bsSad = FindBlendShapeIndex(m, "Expr_Sad");
                    _bsAngry = FindBlendShapeIndex(m, "Expr_Angry");
                    _bsSurprised = FindBlendShapeIndex(m, "Expr_Surprised");
                    _bsSuspicious = FindBlendShapeIndex(m, "Expr_Suspicious");
                    return;
                }
            }
        }

        private static int FindBlendShapeIndex(Mesh mesh, string targetName)
        {
            int idx = mesh.GetBlendShapeIndex(targetName);
            if (idx >= 0) return idx;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string bn = mesh.GetBlendShapeName(i);
                if (!string.IsNullOrEmpty(bn) && bn.EndsWith(targetName, System.StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private Transform CreatePivotAnchor(Transform limb, string pivotName, Vector3 offsetFromCenterToJoint)
        {
            Transform parent = limb.parent;
            var pivot = new GameObject(pivotName).transform;
            pivot.SetParent(parent, false);
            Vector3 scaledLocalOffset = new Vector3(
                offsetFromCenterToJoint.x * limb.localScale.x,
                offsetFromCenterToJoint.y * limb.localScale.y,
                offsetFromCenterToJoint.z * limb.localScale.z);
            pivot.position = limb.TransformPoint(scaledLocalOffset);
            pivot.rotation = limb.rotation;
            limb.SetParent(pivot, true);
            return pivot;
        }

        /// <summary>
        /// Sets an expressive facial emotion (Smile, Happy, Sad, Angry, Surprised, Suspicious, Nervous, Neutral)
        /// driving BlendShapes, eyebrow angle/height, and eyelid aperture smoothly.
        /// </summary>
        public void SetEmotion(NPCEmotion emotion, float intensity = 0.85f, float durationSeconds = 9.0f)
        {
            _activeEmotion = emotion;
            _activeEmotionIntensity = Mathf.Clamp01(intensity);
            _emotionHoldTimer = Mathf.Max(0.5f, durationSeconds);
        }

        /// <summary>
        /// Clears any active dialogue lip-sync queue and returns smoothly to resting personality expression.
        /// </summary>
        public void StopDialogueExpression()
        {
            _visemeQueue.Clear();
            _visemeIndex = 0;
            _visemeElapsed = 0f;
            _textSpeechFallbackTimer = 0f;
            _emotionHoldTimer = Mathf.Min(_emotionHoldTimer, 1.2f);
        }

        /// <summary>
        /// Parses an English or Persian spoken line into a real timed viseme sequence (AA / EE / OO / MBP / Rest)
        /// and sets the corresponding facial emotion so mouth movement matches the spoken words naturally.
        /// </summary>
        public void NotifySpokenLine(string spokenText, NPCEmotion emotion = NPCEmotion.Neutral, float emotionIntensity = 0.85f)
        {
            if (_faceMesh == null) LocateFacialBlendShapes();

            _visemeQueue.Clear();
            _visemeIndex = 0;
            _visemeElapsed = 0f;

            if (!string.IsNullOrEmpty(spokenText))
            {
                BuildVisemeTimeline(spokenText, _visemeQueue);
                float totalSec = 0f;
                for (int i = 0; i < _visemeQueue.Count; i++) totalSec += _visemeQueue[i].Duration;
                _textSpeechFallbackTimer = Mathf.Clamp(totalSec, 1.2f, 18.0f);
                SetEmotion(emotion, emotionIntensity, Mathf.Max(totalSec + 2.5f, 6.0f));
            }
            else
            {
                SetEmotion(emotion, emotionIntensity, 5.0f);
            }
        }

        private static void BuildVisemeTimeline(string text, List<VisemeStep> output)
        {
            VisemeKind lastKind = VisemeKind.Rest;
            for (int i = 0; i < text.Length; i++)
            {
                char raw = text[i];
                char c = char.ToLowerInvariant(raw);

                // Punctuation & word boundary pauses
                if (c == '.' || c == '!' || c == '?' || c == '؟' || c == ';' || c == '؛' || c == ':' || c == '\n')
                {
                    output.Add(new VisemeStep { Kind = VisemeKind.Rest, Duration = 0.22f, Strength = 0f });
                    lastKind = VisemeKind.Rest;
                    continue;
                }
                if (c == ',' || c == '،' || c == '—' || c == '-')
                {
                    output.Add(new VisemeStep { Kind = VisemeKind.Rest, Duration = 0.13f, Strength = 0f });
                    lastKind = VisemeKind.Rest;
                    continue;
                }
                if (char.IsWhiteSpace(c))
                {
                    if (lastKind != VisemeKind.Rest)
                    {
                        output.Add(new VisemeStep { Kind = VisemeKind.Rest, Duration = 0.055f, Strength = 0f });
                        lastKind = VisemeKind.Rest;
                    }
                    continue;
                }

                VisemeKind nextKind;
                float dur;
                float strength;

                // Bilabials (lips press closed): English m/b/p + Persian م/ب/پ
                if (c == 'm' || c == 'b' || c == 'p' || c == 'م' || c == 'ب' || c == 'پ')
                {
                    nextKind = VisemeKind.ClosedMBP;
                    dur = 0.075f;
                    strength = 0.92f;
                }
                // Rounded vowels & labiovelars: English o/u/w/q + Persian و/ق/غ
                else if (c == 'o' || c == 'u' || c == 'w' || c == 'و' || c == 'ق')
                {
                    nextKind = VisemeKind.RoundOO;
                    dur = 0.105f;
                    strength = 0.90f;
                }
                // Wide / bright vowels & sibilants: English e/i/y/s/z/c + Persian ی/ي/ش/س/ز/چ/ج
                else if (c == 'e' || c == 'i' || c == 'y' || c == 'ی' || c == 'ي' || c == 'ئ' || c == 'ش' || c == 'س' || c == 'ز')
                {
                    nextKind = VisemeKind.WideEE;
                    dur = 0.095f;
                    strength = 0.85f;
                }
                // Open jaw vowels: English a/h + Persian ا/آ/أ/ع/ه/ح/خ
                else if (c == 'a' || c == 'ا' || c == 'آ' || c == 'أ' || c == 'ع' || c == 'ه' || c == 'ح' || c == 'خ')
                {
                    nextKind = VisemeKind.OpenAA;
                    dur = 0.115f;
                    strength = 0.96f;
                }
                // Labiodentals & stops: English f/v/d/t/n/l/r/k/g + remaining Persian consonants
                else if (c == 'f' || c == 'v' || c == 'ف')
                {
                    nextKind = VisemeKind.ClosedMBP;
                    dur = 0.068f;
                    strength = 0.58f;
                }
                else
                {
                    // In Persian (abjad), short vowels between consonants are unwritten: alternate subtle open/wide articulation!
                    bool isPersianConsonant = raw >= '\u0600' && raw <= '\u06FF';
                    if (isPersianConsonant)
                    {
                        nextKind = (i % 3 == 0) ? VisemeKind.OpenAA : VisemeKind.WideEE;
                        dur = 0.082f;
                        strength = (i % 3 == 0) ? 0.68f : 0.52f;
                    }
                    else
                    {
                        // English consonant transition
                        if (lastKind == VisemeKind.OpenAA || lastKind == VisemeKind.WideEE || lastKind == VisemeKind.RoundOO)
                            continue;
                        nextKind = VisemeKind.OpenAA;
                        dur = 0.065f;
                        strength = 0.42f;
                    }
                }

                // Coalesce identical back-to-back visemes so speech flows like real syllables
                if (nextKind == lastKind && output.Count > 0)
                {
                    var prev = output[output.Count - 1];
                    prev.Duration = Mathf.Min(0.18f, prev.Duration + dur * 0.45f);
                    prev.Strength = Mathf.Max(prev.Strength, strength);
                    output[output.Count - 1] = prev;
                }
                else
                {
                    output.Add(new VisemeStep { Kind = nextKind, Duration = dur, Strength = strength });
                    lastKind = nextKind;
                }
            }
        }

        private void Update()
        {
            if (UIManager.IsWorldRenderingSuppressed ||
                TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro) return;

            CalculateSpeed();
            UpdateLocomotionAnimation();
            UpdateHeadLookAt();
            UpdateFacialAnimation();
        }

        private static float ExpDamp(float rate) => 1f - Mathf.Exp(-rate * Time.deltaTime);

        private void CalculateSpeed()
        {
            if (_agent != null && _agent.isOnNavMesh)
            {
                _currentSpeed = _agent.velocity.magnitude;
            }
            else
            {
                float dist = Vector3.Distance(transform.position, _lastWorldPos);
                _currentSpeed = dist / Mathf.Max(Time.deltaTime, 0.0001f);
            }
            _lastWorldPos = transform.position;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, _currentSpeed, ExpDamp(8.0f));
        }

        /// <summary>
        /// Directs this NPC's gaze and subtle posture toward a world sound/interaction event
        /// (such as a ringing reception service bell or a knock on a nearby door).
        /// </summary>
        public void AttendToPoint(Vector3 worldPoint, float durationSeconds = 4.0f)
        {
            _attentionWorldPoint = worldPoint;
            _attentionTimer = Mathf.Max(_attentionTimer, durationSeconds);
        }

        private void UpdateLocomotionAnimation()
        {
            bool isMoving = _smoothedSpeed > 0.12f;
            bool isRunning = _smoothedSpeed > 3.4f;

            if (isMoving)
            {
                float rate = isRunning ? runStrideRate : walkStrideRate;
                float strideFreq = rate * (_smoothedSpeed / 3.0f);
                _stridePhase += Time.deltaTime * strideFreq * Mathf.PI * 2.0f;

                float legAmp = isRunning ? runLegAngle : walkLegAngle;
                float armAmp = isRunning ? runArmAngle : walkArmAngle;

                if (_leftHipPivot != null) _leftHipPivot.localRotation = Quaternion.Euler(Mathf.Sin(_stridePhase) * legAmp, 0f, 0f);
                if (_rightHipPivot != null) _rightHipPivot.localRotation = Quaternion.Euler(-Mathf.Sin(_stridePhase) * legAmp, 0f, 0f);
                if (_leftShoulderPivot != null) _leftShoulderPivot.localRotation = Quaternion.Euler(-Mathf.Sin(_stridePhase) * armAmp, 0f, 0f);
                if (_rightShoulderPivot != null) _rightShoulderPivot.localRotation = Quaternion.Euler(Mathf.Sin(_stridePhase) * armAmp, 0f, 0f);

                if (_torsoTransform != null)
                {
                    float bob = Mathf.Abs(Mathf.Sin(_stridePhase)) * verticalBobAmount * (isRunning ? 1.4f : 1.0f);
                    float forwardLean = isRunning ? 10.0f : 2.5f;
                    float hipRoll = Mathf.Cos(_stridePhase) * 2.2f;
                    _torsoTransform.localPosition = _baseTorsoPos + new Vector3(0f, -bob, 0f);
                    _torsoTransform.localRotation = Quaternion.Euler(forwardLean, hipRoll, 0f);
                }
            }
            else
            {
                float breath = Mathf.Sin(Time.time * 2.0f + _personaSeed);
                bool speakingHere = IsThisNpcSpeakingOrArticulating();
                float speechAmp = speakingHere ? Mathf.Max(NPCTextToSpeechService.CurrentSpeechAmplitude, 0.35f) : 0f;
                NPCEmotion curEm = CurrentEmotion;

                if (_torsoTransform != null)
                {
                    float t5 = ExpDamp(5.0f);
                    float swayX = Mathf.Sin(Time.time * (speakingHere ? 1.15f : 0.62f) + _personaSeed) * (speakingHere ? 0.012f : 0.005f);
                    float leanPitch = 0f;
                    float turnYaw = Mathf.Sin(Time.time * 0.85f + _personaSeed) * (speakingHere ? (2.8f + speechAmp * 3.5f) : 1.0f);
                    float rollZ = Mathf.Cos(Time.time * 0.72f + _personaSeed) * (speakingHere ? 1.6f : 0.6f);
                    if (speakingHere)
                    {
                        switch (curEm)
                        {
                            case NPCEmotion.Angry:      leanPitch = 5.5f + speechAmp * 2.5f; break;
                            case NPCEmotion.Suspicious: leanPitch = 3.2f; turnYaw += 4.0f; break;
                            case NPCEmotion.Sad:        leanPitch = 3.8f; rollZ += 1.4f; break;
                            case NPCEmotion.Nervous:    leanPitch = 2.6f; swayX *= 1.6f; break;
                            case NPCEmotion.Surprised:  leanPitch = -4.2f; break;
                            case NPCEmotion.Happy:
                            case NPCEmotion.WarmSmile:  leanPitch = -1.4f; break;
                        }
                    }
                    _torsoTransform.localPosition = Vector3.Lerp(_torsoTransform.localPosition, _baseTorsoPos + new Vector3(swayX, breath * 0.009f + (speakingHere ? speechAmp * 0.004f : 0f), 0f), t5);
                    _torsoTransform.localRotation = Quaternion.Slerp(_torsoTransform.localRotation, _baseTorsoRot * Quaternion.Euler(leanPitch, turnYaw, rollZ), t5);
                }
                float t6 = ExpDamp(6.0f);
                if (_leftHipPivot != null) _leftHipPivot.localRotation = Quaternion.Slerp(_leftHipPivot.localRotation, Quaternion.identity, t6);
                if (_rightHipPivot != null) _rightHipPivot.localRotation = Quaternion.Slerp(_rightHipPivot.localRotation, Quaternion.identity, t6);

                // Emotion-driven expressive conversational arm & hand gestures synchronized to speech rhythm
                Quaternion leftArmTarget;
                Quaternion rightArmTarget;
                if (speakingHere)
                {
                    float gSpeed = (curEm == NPCEmotion.Angry || curEm == NPCEmotion.Happy) ? 4.4f : (curEm == NPCEmotion.Sad ? 2.1f : 3.2f);
                    float emMult = curEm == NPCEmotion.Angry ? 1.45f
                                 : curEm == NPCEmotion.Surprised ? 1.35f
                                 : curEm == NPCEmotion.Happy ? 1.25f
                                 : curEm == NPCEmotion.Sad ? 0.55f
                                 : curEm == NPCEmotion.Nervous ? 0.75f : 1.0f;

                    float g1 = Mathf.Sin(Time.time * gSpeed + _personaSeed) * (8f + speechAmp * 18f) * emMult;
                    float g2 = Mathf.Cos(Time.time * (gSpeed * 0.78f) + _personaSeed * 1.7f) * (7f + speechAmp * 16f) * emMult;

                    float baseLift = curEm == NPCEmotion.Surprised ? -26f : (curEm == NPCEmotion.Angry ? -20f : (curEm == NPCEmotion.Nervous ? -18f : -14f));
                    float spread = curEm == NPCEmotion.Nervous ? 2.5f : (curEm == NPCEmotion.WarmSmile || curEm == NPCEmotion.Happy ? -7.5f : -4.5f);
                    leftArmTarget = Quaternion.Euler(baseLift - g1, 0f, spread - speechAmp * 5f * emMult);
                    rightArmTarget = Quaternion.Euler(baseLift - g2, 0f, -spread + speechAmp * 5f * emMult);
                }
                else
                {
                    float idleArm = Mathf.Sin(Time.time * 1.1f + _personaSeed) * 2.2f;
                    leftArmTarget = Quaternion.Euler(idleArm, 0f, -1.5f);
                    rightArmTarget = Quaternion.Euler(-idleArm, 0f, 1.5f);
                }

                if (_leftShoulderPivot != null) _leftShoulderPivot.localRotation = Quaternion.Slerp(_leftShoulderPivot.localRotation, leftArmTarget, t6);
                if (_rightShoulderPivot != null) _rightShoulderPivot.localRotation = Quaternion.Slerp(_rightShoulderPivot.localRotation, rightArmTarget, t6);
            }
        }

        private void UpdateHeadLookAt()
        {
            if (!enableHeadLookAt || _headTransform == null)
            {
                IsLookingAtPlayer = false;
                return;
            }

            if (_attentionTimer > 0f)
            {
                IsLookingAtPlayer = false;
                _attentionTimer = Mathf.Max(0f, _attentionTimer - Time.deltaTime);
                Vector3 toEvent = _attentionWorldPoint - _headTransform.position;
                if (toEvent.sqrMagnitude > 0.04f)
                {
                    Quaternion eventLocalRot = ComputeHeadLookLocalRotation(toEvent, 0f, 0f);
                    _headTransform.localRotation = Quaternion.Slerp(_headTransform.localRotation, eventLocalRot, ExpDamp(5.5f));
                    return;
                }
            }

            EnsurePlayerRef();
            if (_playerTransform == null)
            {
                IsLookingAtPlayer = false;
                return;
            }

            bool isDialogueActive = UIManager.Instance != null && UIManager.Instance.CurrentState == UIState.NPCDialogueModal
                && UIManager.Instance.CurrentInteractingNpc == _controller;
            Vector3 playerEyePos = GetPlayerEyePosition();
            Vector3 toPlayer = playerEyePos - _headTransform.position;
            if (!isDialogueActive && (Mathf.Abs(toPlayer.y) > 2.8f || toPlayer.sqrMagnitude > lookAtDistance * lookAtDistance * 2.25f))
            {
                IsLookingAtPlayer = false;
                EaseBackToIdleHeadAndTorso();
                return;
            }
            float distToPlayer = toPlayer.magnitude;
            float horizDist = new Vector2(toPlayer.x, toPlayer.z).magnitude;

            // Smoothly turn body toward player when they walk close to a stationary NPC
            if (!isDialogueActive && _smoothedSpeed < 0.15f && horizDist <= proximityBodyTurnDistance && horizDist > 0.35f)
            {
                Vector3 flatToPlayer = new Vector3(toPlayer.x, 0f, toPlayer.z);
                if (flatToPlayer.sqrMagnitude > 0.001f)
                {
                    Quaternion targetBodyRot = Quaternion.LookRotation(flatToPlayer.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetBodyRot, ExpDamp(3.2f));
                }
            }

            if (distToPlayer <= lookAtDistance)
            {
                Vector3 localDir = transform.InverseTransformDirection(toPlayer);
                Vector3 flatLocal = new Vector3(localDir.x, 0f, localDir.z);
                float angle = flatLocal.sqrMagnitude > 0.0001f ? Vector3.Angle(Vector3.forward, flatLocal.normalized) : 0f;
                if (angle <= maxLookAtAngle || isDialogueActive)
                {
                    IsLookingAtPlayer = true;
                    float nod = 0f;
                    float tilt = 0f;
                    if (isDialogueActive && distToPlayer < 4.5f)
                    {
                        bool isActiveSpeaker = IsThisNpcSpeakingOrArticulating();
                        float amp = isActiveSpeaker ? Mathf.Max(NPCTextToSpeechService.CurrentSpeechAmplitude, 0.30f) : 0f;
                        float nodAmp = isActiveSpeaker ? (1.4f + amp * 3.6f) : 0.9f;
                        nod = Mathf.Sin(Time.time * 3.2f + _personaSeed) * nodAmp;
                        tilt = Mathf.Sin(Time.time * 1.4f + _personaSeed) * (isActiveSpeaker ? (1.4f + amp * 2.2f) : 0.9f);

                        NPCEmotion em = CurrentEmotion;
                        if (em == NPCEmotion.Sad) nod += 5.0f;
                        else if (em == NPCEmotion.Angry) nod -= 3.0f;
                        else if (em == NPCEmotion.Suspicious) tilt += 4.5f;
                        else if (em == NPCEmotion.Surprised) nod -= 3.5f;
                    }

                    // Gentle upper-torso anticipation turn (up to +-14 deg) toward the player
                    if (_torsoTransform != null)
                    {
                        float yawDeg = Mathf.Atan2(localDir.x, Mathf.Max(0.01f, localDir.z)) * Mathf.Rad2Deg;
                        float torsoYaw = Mathf.Clamp(yawDeg * 0.25f, -14f, 14f);
                        Quaternion torsoTarget = _baseTorsoRot * Quaternion.Euler(0f, torsoYaw, 0f);
                        _torsoTransform.localRotation = Quaternion.Slerp(_torsoTransform.localRotation, torsoTarget, ExpDamp(3.5f));
                    }

                    Quaternion targetRot = ComputeHeadLookLocalRotation(toPlayer, nod, tilt);
                    _headTransform.localRotation = Quaternion.Slerp(_headTransform.localRotation, targetRot, ExpDamp(5.2f));
                    return;
                }
            }

            IsLookingAtPlayer = false;
            EaseBackToIdleHeadAndTorso();
        }

        private Quaternion ComputeHeadLookLocalRotation(Vector3 worldToTarget, float extraPitchDeg, float extraRollDeg)
        {
            Vector3 localDir = transform.InverseTransformDirection(worldToTarget.normalized);
            float yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.05f, localDir.z)) * Mathf.Rad2Deg, -72f, 72f);
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg, -22f, 24f);
            pitch = Mathf.Clamp(pitch + extraPitchDeg, -30f, 30f);

            Quaternion deltaWorld = Quaternion.AngleAxis(yaw, transform.up)
                                  * Quaternion.AngleAxis(pitch, transform.right)
                                  * Quaternion.AngleAxis(extraRollDeg, transform.forward);

            if (_headTransform.parent != null)
            {
                Quaternion deltaParent = Quaternion.Inverse(_headTransform.parent.rotation)
                                       * deltaWorld
                                       * _headTransform.parent.rotation;
                return deltaParent * _baseHeadRot;
            }
            return deltaWorld * _baseHeadRot;
        }

        private void EaseBackToIdleHeadAndTorso()
        {
            float idleYaw = Mathf.Sin(Time.time * 0.55f + _personaSeed) * 4.5f;
            float idlePitch = Mathf.Sin(Time.time * 0.37f + _personaSeed * 2f) * 1.8f;
            Quaternion idleRot = _baseHeadRot * Quaternion.Euler(idlePitch, idleYaw, 0f);
            _headTransform.localRotation = Quaternion.Slerp(_headTransform.localRotation, idleRot, ExpDamp(2.8f));
            if (_torsoTransform != null)
            {
                _torsoTransform.localRotation = Quaternion.Slerp(_torsoTransform.localRotation, _baseTorsoRot, ExpDamp(2.8f));
            }
        }

        private void UpdateFacialAnimation()
        {
            float dt = Time.deltaTime;
            bool inDialogue = UIManager.Instance != null && UIManager.Instance.CurrentState == UIState.NPCDialogueModal
                && UIManager.Instance.CurrentInteractingNpc == _controller;
            if (_faceMesh != null && _faceMesh.updateWhenOffscreen != inDialogue)
            {
                _faceMesh.updateWhenOffscreen = inDialogue;
            }

            if (!inDialogue)
            {
                EnsurePlayerRef();
                if (_playerTransform != null)
                {
                    Vector3 diff = _playerTransform.position - transform.position;
                    if (Mathf.Abs(diff.y) > 3.5f || diff.sqrMagnitude > 144f)
                    {
                        return;
                    }
                }
            }

            bool hasLids = _eyelidUpperL != null || _eyelidUpperR != null;
            bool hasEyes = _eyeL != null || _eyeR != null;

            if (_emotionHoldTimer > 0f)
                _emotionHoldTimer = Mathf.Max(0f, _emotionHoldTimer - dt);
            if (_textSpeechFallbackTimer > 0f)
                _textSpeechFallbackTimer = Mathf.Max(0f, _textSpeechFallbackTimer - dt);

            NPCEmotion curEmotion = CurrentEmotion;
            float curIntensity = _emotionHoldTimer > 0f ? _activeEmotionIntensity : _baseEmotionIntensity;

            // 1. Natural Randomized Blinking + Emotional Eyelid Aperture
            if (hasLids)
            {
                float lidClose = 0f;
                if (_blinkTimer >= 0f)
                {
                    _blinkTimer += dt;
                    if (_blinkTimer < 0.06f) lidClose = _blinkTimer / 0.06f;
                    else if (_blinkTimer < 0.09f) lidClose = 1f;
                    else if (_blinkTimer < 0.20f) lidClose = 1f - (_blinkTimer - 0.09f) / 0.11f;
                    else
                    {
                        _blinkTimer = -1f;
                        if (_pendingDoubleBlink)
                        {
                            _pendingDoubleBlink = false;
                            _blinkCountdown = 0.14f;
                        }
                        else
                        {
                            _blinkCountdown = Random.Range(2.4f, 5.2f);
                        }
                    }
                }
                else
                {
                    _blinkCountdown -= dt;
                    if (_blinkCountdown <= 0f)
                    {
                        _blinkTimer = 0f;
                        _pendingDoubleBlink = Random.value < 0.18f;
                    }
                }

                float emotionLidOffsetDeg = 0f;
                switch (curEmotion)
                {
                    case NPCEmotion.Surprised: emotionLidOffsetDeg = -11f * curIntensity; break;
                    case NPCEmotion.Suspicious: emotionLidOffsetDeg = 9f * curIntensity; break;
                    case NPCEmotion.Angry: emotionLidOffsetDeg = 7f * curIntensity; break;
                    case NPCEmotion.Sad: emotionLidOffsetDeg = 5f * curIntensity; break;
                    case NPCEmotion.WarmSmile:
                    case NPCEmotion.Happy: emotionLidOffsetDeg = 3.5f * curIntensity; break;
                }

                float smoothClose = lidClose * lidClose * (3f - 2f * lidClose);
                float blinkAngleDeg = Mathf.Clamp(emotionLidOffsetDeg + smoothClose * 38.0f, -13f, 40f);
                if (_eyelidUpperL != null) _eyelidUpperL.localRotation = _baseLidLRot * Quaternion.Euler(blinkAngleDeg, 0f, 0f);
                if (_eyelidUpperR != null) _eyelidUpperR.localRotation = _baseLidRRot * Quaternion.Euler(blinkAngleDeg, 0f, 0f);
            }

            // 2. Subtle Eye Tracking + Micro-Saccades
            if (hasEyes)
            {
                _saccadeTimer -= dt;
                if (_saccadeTimer <= 0f)
                {
                    _saccadeTimer = Random.Range(0.9f, 2.4f);
                    float nervousBoost = curEmotion == NPCEmotion.Nervous ? 1.8f : 1.0f;
                    _saccadeOffset = new Vector2(Random.Range(-2.2f, 2.2f) * nervousBoost, Random.Range(-1.4f, 1.4f) * nervousBoost);
                }

                float targetYaw = _saccadeOffset.x;
                float targetPitch = _saccadeOffset.y;

                EnsurePlayerRef();
                if (_playerTransform != null && _headTransform != null)
                {
                    Vector3 toPlayer = GetPlayerEyePosition() - _headTransform.position;
                    if (toPlayer.magnitude < 7.5f)
                    {
                        Vector3 headLocal = _headTransform.InverseTransformDirection(toPlayer.normalized);
                        float rawYaw = Mathf.Atan2(headLocal.x, Mathf.Max(0.01f, headLocal.z)) * Mathf.Rad2Deg;
                        float rawPitch = -Mathf.Asin(Mathf.Clamp(headLocal.y, -1f, 1f)) * Mathf.Rad2Deg;
                        targetYaw = Mathf.Clamp(rawYaw + _saccadeOffset.x * 0.4f, -maxEyeYaw, maxEyeYaw);
                        targetPitch = Mathf.Clamp(rawPitch + _saccadeOffset.y * 0.4f, -maxEyePitch, maxEyePitch);
                    }
                }

                float eyeT = ExpDamp(10.0f);
                if (_eyeL != null)
                    _eyeL.localRotation = Quaternion.Slerp(_eyeL.localRotation, _baseEyeLRot * Quaternion.Euler(targetPitch, targetYaw, 0f), eyeT);
                if (_eyeR != null)
                    _eyeR.localRotation = Quaternion.Slerp(_eyeR.localRotation, _baseEyeRRot * Quaternion.Euler(targetPitch, targetYaw, 0f), eyeT);
            }

            // 3. Real Multi-Viseme Lip-Sync + Expressive BlendShapes + Eyebrow Posture
            bool ttsSpeaking = IsThisNpcSpeaking();
            bool isSpeaking = ttsSpeaking || (inDialogue && _textSpeechFallbackTimer > 0f && _visemeQueue.Count > 0);
            float voiceAmp = ttsSpeaking ? NPCTextToSpeechService.CurrentSpeechAmplitude : (isSpeaking ? 0.55f : 0f);

            float tOpenAA = 0f, tWideEE = 0f, tRoundOO = 0f, tClosedMBP = 0f;
            if (isSpeaking)
            {
                _talkPhase += dt * (10.5f + voiceAmp * 8.5f);

                // Advance text-driven phoneme viseme timeline
                if (_visemeQueue.Count > 0)
                {
                    // Speed scales gently with TTS speaking state; loop softly if audio outlasts text estimate
                    float speedMult = ttsSpeaking ? 1.0f : 1.05f;
                    _visemeElapsed += dt * speedMult;
                    while (_visemeIndex < _visemeQueue.Count && _visemeElapsed >= _visemeQueue[_visemeIndex].Duration)
                    {
                        _visemeElapsed -= _visemeQueue[_visemeIndex].Duration;
                        _visemeIndex++;
                    }
                    if (_visemeIndex >= _visemeQueue.Count)
                    {
                        if (ttsSpeaking)
                        {
                            // Keep subtle syllable cadence if audio clip runs slightly longer than text estimate
                            _visemeIndex = 0;
                        }
                        else
                        {
                            _textSpeechFallbackTimer = 0f;
                        }
                    }
                }

                // Drive co-articulated target viseme blend weights (0..100) modulated by real audio RMS!
                float ampGain = ttsSpeaking ? Mathf.Clamp(0.45f + voiceAmp * 1.48f, 0.20f, 1.15f) : 0.88f;
                if (_visemeIndex < _visemeQueue.Count)
                {
                    var step = _visemeQueue[_visemeIndex];
                    float u = step.Duration > 0.001f ? Mathf.Clamp01(_visemeElapsed / step.Duration) : 0.5f;
                    float env = Mathf.Sin(u * Mathf.PI);
                    float w = step.Strength * (0.38f + 0.62f * env) * ampGain * 100f;
                    AccumulateVisemeTarget(step.Kind, w, ref tOpenAA, ref tWideEE, ref tRoundOO, ref tClosedMBP);

                    // Subtle co-articulation blend with the upcoming phoneme for lifelike fluid speech transitions
                    if (u > 0.55f && _visemeIndex + 1 < _visemeQueue.Count)
                    {
                        var nextStep = _visemeQueue[_visemeIndex + 1];
                        float nextBlend = ((u - 0.55f) / 0.45f) * 0.42f;
                        float nw = nextStep.Strength * nextBlend * ampGain * 100f;
                        AccumulateVisemeTarget(nextStep.Kind, nw, ref tOpenAA, ref tWideEE, ref tRoundOO, ref tClosedMBP);
                    }
                }
                else
                {
                    // Pure audio-RMS syllable fallback
                    float osc = 0.5f + 0.5f * Mathf.Sin(_talkPhase);
                    tOpenAA = Mathf.Clamp(voiceAmp * 115f * osc, 0f, 88f);
                    tWideEE = Mathf.Clamp(voiceAmp * 65f * (1f - osc), 0f, 55f);
                }
            }

            // Target Emotion BlendShape Weights (0..100), softened slightly on mouth while actively articulating
            float mouthExprScale = isSpeaking ? 0.58f : 1.0f;
            float tSmile = 0f, tSad = 0f, tAngry = 0f, tSurprised = 0f, tSuspicious = 0f;
            float browLiftL = 0f, browLiftR = 0f;
            float browRollL = 0f, browRollR = 0f;

            switch (curEmotion)
            {
                case NPCEmotion.WarmSmile:
                    tSmile = 62f * curIntensity * mouthExprScale;
                    browLiftL = browLiftR = 0.0016f * curIntensity;
                    break;
                case NPCEmotion.Happy:
                    tSmile = 95f * curIntensity * mouthExprScale;
                    browLiftL = browLiftR = 0.0028f * curIntensity;
                    break;
                case NPCEmotion.Sad:
                    tSad = 92f * curIntensity * mouthExprScale;
                    browLiftL = browLiftR = 0.0012f * curIntensity;
                    browRollL = -10.5f * curIntensity;
                    browRollR = 10.5f * curIntensity;
                    break;
                case NPCEmotion.Angry:
                    tAngry = 95f * curIntensity * mouthExprScale;
                    browLiftL = browLiftR = -0.0028f * curIntensity;
                    browRollL = 12.0f * curIntensity;
                    browRollR = -12.0f * curIntensity;
                    break;
                case NPCEmotion.Surprised:
                    tSurprised = 92f * curIntensity * mouthExprScale;
                    browLiftL = browLiftR = 0.0045f * curIntensity;
                    break;
                case NPCEmotion.Suspicious:
                    tSuspicious = 88f * curIntensity * mouthExprScale;
                    browLiftL = 0.0032f * curIntensity;
                    browLiftR = -0.0022f * curIntensity;
                    browRollL = -4.0f * curIntensity;
                    browRollR = -9.5f * curIntensity;
                    break;
                case NPCEmotion.Nervous:
                    tSad = 46f * curIntensity * mouthExprScale;
                    tSurprised = 34f * curIntensity * mouthExprScale;
                    browLiftL = browLiftR = 0.0024f * curIntensity;
                    browRollL = -8.0f * curIntensity;
                    browRollR = 8.0f * curIntensity;
                    break;
            }

            // Smoothly damp BlendShapes (fast crisp 24/s for lip-sync, natural 7/s for emotions!)
            float lipT = ExpDamp(24.0f);
            float exprT = ExpDamp(7.0f);
            _wOpenAA = Mathf.Lerp(_wOpenAA, tOpenAA, lipT);
            _wWideEE = Mathf.Lerp(_wWideEE, tWideEE, lipT);
            _wRoundOO = Mathf.Lerp(_wRoundOO, tRoundOO, lipT);
            _wClosedMBP = Mathf.Lerp(_wClosedMBP, tClosedMBP, lipT);

            _wSmile = Mathf.Lerp(_wSmile, tSmile, exprT);
            _wSad = Mathf.Lerp(_wSad, tSad, exprT);
            _wAngry = Mathf.Lerp(_wAngry, tAngry, exprT);
            _wSurprised = Mathf.Lerp(_wSurprised, tSurprised, exprT);
            _wSuspicious = Mathf.Lerp(_wSuspicious, tSuspicious, exprT);

            if (_faceMesh != null)
            {
                if (_bsOpenAA >= 0) _faceMesh.SetBlendShapeWeight(_bsOpenAA, _wOpenAA);
                if (_bsWideEE >= 0) _faceMesh.SetBlendShapeWeight(_bsWideEE, _wWideEE);
                if (_bsRoundOO >= 0) _faceMesh.SetBlendShapeWeight(_bsRoundOO, _wRoundOO);
                if (_bsClosedMBP >= 0) _faceMesh.SetBlendShapeWeight(_bsClosedMBP, _wClosedMBP);
                if (_bsSmile >= 0) _faceMesh.SetBlendShapeWeight(_bsSmile, _wSmile);
                if (_bsSad >= 0) _faceMesh.SetBlendShapeWeight(_bsSad, _wSad);
                if (_bsAngry >= 0) _faceMesh.SetBlendShapeWeight(_bsAngry, _wAngry);
                if (_bsSurprised >= 0) _faceMesh.SetBlendShapeWeight(_bsSurprised, _wSurprised);
                if (_bsSuspicious >= 0) _faceMesh.SetBlendShapeWeight(_bsSuspicious, _wSuspicious);
            }

            // Speech emphasis micro-bounce on eyebrows & mustache
            float speechBrowBounce = isSpeaking
                ? (0.0010f + voiceAmp * 0.0028f + Mathf.Sin(_talkPhase * 0.35f) * 0.0008f)
                : Mathf.Sin(Time.time * 0.8f + _personaSeed) * 0.0004f;

            float browDamp = ExpDamp(10f);
            if (_eyebrowL != null)
            {
                _eyebrowL.localPosition = Vector3.Lerp(_eyebrowL.localPosition, _baseBrowLPos + new Vector3(0f, browLiftL + speechBrowBounce, 0f), browDamp);
                _eyebrowL.localRotation = Quaternion.Slerp(_eyebrowL.localRotation, _baseBrowLRot * Quaternion.Euler(0f, 0f, browRollL), browDamp);
            }
            if (_eyebrowR != null)
            {
                _eyebrowR.localPosition = Vector3.Lerp(_eyebrowR.localPosition, _baseBrowRPos + new Vector3(0f, browLiftR + speechBrowBounce, 0f), browDamp);
                _eyebrowR.localRotation = Quaternion.Slerp(_eyebrowR.localRotation, _baseBrowRRot * Quaternion.Euler(0f, 0f, browRollR), browDamp);
            }

            if (_mustache != null)
            {
                float jawBounce = (_wOpenAA / 100f) * 0.0016f - (_wRoundOO / 100f) * 0.0009f
                                + (_wSmile / 100f) * 0.0020f - (_wSad / 100f) * 0.0012f;
                float forwardPull = -(_wRoundOO / 100f) * 0.0028f + (_wSmile / 100f) * 0.0014f;
                _mustache.localPosition = Vector3.Lerp(_mustache.localPosition, _baseMustachePos + new Vector3(0f, jawBounce, -forwardPull), ExpDamp(20f));
            }
        }

        private static void AccumulateVisemeTarget(VisemeKind kind, float weight, ref float tAA, ref float tEE, ref float tOO, ref float tMBP)
        {
            switch (kind)
            {
                case VisemeKind.OpenAA:    tAA  = Mathf.Clamp(tAA + weight, 0f, 95f); break;
                case VisemeKind.WideEE:    tEE  = Mathf.Clamp(tEE + weight, 0f, 88f); break;
                case VisemeKind.RoundOO:   tOO  = Mathf.Clamp(tOO + weight, 0f, 90f); break;
                case VisemeKind.ClosedMBP: tMBP = Mathf.Clamp(tMBP + weight, 0f, 92f); break;
            }
        }

        private bool IsThisNpcSpeaking()
        {
            if (!NPCTextToSpeechService.IsSpeaking) return false;
            string activeId = NPCTextToSpeechService.ActiveSpeakerNpcId;
            if (string.IsNullOrEmpty(activeId) || _controller == null) return false;
            return string.Equals(_controller.CharacterId, activeId, System.StringComparison.OrdinalIgnoreCase);
        }

        private bool IsThisNpcSpeakingOrArticulating()
        {
            return IsThisNpcSpeaking() || (_textSpeechFallbackTimer > 0f && _visemeQueue.Count > 0);
        }

        private Vector3 GetPlayerEyePosition()
        {
            if (_playerTransform == null) return transform.position + transform.forward * 2f + Vector3.up * 1.6f;
            if (_playerRefIsCamera || (_playerRootTransform != null && _playerTransform != _playerRootTransform))
                return _playerTransform.position;
            return _playerTransform.position + Vector3.up * 1.65f;
        }

        private void EnsurePlayerRef()
        {
            if (_playerTransform != null) return;
            if (_playerLookupTimer > 0f)
            {
                _playerLookupTimer -= Time.unscaledDeltaTime;
                return;
            }
            _playerLookupTimer = 0.5f;
            GameObject playerGo = null;
            try
            {
                playerGo = GameObject.FindGameObjectWithTag("Player");
            }
            catch { }
            if (playerGo == null)
            {
                var pc = FindAnyObjectByType<TomorrowsCrime.Player.PlayerController>();
                if (pc != null) playerGo = pc.gameObject;
            }
            if (playerGo != null)
            {
                _playerRootTransform = playerGo.transform;
                var cam = playerGo.GetComponentInChildren<Camera>();
                _playerRefIsCamera = cam != null;
                _playerTransform = cam != null ? cam.transform : playerGo.transform;
            }
        }
    }
}
