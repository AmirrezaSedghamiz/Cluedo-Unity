using System;
using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Modals
{
    /// <summary>
    /// Theatrical Case Resolution modal displaying the dramatic outcome of the player's final accusation.
    /// In Victory mode: presents the complete reconstructed crime narrative, detective scorecard, and sleuth rank.
    /// In Defeat mode: details the alibi rebuttal, flaws in deduction, and initiates a dramatic loop reset.
    /// </summary>
    public class CaseResolutionModalView : MonoBehaviour
    {
        private AccusationResult _lastResult;
        private Vector2 _scrollPos = Vector2.zero;
        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _narrativeStyle;

        public void SetResult(AccusationResult result)
        {
            _lastResult = result;
        }

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.CaseResolutionModal || _lastResult == null) return;

            // Virtual-height scaling so resolution modal never clips on short viewports
            float scale = Screen.height < 620f ? Screen.height / 640f : 1f;
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;
            Matrix4x4 prevMatrix = GUI.matrix;
            if (scale < 1f) GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            // Fullscreen backdrop
            Rect fullScreen = new Rect(0, 0, vw, vh);
            Color backdropColor = _lastResult.IsCorrect
                ? new Color(0.04f, 0.08f, 0.12f, 0.94f) // Deep Navy victory
                : new Color(0.12f, 0.04f, 0.04f, 0.94f); // Deep Crimson failure
            UITheme.DrawSolidRect(fullScreen, backdropColor);

            float modalWidth = Mathf.Min(780f, vw - 40f);
            float modalHeight = Mathf.Min(600f, vh - 40f);
            float x = (vw - modalWidth) * 0.5f;
            float y = (vh - modalHeight) * 0.5f;

            Rect modalRect = new Rect(x, y, modalWidth, modalHeight);
            UITheme.DrawSolidRect(modalRect, UITheme.ObsidianSurface);

            Color framePrimary = _lastResult.IsCorrect ? UITheme.PolishedBrass : UITheme.TieBurgundy;
            Color frameHighlight = _lastResult.IsCorrect ? UITheme.BrassHighlight : UITheme.StatusAmber;
            UITheme.DrawOrnateFrame(modalRect, framePrimary, frameHighlight, 3.0f);

            GUILayout.BeginArea(new Rect(x + 24f, y + 20f, modalWidth - 48f, modalHeight - 40f));

            // Top Wax Seal Stamp
            float sealSize = 64f;
            Rect sealRect = new Rect((modalWidth - 48f - sealSize) * 0.5f, 0f, sealSize, sealSize);
            UITheme.DrawWaxSeal(sealRect);
            GUILayout.Space(70f);

            bool isFa = LocalizationManager.IsPersian;

            bool isTimeExpired = !_lastResult.IsCorrect && _lastResult.Title != null &&
                (_lastResult.Title.Contains("TIME EXPIRED") || _lastResult.Title.Contains("زمان به پایان رسید"));

            // Title
            _titleStyle ??= new GUIStyle(UITheme.TitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20
            };
            UITheme.EnsureFont(_titleStyle, isDisplay: true);
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.normal.textColor = _lastResult.IsCorrect ? UITheme.BrassHighlight : UITheme.TieBurgundy;
            string resTitle = _lastResult.IsCorrect
                ? UITheme.T(_lastResult.Title, "پرونده حل شد — قاتل رسوا گردید!")
                : (isTimeExpired
                    ? UITheme.T(_lastResult.Title, "زمان ۲۰ دقیقه‌ای پرونده به پایان رسید")
                    : UITheme.T(_lastResult.Title, "اتهام رد شد — پرونده همچنان باز است"));
            GUILayout.Label(resTitle, _titleStyle);

            _subStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12
            };
            UITheme.EnsureFont(_subStyle);
            _subStyle.alignment = TextAnchor.MiddleCenter;
            _subStyle.normal.textColor = _lastResult.IsCorrect ? UITheme.PeacockTeal : UITheme.StatusAmber;
            string rankEn = _lastResult.SleuthRank ?? "Inspector";
            string rankFa = rankEn switch
            {
                string r when r.IndexOf("Master", StringComparison.OrdinalIgnoreCase) >= 0 => "کارآگاه ارشد",
                string r when r.IndexOf("Senior", StringComparison.OrdinalIgnoreCase) >= 0 => "بازرس ارشد",
                string r when r.IndexOf("Junior", StringComparison.OrdinalIgnoreCase) >= 0 => "کارآگاه تازه‌کار",
                string r when r.IndexOf("Inspector", StringComparison.OrdinalIgnoreCase) >= 0 => "بازرس",
                _ => rankEn
            };
            GUILayout.Label(_lastResult.IsCorrect
                ? UITheme.T($"DETECTIVE EVALUATION: {rankEn.ToUpper()}", $"رتبه کارآگاهی: {rankFa}")
                : (isTimeExpired
                    ? UITheme.T("TIME LIMIT REACHED", "فرصت تحقیقات تمام شد")
                    : UITheme.T("CASE REMAINS OPEN", "تحقیقات ادامه دارد")), _subStyle);

            GUILayout.Space(12f);
            UITheme.DrawArtDecoDivider(GUILayoutUtility.GetRect(modalWidth - 48f, 12f), framePrimary);
            GUILayout.Space(10f);

            // Narrative Resolution Scroll Box
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(190f));
            _narrativeStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_narrativeStyle);
            _narrativeStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            string detailBody = isFa
                ? UITheme.Shape(UITheme.FormatReadableText(_lastResult.DetailedResolution), 74)
                : UITheme.FormatReadableText(_lastResult.DetailedResolution);
            GUILayout.Label(detailBody, _narrativeStyle);
            GUILayout.EndScrollView();

            GUILayout.Space(10f);

            // Metrics Card on Victory
            if (_lastResult.IsCorrect)
            {
                GUILayout.BeginVertical(UITheme.CardStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label(UITheme.T(
                    $"<b>Time Elapsed:</b> {(int)(_lastResult.SimSeconds / 60f):D2}:{(int)(_lastResult.SimSeconds % 60f):D2}",
                    $"<b>زمان سپری‌شده:</b> {(int)(_lastResult.SimSeconds / 60f):D2}:{(int)(_lastResult.SimSeconds % 60f):D2}"), UITheme.BodyStyle);
                GUILayout.Label(UITheme.T(
                    $"<b>Evidence Discovered:</b> {_lastResult.EvidenceDiscoveredCount}",
                    $"<b>سرنخ‌های کشف‌شده:</b> {_lastResult.EvidenceDiscoveredCount}"), UITheme.BodyStyle);
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }

            GUILayout.FlexibleSpace();

            // Action Buttons
            GUILayout.BeginHorizontal();
            if (_lastResult.IsCorrect)
            {
                if (UITheme.DrawLuxeButton(GUILayoutUtility.GetRect(220f, 44f), UITheme.T("PLAY NEXT CASE", "شروع پرونده بعدی"), isPrimary: true))
                {
                    StartNextInvestigation();
                }
                GUILayout.Space(12f);
                if (UITheme.DrawLuxeButton(GUILayoutUtility.GetRect(220f, 44f), UITheme.T("MAIN MENU", "منوی اصلی"), isPrimary: false))
                {
                    ReturnToMainMenu();
                }
            }
            else
            {
                if (isTimeExpired)
                {
                    float halfW = (modalWidth - 60f) * 0.5f;
                    if (UITheme.DrawLuxeButton(GUILayoutUtility.GetRect(halfW, 44f), UITheme.T("RETRY THIS CASE (20 MIN)", "شروع مجدد همین پرونده (۲۰ دقیقه)"), isPrimary: true))
                    {
                        RetryCurrentCase();
                    }
                    GUILayout.Space(12f);
                    if (UITheme.DrawLuxeButton(GUILayoutUtility.GetRect(halfW, 44f), UITheme.T("START BRAND-NEW CASE", "شروع پرونده کاملاً جدید"), isPrimary: false))
                    {
                        StartNextInvestigation();
                    }
                }
                else
                {
                    if (UITheme.DrawLuxeButton(GUILayoutUtility.GetRect(modalWidth - 48f, 44f), UITheme.T("RESUME INVESTIGATION", "بازگشت به تحقیقات"), isPrimary: true))
                    {
                        DismissModalOnly();
                    }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
            GUI.matrix = prevMatrix;
        }

        private void RetryCurrentCase()
        {
            UIManager.Instance?.CloseModal();
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.IsPaused = false;
            }
            UIManager.Instance?.TriggerLoopResetFromMenu();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void StartNextInvestigation()
        {
            // Trigger new procedural case through GameSessionManager or GenerationPipeline
            var session = FindAnyObjectByType<TomorrowsCrime.Procedural.Core.GameSessionManager>();
            if (session != null)
            {
                session.StartNewProceduralCase();
            }
            else
            {
                SimulationManager.Instance?.ResetSimulation();
                InvestigationKnowledgeService.Instance?.Clear();
            }

            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.IsPaused = false;
            }
            UIManager.Instance?.SetState(UIState.InGameHUD);
            if (!TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                UIManager.Instance?.ShowToast(
                    LocalizationManager.Pick("NEW CASE BEGUN", "پرونده جدید آغاز شد"),
                    LocalizationManager.Pick("A fresh investigation has commenced at Meridian House.", "پرونده جنایی تازه‌ای در هتل مریدین آغاز شد."),
                    UITheme.BrassHighlight);
            }
        }

        private void ReturnToMainMenu()
        {
            UIManager.Instance?.CloseModal();
            UIManager.Instance?.SetState(UIState.MainMenu);
        }

        private void DismissModalOnly()
        {
            UIManager.Instance?.CloseModal();
            UIManager.Instance?.SetState(UIState.InGameHUD);
        }
    }
}
