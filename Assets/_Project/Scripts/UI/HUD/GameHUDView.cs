using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Player;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.HUD
{
    /// <summary>
    /// Streamlined, non-crowded first-person HUD for Tomorrow's Crime.
    /// Senior Game Designer & Programmer overhaul:
    /// - Minimalist Art-Deco top status strip: Combines Loop Counter, Chronometer,
    ///   and Current Location into a single compact 36px header pill, completely
    ///   clearing the upper viewport.
    /// - Integrated 2px loop progress hairline with smooth urgency transitions.
    /// - Compact single-line dispatch perception toasts with subtle left accents.
    /// - Sleek unobtrusive case dossier access pill [TAB].
    /// - Clean focus reticle and contextual interaction prompt.
    /// </summary>
    public class GameHUDView : MonoBehaviour, ILoopResetReceiver
    {
        private PlayerInteraction _playerInteraction;
        private PlayerController _playerController;
        private SimulationManager _simulationManager;
        private float _rewindVignetteTimer = 0f;
        private int _currentLoopNumber = 1;

        // Cached GUIStyles to avoid per-frame allocations in OnGUI
        private GUIStyle _bannerTitleStyle;
        private GUIStyle _bannerSubStyle;
        private GUIStyle _timerStyle;
        private GUIStyle _locStyle;
        private GUIStyle _crouchStyle;
        private GUIStyle _toastTitleStyle;
        private GUIStyle _toastMsgStyle;
        private GUIStyle _pillStyle;
        private GUIStyle _secondaryPromptStyle;
        private GUIStyle _toolStripStyle;
        private GUIStyle _objectiveStripStyle;
        private bool _showObjectiveStrip = true;
        private CluedoProgressSnapshot _cachedProgress;
        private int _cachedEvCount = -1;
        private int _cachedObsCount = -1;
        private int _cachedBindingsVersion = -1;
        private GameLanguage _cachedProgressLang = GameLanguage.English;
        private float _progressRefreshTimer;

        private void Start()
        {
            _playerInteraction = FindAnyObjectByType<PlayerInteraction>();
            _playerController = FindAnyObjectByType<PlayerController>();
            _simulationManager = SimulationManager.Instance;
            _simulationManager?.RegisterResetReceiver(this);
        }

        private void OnDestroy()
        {
            _simulationManager?.UnregisterResetReceiver(this);
        }

        public void OnLoopReset()
        {
            // No time-loop rewind vignette in 20-minute single-round mode
        }

        private void Update()
        {
            if (_rewindVignetteTimer > 0f)
            {
                _rewindVignetteTimer -= Time.deltaTime;
            }

            // Toggles the compact non-spoiler Cluedo objective strip for players who prefer pure HUD minimalism
            if (InputBindings.GetKeyDown(ControlAction.ToggleLeadsBar) && (UIManager.Instance == null || !UIManager.Instance.IsModalOpen))
            {
                _showObjectiveStrip = !_showObjectiveStrip;
            }
        }

        private void OnGUI()
        {
            if (TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro ||
                CrimeSceneCinematicIntro.IsAnyPlaying)
            {
                return;
            }
            var uiMgr = UIManager.Instance;
            if (uiMgr != null && uiMgr.CurrentState != UIState.InGameHUD)
            {
                return; // Suppress HUD during full-screen modals, pause menu, evidence inspection, and dossier workspace
            }

            DrawMinimalistTopBar();
            DrawInteractionReticle();
            DrawNotificationToasts();
            DrawDossierAccessPill();
            DrawRewindTransitionVignette();
        }

        private void DrawRewindTransitionVignette()
        {
            if (_rewindVignetteTimer <= 0f) return;

            float norm = _rewindVignetteTimer / 2.0f;

            // Flash overlay: Early temporal flash fading to deep obsidian vignette
            Color overlayColor;
            if (norm > 0.65f)
            {
                float flash = (norm - 0.65f) / 0.35f;
                overlayColor = new Color(0.85f, 0.95f, 1.0f, flash * 0.85f);
            }
            else
            {
                float fade = norm / 0.65f;
                overlayColor = new Color(UITheme.MeridianMidnight.r, UITheme.MeridianMidnight.g, UITheme.MeridianMidnight.b, fade * 0.75f);
            }

            UITheme.DrawSolidRect(new Rect(0, 0, Screen.width, Screen.height), overlayColor);

            // Sleek theatrical title card
            if (norm > 0.15f)
            {
                float bannerAlpha = Mathf.Clamp01(norm * 2f);
                float bannerWidth = Mathf.Min(480f, Screen.width - 40f);
                float bannerHeight = 72f;
                float bx = (Screen.width - bannerWidth) * 0.5f;
                float by = (Screen.height - bannerHeight) * 0.45f;

                Rect bannerRect = new Rect(bx, by, bannerWidth, bannerHeight);
                Color plaqueColor = new Color(UITheme.ObsidianSurface.r, UITheme.ObsidianSurface.g, UITheme.ObsidianSurface.b, 0.94f * bannerAlpha);
                UITheme.DrawSolidRect(bannerRect, plaqueColor);
                UITheme.DrawOrnateFrame(bannerRect,
                    new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, bannerAlpha),
                    new Color(UITheme.BrassHighlight.r, UITheme.BrassHighlight.g, UITheme.BrassHighlight.b, bannerAlpha), 1.5f);

                _bannerTitleStyle ??= new GUIStyle(UITheme.TitleStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 15
                };
                UITheme.EnsureFont(_bannerTitleStyle, isDisplay: true);
                _bannerTitleStyle.alignment = TextAnchor.MiddleCenter;
                _bannerTitleStyle.normal.textColor = new Color(UITheme.BrassHighlight.r, UITheme.BrassHighlight.g, UITheme.BrassHighlight.b, bannerAlpha);
                GUI.Label(new Rect(bx, by + 10f, bannerWidth, 26f),
                    UITheme.T($"TIME FRACTURE • LOOP {_currentLoopNumber} COMMENCES", $"شکاف زمانی • آغاز چرخه {_currentLoopNumber}"),
                    _bannerTitleStyle);

                _bannerSubStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11
                };
                UITheme.EnsureFont(_bannerSubStyle);
                _bannerSubStyle.alignment = TextAnchor.MiddleCenter;
                _bannerSubStyle.normal.textColor = new Color(UITheme.TextIvory.r, UITheme.TextIvory.g, UITheme.TextIvory.b, bannerAlpha * 0.9f);
                GUI.Label(new Rect(bx, by + 38f, bannerWidth, 22f),
                    UITheme.T("Meridian House timeline restored to 23:55. Clues persist.", "زمان هتل مریدین به 23:55 بازگشت. سرنخ‌ها حفظ می‌شوند."),
                    _bannerSubStyle);
            }
        }

        /// <summary>
        /// Single unified minimalist top status strip combining Loop, Chronometer, and Room location.
        /// Replaces the old bulky 62px pocket watch block and 24px floating location banner.
        /// </summary>
        private void DrawMinimalistTopBar()
        {
            if (_simulationManager == null || _simulationManager.Clock == null) return;
            if (_playerController == null) _playerController = FindAnyObjectByType<PlayerController>();

            var clock = _simulationManager.Clock;
            float remaining = clock.RemainingSeconds;
            int loopIndex = clock.LoopCount;
            float progress = clock.NormalizedProgress;

            // Room Location
            string rawRoomName = _playerController != null && !string.IsNullOrEmpty(_playerController.CurrentRoomName)
                ? _playerController.CurrentRoomName
                : "Grand Lobby";
            string roomName = LocalizationManager.IsPersian
                ? LocalizationManager.TranslateRoomName(rawRoomName)
                : rawRoomName;

            // Urgency color styling
            Color timeColor = UITheme.BrassHighlight;
            if (remaining <= 60f)
            {
                timeColor = (Mathf.Sin(Time.time * 8f) > 0f) ? UITheme.StatusDanger : UITheme.TextIvory;
            }
            else if (remaining <= 180f)
            {
                timeColor = UITheme.StatusOrange;
            }

            int remMin = (int)(remaining / 60f);
            int remSec = (int)(remaining % 60f);
            string timeStr = $"{remMin:D2}:{remSec:D2}";

            // Dimensions: breathable, balanced Art-Deco top bar with Pocket Watch medallion
            float pillWidth = Mathf.Min(680f, Screen.width - 48f);
            float pillHeight = 46f;
            float x = (Screen.width - pillWidth) * 0.5f;
            float y = 14f;
            Rect pillRect = new Rect(x, y, pillWidth, pillHeight);

            UITheme.DrawShadow(pillRect, 4f, 0.50f);
            UITheme.DrawSolidRect(pillRect, new Color(0.05f, 0.08f, 0.12f, 0.94f));
            UITheme.DrawOrnateFrame(pillRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.78f), UITheme.BrassHighlight, 1.25f);

            // Ornate Pocket-Watch Medallion on left
            float watchOffset = 0f;
            if (UITheme.PocketWatchTexture != null)
            {
                Rect watchRect = new Rect(x + 8f, y + 5f, 34f, 34f);
                GUI.DrawTexture(watchRect, UITheme.PocketWatchTexture, ScaleMode.ScaleToFit);
                watchOffset = 38f;
            }

            // Left: Case timer label & countdown
            Rect timerRect = new Rect(x + 14f + watchOffset, y + 8f, 130f, 28f);
            _timerStyle ??= new GUIStyle(UITheme.HeaderStyle)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            UITheme.EnsureFont(_timerStyle);
            _timerStyle.normal.textColor = timeColor;
            GUI.Label(timerRect, timeStr, _timerStyle);

            // Vertical divider
            float divX = x + 132f + watchOffset;
            UITheme.DrawSolidRect(new Rect(divX, y + 11f, 1f, 22f), new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.42f));

            // Right: Location Tag (wide enough for full room names)
            float locWidth = pillWidth - (divX - x) - 24f;
            Rect locRect = new Rect(divX + 12f, y + 9f, locWidth, 26f);
            _locStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_locStyle);
            _locStyle.alignment = TextAnchor.MiddleRight;
            string displayRoom = roomName.Length > 38 ? roomName.Substring(0, 35) + "..." : roomName;
            string roomDisplayFinal = LocalizationManager.IsPersian
                ? UITheme.Shape($"<color=#{ColorUtility.ToHtmlStringRGB(UITheme.PeacockTeal)}>•</color> {displayRoom}")
                : $"<color=#{ColorUtility.ToHtmlStringRGB(UITheme.PeacockTeal)}>•</color> {displayRoom.ToUpper()}";
            GUI.Label(locRect, roomDisplayFinal, _locStyle);

            // Bottom edge: 2.5px timer progress indicator
            float barWidth = (pillWidth - 4f) * Mathf.Clamp01(1f - progress);
            Rect progBarRect = new Rect(x + 2f, y + pillHeight - 2.5f, barWidth, 2.5f);
            Color barColor = remaining <= 60f ? UITheme.StatusDanger : (remaining <= 180f ? UITheme.StatusOrange : UITheme.PolishedBrass);
            UITheme.DrawSolidRect(progBarRect, barColor);

            // Compact, non-spoiler Cluedo Case Progress strip directly beneath top bar (toggle with [J])
            if (_showObjectiveStrip)
            {
                var knowledge = InvestigationKnowledgeService.Instance;
                int evCount = knowledge != null ? knowledge.EvidenceCount : 0;
                int obsCount = knowledge != null ? knowledge.ObservationCount : 0;
                int bindingsVer = InputBindings.BindingsVersion;
                GameLanguage curLang = LocalizationManager.CurrentLanguage;
                _progressRefreshTimer -= Time.unscaledDeltaTime;
                if (evCount != _cachedEvCount || obsCount != _cachedObsCount || curLang != _cachedProgressLang || bindingsVer != _cachedBindingsVersion || _progressRefreshTimer <= 0f)
                {
                    _cachedProgress = CaseGuidanceService.EvaluateProgress();
                    _cachedEvCount = evCount;
                    _cachedObsCount = obsCount;
                    _cachedProgressLang = curLang;
                    _cachedBindingsVersion = bindingsVer;
                    _progressRefreshTimer = 0.5f;
                }
                var snap = _cachedProgress;
                float stripW = Mathf.Min(590f, Screen.width - 48f);
                float stripH = 24f;
                float sx = (Screen.width - stripW) * 0.5f;
                float sy = y + pillHeight + 5f;
                Rect stripRect = new Rect(sx, sy, stripW, stripH);

                UITheme.DrawSolidRect(stripRect, new Color(0.04f, 0.06f, 0.10f, 0.80f));
                UITheme.DrawBorder(stripRect, new Color(UITheme.PeacockTeal.r, UITheme.PeacockTeal.g, UITheme.PeacockTeal.b, 0.42f), 1f);

                _objectiveStripStyle ??= new GUIStyle(UITheme.BodyStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    richText = true,
                    normal = { textColor = UITheme.TextIvory }
                };
                UITheme.EnsureFont(_objectiveStripStyle);
                _objectiveStripStyle.alignment = TextAnchor.MiddleCenter;

                string tealHex = ColorUtility.ToHtmlStringRGB(UITheme.PeacockTeal);
                string brassHex = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);
                string arthurTag = InputBindings.GetBracketTag(ControlAction.AskArthur);
                string objText = LocalizationManager.IsPersian
                    ? UITheme.Shape($"<color=#{tealHex}>سرنخ‌های کلیدو [{snap.CompletedPillars}/4]</color>  •  {snap.NextObjectiveShort}  •  <color=#{brassHex}>{arthurTag} دستیار آرتور</color>")
                    : $"<color=#{tealHex}>CLUEDO LEADS [{snap.CompletedPillars}/4]</color>  •  {snap.NextObjectiveShort}  •  <color=#{brassHex}>{arthurTag} Ask Arthur</color>";
                GUI.Label(stripRect, objText, _objectiveStripStyle);
            }

            // Subtle stance indicator above bottom-left detective tool strip
            if (_playerController != null && (_playerController.IsCrouching || _playerController.IsSeated))
            {
                _crouchStyle ??= new GUIStyle(UITheme.BodyStyle)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = UITheme.StatusAmber }
                };
                UITheme.EnsureFont(_crouchStyle);
                string stanceText = _playerController.IsSeated
                    ? UITheme.T("• SEATED", "• حالت نشسته")
                    : UITheme.T("• CROUCHING", "• حالت خمیده");
                GUI.Label(new Rect(20f, Screen.height - 74f, 180f, 20f), stanceText, _crouchStyle);
            }
        }

        private void DrawInteractionReticle()
        {
            if (_playerInteraction == null)
            {
                _playerInteraction = FindAnyObjectByType<PlayerInteraction>();
                if (_playerInteraction == null) return;
            }

            float centerX = Screen.width * 0.5f;
            float centerY = Screen.height * 0.5f;
            bool hasTarget = _playerInteraction.HasInteractable;
            string prompt = !string.IsNullOrEmpty(_playerInteraction.CurrentPrompt) ? _playerInteraction.CurrentPrompt : null;

            UITheme.DrawDiamondReticle(new Vector2(centerX, centerY), hasTarget || !string.IsNullOrEmpty(prompt), prompt);

            // Sleek secondary contextual action line (e.g. [K] Knock on Door, [G] Pick Up, [Space/E] Stand Up)
            string secondary = _playerInteraction.SecondaryPrompt;
            if (!string.IsNullOrEmpty(secondary))
            {
                _secondaryPromptStyle ??= new GUIStyle(UITheme.BodyStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = UITheme.BrassHighlight }
                };
                UITheme.EnsureFont(_secondaryPromptStyle);
                _secondaryPromptStyle.alignment = TextAnchor.MiddleCenter;
                string secDisplay = LocalizationManager.IsPersian ? LocalizationManager.TranslateText(secondary) : secondary;
                float w = Mathf.Clamp(secDisplay.Length * 8.2f + 30f, 170f, 460f);
                Rect secRect = new Rect(centerX - w * 0.5f, centerY + 52f, w, 24f);
                UITheme.DrawSolidRect(secRect, new Color(UITheme.ObsidianSurface.r, UITheme.ObsidianSurface.g, UITheme.ObsidianSurface.b, 0.86f));
                UITheme.DrawBorder(secRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f), 1f);
                GUI.Label(secRect, UITheme.Shape(secDisplay), _secondaryPromptStyle);
            }
        }

        /// <summary>
        /// Computes dynamic toast box height so single- and multi-line notifications (including Persian
        /// descenders and long partner hints) never clip vertically.
        /// </summary>
        public static float CalculateDynamicToastHeight(float titleHeight, float bodyHeight)
        {
            const float topPad = 8f;
            const float bottomPad = 12f;
            float safeTitle = Mathf.Max(0f, titleHeight);
            float safeBody = Mathf.Max(0f, bodyHeight);
            float midGap = (safeTitle > 0f && safeBody > 0f) ? 4f : 0f;
            return Mathf.Max(56f, topPad + safeTitle + midGap + safeBody + bottomPad);
        }

        /// <summary>
        /// Sleek perception and guidance toasts whose height dynamically adapts to fit full text without clipping.
        /// </summary>
        private void DrawNotificationToasts()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null) return;

            var toasts = uiMgr.ActiveToasts;
            if (toasts.Count == 0) return;

            float startX = 20f;
            float startY = 98f;
            float toastWidth = Mathf.Min(Mathf.Clamp(Screen.width * 0.36f, 370f, 480f), Screen.width - 40f);
            float textWidth = Mathf.Max(160f, toastWidth - 24f);
            float gap = 8f;
            bool isFa = LocalizationManager.IsPersian;
            int wrapChars = Mathf.Max(28, Mathf.FloorToInt(textWidth / 9.0f));

            _toastTitleStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                richText = true
            };
            UITheme.EnsureFont(_toastTitleStyle);
            _toastTitleStyle.wordWrap = !isFa;
            _toastTitleStyle.richText = true;
            _toastTitleStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

            _toastMsgStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 12,
                wordWrap = true,
                richText = true
            };
            UITheme.EnsureFont(_toastMsgStyle);
            _toastMsgStyle.wordWrap = !isFa;
            _toastMsgStyle.richText = true;
            _toastMsgStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

            float curY = startY;
            for (int i = 0; i < toasts.Count && i < 3; i++)
            {
                var toast = toasts[i];
                string rawTitle = toast.Title ?? "";
                string titleDisplay = isFa
                    ? UITheme.Shape(LocalizationManager.TranslateText(rawTitle), wrapChars: wrapChars)
                    : rawTitle.ToUpper();
                string rawMsg = toast.Message ?? "";
                string msg = isFa
                    ? UITheme.Shape(LocalizationManager.TranslateText(rawMsg), wrapChars: wrapChars)
                    : rawMsg;

                float titleH = string.IsNullOrEmpty(titleDisplay)
                    ? 0f
                    : Mathf.Max(18f, _toastTitleStyle.CalcHeight(new GUIContent(titleDisplay), textWidth));
                float msgH = string.IsNullOrEmpty(msg)
                    ? 0f
                    : Mathf.Max(18f, _toastMsgStyle.CalcHeight(new GUIContent(msg), textWidth));
                float toastHeight = CalculateDynamicToastHeight(titleH, msgH);

                if (curY + toastHeight > Screen.height - 64f && i > 0)
                    break;

                Rect toastRect = new Rect(startX, curY, toastWidth, toastHeight);

                float alpha = Mathf.Clamp01(toast.TimeRemaining / 0.4f);
                Color surfaceColor = new Color(UITheme.ObsidianSurface.r, UITheme.ObsidianSurface.g, UITheme.ObsidianSurface.b, 0.94f * alpha);

                UITheme.DrawShadow(toastRect, 3f, 0.40f * alpha);
                UITheme.DrawSolidRect(toastRect, surfaceColor);
                UITheme.DrawBorder(toastRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f * alpha), 1f);

                // Left accent stripe matching dynamic toast height
                Color accent = new Color(toast.AccentColor.r, toast.AccentColor.g, toast.AccentColor.b, alpha);
                UITheme.DrawSolidRect(new Rect(startX, curY, 4f, toastHeight), accent);

                // Title
                if (titleH > 0f)
                {
                    _toastTitleStyle.normal.textColor = new Color(UITheme.BrassHighlight.r, UITheme.BrassHighlight.g, UITheme.BrassHighlight.b, alpha);
                    GUI.Label(new Rect(startX + 12f, curY + 8f, textWidth, titleH), titleDisplay, _toastTitleStyle);
                }

                // Body message with extra descender padding so bottom Persian glyphs never clip
                if (msgH > 0f)
                {
                    float msgY = curY + 8f + titleH + (titleH > 0f ? 4f : 0f);
                    _toastMsgStyle.normal.textColor = new Color(UITheme.TextIvory.r, UITheme.TextIvory.g, UITheme.TextIvory.b, alpha * 0.95f);
                    GUI.Label(new Rect(startX + 12f, msgY, textWidth, msgH + 6f), msg, _toastMsgStyle);
                }

                curY += toastHeight + gap;
            }
        }

        /// <summary>
        /// Understated, elegant case dossier & controls access pill at bottom right.
        /// </summary>
        private void DrawDossierAccessPill()
        {
            int evidenceCount = InvestigationKnowledgeService.Instance != null
                ? InvestigationKnowledgeService.Instance.EvidenceCount
                : 0;

            float availableW = Mathf.Max(200f, Screen.width - 52f);
            float pillWidth = Mathf.Min(260f, availableW * 0.44f);
            float height = 34f;
            float x = Screen.width - pillWidth - 20f;
            float y = Screen.height - height - 16f;
            Rect pillRect = new Rect(x, y, pillWidth, height);

            UITheme.DrawShadow(pillRect, 3f, 0.40f);
            UITheme.DrawSolidRect(pillRect, new Color(UITheme.ObsidianSurface.r, UITheme.ObsidianSurface.g, UITheme.ObsidianSurface.b, 0.92f));
            UITheme.DrawBorder(pillRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.6f), 1f);

            _pillStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_pillStyle);
            _pillStyle.alignment = TextAnchor.MiddleCenter;

            string brass = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);
            string dossierTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);
            string text = LocalizationManager.IsPersian
                ? UITheme.Shape($"<color=#{brass}>{dossierTag}</color> پرونده ({evidenceCount} سرنخ)  •  <color=#{brass}>[ESC]</color> منو")
                : $"<color=#{brass}>{dossierTag}</color> Dossier ({evidenceCount} Clues)  •  <color=#{brass}>[ESC]</color> Menu";
            GUI.Label(pillRect, text, _pillStyle);

            // Compact Detective Field Tools Strip at bottom left
            bool torchOn = _playerController != null && _playerController.IsFlashlightOn;
            bool magOn = _playerController != null && _playerController.IsMagnifying;
            bool watchOn = _playerController != null && _playerController.IsCheckingWatch;

            string fTag = InputBindings.GetBracketTag(ControlAction.Flashlight);
            string mTag = InputBindings.GetBracketTag(ControlAction.Magnifier);
            string tTag = InputBindings.GetBracketTag(ControlAction.PocketWatch);

            string activeHex = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);
            string idleHex = ColorUtility.ToHtmlStringRGB(UITheme.TextMuted);
            string torchTag = LocalizationManager.IsPersian
                ? $"<color=#{(torchOn ? activeHex : idleHex)}>{fTag} چراغ‌قوه</color>"
                : $"<color=#{(torchOn ? activeHex : idleHex)}>{fTag} Torch</color>";
            string magTag = LocalizationManager.IsPersian
                ? $"<color=#{(magOn ? activeHex : idleHex)}>{mTag} ذره‌بین</color>"
                : $"<color=#{(magOn ? activeHex : idleHex)}>{mTag} Magnifier</color>";
            string watchTag = LocalizationManager.IsPersian
                ? $"<color=#{(watchOn ? activeHex : idleHex)}>{tTag} ساعت</color>"
                : $"<color=#{(watchOn ? activeHex : idleHex)}>{tTag} Watch</color>";

            int rawToolChars = fTag.Length + mTag.Length + tTag.Length + (LocalizationManager.IsPersian ? 28 : 26);
            float toolWidth = Mathf.Clamp(rawToolChars * 7.8f + 36f, 200f, Mathf.Max(200f, Mathf.Min(520f, x - 32f)));
            Rect toolRect = new Rect(20f, Screen.height - height - 16f, toolWidth, height);
            UITheme.DrawShadow(toolRect, 3f, 0.38f);
            UITheme.DrawSolidRect(toolRect, new Color(UITheme.ObsidianSurface.r, UITheme.ObsidianSurface.g, UITheme.ObsidianSurface.b, 0.90f));
            UITheme.DrawBorder(toolRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.52f), 1f);

            _toolStripStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_toolStripStyle);
            _toolStripStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(toolRect, UITheme.Shape($"{torchTag}   •   {magTag}   •   {watchTag}"), _toolStripStyle);
        }
    }
}
