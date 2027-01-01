using UnityEngine;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Procedural.Mystery;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.Player
{
    /// <summary>
    /// Plays a dramatic 11.0-second crime-scene camera sweep over the victim's body
    /// at the beginning of each round, presenting the case title, victim identity,
    /// and preexisting scene briefing before handing control to the player.
    /// Can be skipped at any moment with Space, Escape, or Left Mouse Click.
    /// </summary>
    public class CrimeSceneCinematicIntro : MonoBehaviour
    {
        private const float CinematicDuration = 11.0f;

        private bool _isPlaying = false;
        private float _elapsed = 0f;
        private Vector3 _bodyPosition;
        private MysteryGroundTruth _groundTruth;
        private PlayerController _playerController;
        private Camera _cinematicCamera;
        private bool _previousClockPauseState = false;
        private Camera _disabledPlayerCamera;
        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _skipStyle;

        public static bool IsAnyPlaying { get; private set; }
        public bool IsPlaying => _isPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsAnyPlaying = false;
        }

        public void PlayIntro(MysteryGroundTruth truth, Vector3 bodyPosition, PlayerController playerController)
        {
            StopIntro(restoreState: false);

            _groundTruth = truth;
            _bodyPosition = bodyPosition;
            _playerController = playerController;
            _elapsed = 0f;
            _isPlaying = true;
            IsAnyPlaying = true;

            if (_playerController != null)
            {
                _playerController.SetInputBlocked(true);
                SetPlayerViewmodelVisible(false);
                _disabledPlayerCamera = _playerController.GetComponentInChildren<Camera>();
            }
            if (_disabledPlayerCamera == null)
            {
                _disabledPlayerCamera = Camera.main;
            }
            if (_disabledPlayerCamera != null && _disabledPlayerCamera.enabled)
            {
                _disabledPlayerCamera.enabled = false;
            }
            else
            {
                _disabledPlayerCamera = null;
            }

            if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
            {
                _previousClockPauseState = SimulationManager.Instance.Clock.IsPaused;
                SimulationManager.Instance.Clock.SetPaused(true);
            }

            // Create temporary elevated cinematic camera with full URP Post-Processing enabled
            var camGo = new GameObject("CrimeScene_CinematicCamera");
            _cinematicCamera = camGo.AddComponent<Camera>();
            _cinematicCamera.depth = 50f;
            _cinematicCamera.fieldOfView = 56f;
            _cinematicCamera.nearClipPlane = 0.08f;
            TomorrowsCrime.World.AtmosphericVFX.EnsureCameraPostProcessing(_cinematicCamera);

            UpdateCameraPose(0f);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / CinematicDuration);

            UpdateCameraPose(t);

            bool skipPressed = _elapsed >= 0.35f &&
                               (Input.GetKeyDown(KeyCode.Space) ||
                                Input.GetKeyDown(KeyCode.Escape) ||
                                Input.GetMouseButtonDown(0));

            if (t >= 1f || skipPressed)
            {
                StopIntro(restoreState: true);
            }
        }

        private void UpdateCameraPose(float t)
        {
            if (_cinematicCamera == null) return;

            Vector3 lookTarget = _bodyPosition + new Vector3(0f, 0.28f, 0f);
            Vector3 desiredCamPos;
            float fov;

            if (t < 0.42f)
            {
                // Shot 1: Establishing high crane sweep across the crime scene perimeter
                float s = t / 0.42f;
                float smooth = s * s * (3f - 2f * s);
                float angle = Mathf.Lerp(-68f, -15f, smooth) * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(2.45f, 1.95f, smooth);
                float height = Mathf.Lerp(2.35f, 1.80f, smooth);
                desiredCamPos = _bodyPosition + new Vector3(Mathf.Sin(angle) * radius, height, -Mathf.Cos(angle) * radius * 0.85f);
                fov = Mathf.Lerp(58f, 52f, smooth);
            }
            else if (t < 0.78f)
            {
                // Shot 2: Intimate low forensic orbit passing beside the body & markers
                float s = (t - 0.42f) / 0.36f;
                float smooth = s * s * (3f - 2f * s);
                float angle = Mathf.Lerp(25f, 88f, smooth) * Mathf.Deg2Rad;
                float radius = Mathf.Lerp(1.55f, 1.32f, smooth);
                float height = Mathf.Lerp(0.95f, 1.25f, smooth);
                desiredCamPos = _bodyPosition + new Vector3(Mathf.Sin(angle) * radius, height, -Mathf.Cos(angle) * radius * 0.82f);
                fov = Mathf.Lerp(45f, 48f, smooth);
            }
            else
            {
                // Shot 3: Hero pull-back toward the detective's standing perspective
                float s = (t - 0.78f) / 0.22f;
                float smooth = s * s * (3f - 2f * s);
                Vector3 startPos = _bodyPosition + new Vector3(1.15f, 1.35f, -1.25f);
                Vector3 endPos = _playerController != null
                    ? _playerController.transform.position + Vector3.up * 1.62f
                    : _bodyPosition + new Vector3(0.65f, 1.68f, -1.40f);
                desiredCamPos = Vector3.Lerp(startPos, endPos, smooth);
                fov = Mathf.Lerp(50f, 60f, smooth);
            }

            // Prevent camera from clipping into doors or walls (ignore player, victim & NPC colliders)
            var hits = Physics.RaycastAll(lookTarget, (desiredCamPos - lookTarget).normalized, Vector3.Distance(lookTarget, desiredCamPos), ~0, QueryTriggerInteraction.Ignore);
            float nearestDist = float.MaxValue;
            Vector3 nearestPoint = Vector3.zero;
            bool foundObstacle = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                Transform tr = h.collider.transform;
                if (_playerController != null && (tr == _playerController.transform || tr.IsChildOf(_playerController.transform))) continue;
                if (tr.GetComponentInParent<TomorrowsCrime.NPC.NPCController>() != null) continue;
                if (tr.name.IndexOf("Victim", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (tr.parent != null && tr.parent.name.IndexOf("Victim", System.StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearestPoint = h.point;
                    foundObstacle = true;
                }
            }
            if (foundObstacle)
            {
                Vector3 dirToLook = (lookTarget - nearestPoint).normalized;
                desiredCamPos = nearestPoint + dirToLook * 0.28f;
            }

            _cinematicCamera.transform.position = desiredCamPos;
            _cinematicCamera.transform.LookAt(lookTarget);
            _cinematicCamera.fieldOfView = fov;
        }

        private void SetPlayerViewmodelVisible(bool visible)
        {
            if (_playerController == null) return;
            var vm = _playerController.GetComponent<PlayerViewmodelAnimator>();
            if (vm == null) return;
            foreach (var r in vm.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = visible;
            }
        }

        public void StopIntro(bool restoreState = true)
        {
            if (_cinematicCamera != null)
            {
                Destroy(_cinematicCamera.gameObject);
                _cinematicCamera = null;
            }

            if (_disabledPlayerCamera != null)
            {
                _disabledPlayerCamera.enabled = true;
                _disabledPlayerCamera = null;
            }

            if (!_isPlaying) return;
            _isPlaying = false;
            IsAnyPlaying = false;

            if (restoreState && !TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro)
            {
                bool inGameplay = UIManager.Instance == null || UIManager.Instance.CurrentState == UIState.InGameHUD;
                if (_playerController != null)
                {
                    SetPlayerViewmodelVisible(true);
                    _playerController.SetInputBlocked(!inGameplay);
                }

                if (inGameplay)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
                    {
                        SimulationManager.Instance.Clock.SetPaused(false);
                    }
                }
                else if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
                {
                    SimulationManager.Instance.Clock.SetPaused(_previousClockPauseState);
                }

                UIManager.Instance?.ShowToast(
                    LocalizationManager.Pick("CRIME SCENE SECURED", "صحنه جرم ایمن‌سازی شد"),
                    LocalizationManager.Pick(
                        "Examine the body, question the officers on scene, and solve the case within 20 minutes.",
                        "جسد را بررسی کنید، از مأموران بازجویی کنید و ظرف ۲۰ دقیقه پرونده را حل نمایید."),
                    UITheme.BrassHighlight
                );
            }
        }

        private void OnGUI()
        {
            if (!_isPlaying) return;

            float t = Mathf.Clamp01(_elapsed / CinematicDuration);
            float fadeIn = Mathf.Clamp01(_elapsed / 0.7f);
            float fadeOut = Mathf.Clamp01((1f - t) / 0.14f);
            float alpha = fadeIn * fadeOut;

            float barH = Mathf.Lerp(0f, 72f, Mathf.Clamp01(fadeIn * 1.4f)) * Mathf.Clamp01((1f - t) / 0.10f);
            UITheme.DrawSolidRect(new Rect(0, 0, Screen.width, barH), new Color(0.02f, 0.03f, 0.05f, 0.96f));
            UITheme.DrawSolidRect(new Rect(0, Screen.height - barH, Screen.width, barH), new Color(0.02f, 0.03f, 0.05f, 0.96f));

            // Fine antique brass cinema borders
            Color brassLine = new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.55f * alpha);
            UITheme.DrawSolidRect(new Rect(0, barH - 1.5f, Screen.width, 1.5f), brassLine);
            UITheme.DrawSolidRect(new Rect(0, Screen.height - barH, Screen.width, 1.5f), brassLine);

            bool isFa = LocalizationManager.IsPersian;
            string title = _groundTruth != null
                ? (isFa ? UITheme.Shape(LocalizationManager.TranslateDynamicTerms(_groundTruth.CaseTitle)) : _groundTruth.CaseTitle.ToUpper())
                : UITheme.T("MERIDIAN HOUSE HOMICIDE", "قتل در هتل مریدین");
            string methodFa = _groundTruth != null
                ? _groundTruth.Method switch
                {
                    MurderMethod.PoisonTincture => "مسمومیت با سم",
                    MurderMethod.BluntForceCandlestick => "ضربه با شمعدان برنجی",
                    MurderMethod.BluntForceWrench => "ضربه با آچار لوله",
                    MurderMethod.SharpCleaver => "ضربه با ساطور",
                    _ => "جنایت مرموز"
                }
                : string.Empty;
            string sub = _groundTruth != null
                ? UITheme.T(
                    $"VICTIM: {_groundTruth.VictimName.ToUpper()}  ·  METHOD: {_groundTruth.Method.ToString().ToUpper()}  ·  20:00 TO SOLVE",
                    $"مقتول: {LocalizationManager.TranslateProperName(_groundTruth.VictimName)}  ·  شیوه: {methodFa}  ·  زمان حل پرونده: 20:00")
                : UITheme.T("CRIME SCENE INVESTIGATION  ·  20:00 TO SOLVE", "بررسی صحنه جرم  ·  زمان حل پرونده: 20:00");

            float panelW = Mathf.Min(720f, Screen.width - 80f);
            float panelX = (Screen.width - panelW) * 0.5f;
            float panelY = Screen.height - barH - 86f;
            UITheme.DrawSolidRect(new Rect(panelX, panelY, panelW, 70f), new Color(0.04f, 0.06f, 0.10f, 0.72f * alpha));
            UITheme.DrawSolidRect(new Rect(panelX + 40f, panelY, panelW - 80f, 1.5f), brassLine);

            _titleStyle ??= new GUIStyle(UITheme.TitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22
            };
            UITheme.EnsureFont(_titleStyle, isDisplay: true);
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.normal.textColor = new Color(UITheme.BrassHighlight.r, UITheme.BrassHighlight.g, UITheme.BrassHighlight.b, alpha);
            GUI.Label(new Rect(panelX, panelY + 8f, panelW, 32f), title, _titleStyle);

            _subStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
            UITheme.EnsureFont(_subStyle);
            _subStyle.alignment = TextAnchor.MiddleCenter;
            _subStyle.normal.textColor = new Color(UITheme.TextIvory.r, UITheme.TextIvory.g, UITheme.TextIvory.b, alpha * 0.92f);
            GUI.Label(new Rect(panelX, panelY + 40f, panelW, 22f), sub, _subStyle);

            _skipStyle ??= new GUIStyle(UITheme.BodyMutedStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
            UITheme.EnsureFont(_skipStyle);
            _skipStyle.alignment = TextAnchor.MiddleCenter;
            float pulse = 0.65f + 0.30f * Mathf.Sin(Time.unscaledTime * 3.0f);
            _skipStyle.normal.textColor = new Color(0.88f, 0.85f, 0.78f, pulse * fadeOut);
            GUI.Label(new Rect(0, Screen.height - barH + 22f, Screen.width, 24f),
                UITheme.T("PRESS [SPACE] OR CLICK TO BEGIN INVESTIGATION", "برای شروع تحقیقات [SPACE] را بزنید یا کلیک کنید"), _skipStyle);
        }

        private void OnDestroy()
        {
            if (_isPlaying)
            {
                IsAnyPlaying = false;
            }
            if (_disabledPlayerCamera != null)
            {
                _disabledPlayerCamera.enabled = true;
                _disabledPlayerCamera = null;
            }
            if (_cinematicCamera != null)
            {
                Destroy(_cinematicCamera.gameObject);
            }
        }
    }
}
