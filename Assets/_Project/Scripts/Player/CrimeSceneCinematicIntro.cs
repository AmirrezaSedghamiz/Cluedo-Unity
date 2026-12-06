using UnityEngine;
using TomorrowsCrime.Procedural.Mystery;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.Player
{
    /// <summary>
    /// Plays a dramatic 5.5-second crime-scene camera sweep over the victim's body
    /// at the beginning of each round, presenting the case title, victim identity,
    /// and preexisting scene briefing before handing control to the player.
    /// Can be skipped at any moment with Space, Escape, or Left Mouse Click.
    /// </summary>
    public class CrimeSceneCinematicIntro : MonoBehaviour
    {
        private const float CinematicDuration = 20.0f;

        private bool _isPlaying = false;
        private float _elapsed = 0f;
        private Vector3 _bodyPosition;
        private MysteryGroundTruth _groundTruth;
        private PlayerController _playerController;
        private Camera _cinematicCamera;
        private bool _previousClockPauseState = false;

        public bool IsPlaying => _isPlaying;

        public void PlayIntro(MysteryGroundTruth truth, Vector3 bodyPosition, PlayerController playerController)
        {
            StopIntro(restoreState: false);

            _groundTruth = truth;
            _bodyPosition = bodyPosition;
            _playerController = playerController;
            _elapsed = 0f;
            _isPlaying = true;

            if (_playerController != null)
            {
                _playerController.SetInputBlocked(true);
                SetPlayerViewmodelVisible(false);
            }

            if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
            {
                _previousClockPauseState = SimulationManager.Instance.Clock.IsPaused;
                SimulationManager.Instance.Clock.SetPaused(true);
            }

            // Create temporary elevated cinematic camera inside the crime scene room
            var camGo = new GameObject("CrimeScene_CinematicCamera");
            _cinematicCamera = camGo.AddComponent<Camera>();
            _cinematicCamera.depth = 50f;
            _cinematicCamera.fieldOfView = 52f;
            _cinematicCamera.nearClipPlane = 0.08f;

            UpdateCameraPose(0f);
        }

        private void Update()
        {
            if (!_isPlaying) return;

            _elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_elapsed / CinematicDuration);

            UpdateCameraPose(t);

            bool skipPressed = Input.GetKeyDown(KeyCode.Space) ||
                               Input.GetKeyDown(KeyCode.Escape) ||
                               Input.GetMouseButtonDown(0);

            if (t >= 1f || skipPressed)
            {
                StopIntro(restoreState: true);
            }
        }

        private void UpdateCameraPose(float t)
        {
            if (_cinematicCamera == null) return;

            // Smooth 20-second elevated sweep inside the clear crime-scene perimeter with wall/door collision avoidance
            float smooth = t * t * (3f - 2f * t);
            float angle = Mathf.Lerp(-55f, 55f, smooth) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(1.85f, 1.45f, smooth);
            float height = Mathf.Lerp(2.15f, 1.45f, smooth);

            Vector3 lookTarget = _bodyPosition + new Vector3(0f, 0.25f, 0f);
            Vector3 desiredCamPos = _bodyPosition + new Vector3(Mathf.Sin(angle) * radius, height, -Mathf.Cos(angle) * radius * 0.75f);

            // Prevent camera from clipping into doors, walls, or NPCs
            if (Physics.Linecast(lookTarget, desiredCamPos, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                Vector3 dirToLook = (lookTarget - hit.point).normalized;
                desiredCamPos = hit.point + dirToLook * 0.28f;
            }

            _cinematicCamera.transform.position = desiredCamPos;
            _cinematicCamera.transform.LookAt(lookTarget);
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

            if (!_isPlaying) return;
            _isPlaying = false;

            if (restoreState)
            {
                if (_playerController != null)
                {
                    SetPlayerViewmodelVisible(true);
                    _playerController.SetInputBlocked(false);
                }

                if (SimulationManager.Instance != null && SimulationManager.Instance.Clock != null)
                {
                    SimulationManager.Instance.Clock.SetPaused(_previousClockPauseState);
                }

                UIManager.Instance?.ShowToast(
                    "CRIME SCENE SECURED",
                    "Examine the body, question the officers on scene, and solve the case within 20 minutes.",
                    UITheme.BrassHighlight
                );
            }
        }

        private void OnGUI()
        {
            if (!_isPlaying) return;

            float barH = 64f;
            UITheme.DrawSolidRect(new Rect(0, 0, Screen.width, barH), Color.black);
            UITheme.DrawSolidRect(new Rect(0, Screen.height - barH, Screen.width, barH), Color.black);

            float fade = Mathf.Clamp01(_elapsed / 0.6f);
            string title = _groundTruth != null ? _groundTruth.CaseTitle.ToUpper() : "MERIDIAN HOUSE HOMICIDE";
            string sub = _groundTruth != null
                ? $"VICTIM: {_groundTruth.VictimName.ToUpper()}  •  SCENE: {_groundTruth.CrimeSceneRoomId.ToUpper()}  •  20:00 TO SOLVE"
                : "CRIME SCENE INVESTIGATION • 20:00 TO SOLVE";

            var titleStyle = new GUIStyle(UITheme.TitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                normal = { textColor = new Color(UITheme.BrassHighlight.r, UITheme.BrassHighlight.g, UITheme.BrassHighlight.b, fade) }
            };
            GUI.Label(new Rect(0, Screen.height - barH - 66f, Screen.width, 32f), title, titleStyle);

            var subStyle = new GUIStyle(UITheme.SubHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                normal = { textColor = new Color(UITheme.TextIvory.r, UITheme.TextIvory.g, UITheme.TextIvory.b, fade * 0.92f) }
            };
            GUI.Label(new Rect(0, Screen.height - barH - 36f, Screen.width, 24f), sub, subStyle);

            var skipStyle = new GUIStyle(UITheme.BodyMutedStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                normal = { textColor = new Color(0.8f, 0.8f, 0.8f, 0.8f) }
            };
            GUI.Label(new Rect(0, Screen.height - barH + 18f, Screen.width, 24f), "PRESS [SPACE] TO BEGIN INVESTIGATION", skipStyle);
        }

        private void OnDestroy()
        {
            if (_cinematicCamera != null)
            {
                Destroy(_cinematicCamera.gameObject);
            }
        }
    }
}
