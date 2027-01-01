using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Settings;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Menu
{
    /// <summary>
    /// Bilingual Settings & Preferences view (General/Language/Audio/Display + full live Controls Rebinding).
    /// </summary>
    public class SettingsMenuView : MonoBehaviour
    {
        private static int _requestedInitialTab = -1;

        public static void RequestControlsTabOnNextOpen()
        {
            _requestedInitialTab = 1;
        }

        private float _volume;
        private float _voiceVolume;
        private float _sensitivity;
        private int _quality;
        private bool _fullscreen;
        private float _hudScale;
        private GameLanguage _initialLanguage;
        private bool _isLoaded;

        private int _activeTab; // 0 = General & Audio, 1 = Controls & Keybinds
        private Vector2 _controlsScroll;
        private ControlAction? _listeningAction;
        private int _captureArmedFrame = -1;
        private string _rebindStatusText = "";
        private float _rebindStatusTimer;

        private GUIStyle _faBtnStyle;
        private GUIStyle _faBtnPrimaryStyle;
        private GUIStyle _groupHeaderStyle;
        private GUIStyle _rowLabelStyle;
        private GUIStyle _statusStyle;

        private static readonly KeyCode[] StandaloneModifierKeys =
        {
            KeyCode.LeftShift, KeyCode.RightShift,
            KeyCode.LeftControl, KeyCode.RightControl,
            KeyCode.LeftAlt, KeyCode.RightAlt
        };

        private void OnEnable()
        {
            LoadFromSettings();
            if (_requestedInitialTab >= 0)
            {
                _activeTab = _requestedInitialTab;
                _requestedInitialTab = -1;
            }
            CancelCapture();
        }

        private void OnDisable()
        {
            CancelCapture();
        }

        private void Update()
        {
            if (_rebindStatusTimer > 0f)
            {
                _rebindStatusTimer -= Time.unscaledDeltaTime;
                if (_rebindStatusTimer <= 0f)
                {
                    _rebindStatusText = "";
                }
            }

            // Capture standalone modifier keys (Shift / Ctrl / Alt) which Unity IMGUI KeyDown often omits
            if (_listeningAction.HasValue && Time.frameCount > _captureArmedFrame)
            {
                for (int i = 0; i < StandaloneModifierKeys.Length; i++)
                {
                    KeyCode mod = StandaloneModifierKeys[i];
                    if (Input.GetKeyDown(mod))
                    {
                        CommitCapturedKey(_listeningAction.Value, mod);
                        break;
                    }
                }
            }
        }

        private void LoadFromSettings()
        {
            _initialLanguage = LocalizationManager.CurrentLanguage;
            var sm = GameSettingsManager.Instance;
            if (sm != null)
            {
                _volume = sm.MasterVolume;
                _voiceVolume = sm.VoiceVolume;
                _sensitivity = sm.MouseSensitivity;
                _quality = sm.GraphicsQuality;
                _fullscreen = sm.IsFullscreen;
                _hudScale = sm.HudScale;
                _isLoaded = true;
            }
        }

        private void CancelCapture()
        {
            _listeningAction = null;
            _captureArmedFrame = -1;
            InputBindings.IsListeningForRebind = false;
        }

        private void StartCapture(ControlAction action)
        {
            _listeningAction = action;
            _captureArmedFrame = Time.frameCount;
            InputBindings.IsListeningForRebind = true;
            _rebindStatusText = "";
            _rebindStatusTimer = 0f;
            AudioManager.Instance?.PlayPaperRustle();
        }

        private void CommitCapturedKey(ControlAction action, KeyCode key)
        {
            bool isFa = LocalizationManager.IsPersian;
            if (key == KeyCode.Escape)
            {
                CancelCapture();
                _rebindStatusText = isFa
                    ? "تغییر کلید لغو شد."
                    : "Rebind cancelled.";
                _rebindStatusTimer = 2.2f;
                return;
            }

            if (InputBindings.TrySetBinding(action, key, out ControlAction? swappedWith))
            {
                string actionName = InputBindings.GetActionDisplayName(action, isFa);
                string keyTag = InputBindings.GetBracketTag(action);
                if (swappedWith.HasValue)
                {
                    string otherName = InputBindings.GetActionDisplayName(swappedWith.Value, isFa);
                    string otherTag = InputBindings.GetBracketTag(swappedWith.Value);
                    _rebindStatusText = isFa
                        ? $"{actionName} ← {keyTag}  (جابه‌جا شد با {otherName} {otherTag})"
                        : $"{actionName} -> {keyTag}  (Swapped with {otherName} {otherTag})";
                }
                else
                {
                    _rebindStatusText = isFa
                        ? $"{actionName} ← {keyTag}"
                        : $"{actionName} -> {keyTag}";
                }
                _rebindStatusTimer = 4.0f;
                AudioManager.Instance?.PlayPaperRustle();
            }
            else
            {
                _rebindStatusText = isFa
                    ? "این کلید قابل اختصاص نیست."
                    : "That key cannot be assigned.";
                _rebindStatusTimer = 2.5f;
            }

            CancelCapture();
        }

        private void HandleLiveRebindEvent()
        {
            if (!_listeningAction.HasValue) return;
            Event ev = Event.current;
            if (ev == null) return;

            if (ev.type == EventType.KeyDown && ev.keyCode != KeyCode.None)
            {
                CommitCapturedKey(_listeningAction.Value, ev.keyCode);
                ev.Use();
                return;
            }

            if (ev.type == EventType.MouseDown && Time.frameCount > _captureArmedFrame)
            {
                KeyCode? mouseKey = ev.button switch
                {
                    0 => KeyCode.Mouse0,
                    1 => KeyCode.Mouse1,
                    2 => KeyCode.Mouse2,
                    _ => null
                };
                if (mouseKey.HasValue)
                {
                    CommitCapturedKey(_listeningAction.Value, mouseKey.Value);
                    ev.Use();
                }
            }
        }

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.SettingsMenu)
            {
                if (_listeningAction.HasValue) CancelCapture();
                return;
            }

            if (!_isLoaded) LoadFromSettings();
            if (_requestedInitialTab >= 0)
            {
                _activeTab = _requestedInitialTab;
                _requestedInitialTab = -1;
            }

            UITheme.ApplySkinFonts();
            HandleLiveRebindEvent();

            float scale = Screen.height < 640f ? Mathf.Clamp(Screen.height / 640f, 0.48f, 1f) : 1f;
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;
            var prevMatrix = GUI.matrix;
            if (scale < 0.999f)
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            }

            bool isFa = LocalizationManager.IsPersian;

            // Background
            UITheme.DrawSolidRect(new Rect(0, 0, vw, vh), new Color(0.03f, 0.05f, 0.08f, 0.90f));

            float width = Mathf.Min(650f, vw - 44f);
            float height = Mathf.Min(626f, vh - 30f);
            float x = (vw - width) * 0.5f;
            float y = (vh - height) * 0.5f;
            Rect rect = new Rect(x, y, width, height);

            UITheme.DrawShadow(rect, 8f, 0.55f);
            UITheme.DrawSolidRect(rect, new Color(0.04f, 0.07f, 0.11f, 0.96f));
            UITheme.DrawOrnateFrame(rect, UITheme.PolishedBrass, UITheme.BrassHighlight, 2f);
            UITheme.DrawSolidRect(new Rect(x, y + 16f, 4f, height - 32f), UITheme.PolishedBrass);

            // Header Plaque
            Rect headerRect = new Rect(x + 16f, y + 14f, width - 32f, 54f);
            UITheme.DrawGoldHeader(headerRect,
                UITheme.T("INVESTIGATION PREFERENCES", "تنظیمات، زبان و کنترل‌ها"),
                UITheme.T("LANGUAGE  ·  AUDIO  ·  CONTROLS  ·  DISPLAY", "زبان  ·  صدا  ·  کنترل‌ها  ·  نمایش"));

            // Tab Bar
            float tabY = y + 74f;
            float tabW = (width - 64f) * 0.5f;
            if (UITheme.DrawLuxeButton(new Rect(x + 28f, tabY, tabW, 32f),
                UITheme.T("GENERAL, LANGUAGE & AUDIO", "عمومی، زبان و صدا"), isPrimary: _activeTab == 0))
            {
                if (_activeTab != 0)
                {
                    CancelCapture();
                    _activeTab = 0;
                    AudioManager.Instance?.PlayPaperRustle();
                }
            }
            if (UITheme.DrawLuxeButton(new Rect(x + 36f + tabW, tabY, tabW, 32f),
                UITheme.T("CONTROLS & KEYBINDS", "تنظیم کلیدها و کنترل‌ها"), isPrimary: _activeTab == 1))
            {
                if (_activeTab != 1)
                {
                    CancelCapture();
                    _activeTab = 1;
                    AudioManager.Instance?.PlayPaperRustle();
                }
            }

            UITheme.DrawArtDecoDivider(new Rect(x + 34f, tabY + 38f, width - 68f, 6f), UITheme.PolishedBrass);

            Rect bodyArea = new Rect(x + 28f, tabY + 50f, width - 56f, height - 188f);
            if (_activeTab == 0)
            {
                DrawGeneralAudioTab(bodyArea, isFa);
            }
            else
            {
                DrawControlsTab(bodyArea, isFa);
            }

            // Footer Actions
            float btnWidth = (width - 66f) * 0.5f;
            float btnY = y + height - 54f;

            Rect btnApply = new Rect(x + 28f, btnY, btnWidth, 40f);
            if (UITheme.DrawLuxeButton(btnApply, UITheme.T("APPLY & SAVE", "ذخیره و بازگشت"), isPrimary: true))
            {
                CancelCapture();
                AudioManager.Instance?.PlayPaperRustle();
                var sm = GameSettingsManager.Instance;
                if (sm != null)
                {
                    sm.SetMasterVolume(_volume);
                    sm.SetVoiceVolume(_voiceVolume);
                    sm.SetMouseSensitivity(_sensitivity);
                    sm.SetGraphicsQuality(_quality);
                    sm.SetFullscreen(_fullscreen);
                    sm.SetHudScale(_hudScale);
                    sm.SaveSettings();
                }
                uiMgr.HandleEscape();
            }

            Rect btnCancel = new Rect(x + 38f + btnWidth, btnY, btnWidth, 40f);
            if (UITheme.DrawLuxeButton(btnCancel, UITheme.T("CLOSE  [ESC]", "بستن  [ESC]"), isPrimary: false))
            {
                CancelCapture();
                LocalizationManager.SetLanguage(_initialLanguage);
                LoadFromSettings();
                uiMgr.HandleEscape();
            }

            GUI.matrix = prevMatrix;
        }

        private void DrawGeneralAudioTab(Rect bodyArea, bool isFa)
        {
            string goldHex = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);

            GUILayout.BeginArea(bodyArea);

            // 0. Language Selector (Instant Live Switch)
            GUILayout.Label(UITheme.T("<b>Language:</b>", "<b>زبان نوشتار و صداگذاری:</b>"), UITheme.SubHeaderStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ENGLISH (EN)", !isFa ? UITheme.PrimaryButtonStyle : UITheme.ButtonStyle, GUILayout.Height(30f)))
            {
                LocalizationManager.SetLanguage(GameLanguage.English);
                AudioManager.Instance?.PlayPaperRustle();
            }
            GUILayout.Space(8f);
            GUIStyle faSettingsStyle;
            if (isFa)
            {
                _faBtnPrimaryStyle ??= new GUIStyle(UITheme.PrimaryButtonStyle);
                faSettingsStyle = _faBtnPrimaryStyle;
            }
            else
            {
                _faBtnStyle ??= new GUIStyle(UITheme.ButtonStyle);
                faSettingsStyle = _faBtnStyle;
            }
            UITheme.EnsureFontForText(faSettingsStyle, "فارسی");
            if (GUILayout.Button(PersianTextShaper.Shape("فارسی (FA) — نوشتار و دوبله فارسی"), faSettingsStyle, GUILayout.Height(30f)))
            {
                LocalizationManager.SetLanguage(GameLanguage.Persian);
                AudioManager.Instance?.PlayPaperRustle();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);

            // 1. Master Audio Volume
            GUILayout.Label(UITheme.T(
                $"<b>Master Audio Volume:</b> <color=#{goldHex}>{Mathf.RoundToInt(_volume * 100f)}%</color>",
                $"<b>صدای کل بازی:</b> <color=#{goldHex}>{Mathf.RoundToInt(_volume * 100f)}%</color>"), UITheme.SubHeaderStyle);
            _volume = GUILayout.HorizontalSlider(_volume, 0f, 1f);
            GUILayout.Space(10f);

            // 2. Character Voice Volume
            GUILayout.Label(UITheme.T(
                $"<b>Character Voice Volume:</b> <color=#{goldHex}>{Mathf.RoundToInt(_voiceVolume * 100f)}%</color>",
                $"<b>صدای شخصیت‌ها و دوبله:</b> <color=#{goldHex}>{Mathf.RoundToInt(_voiceVolume * 100f)}%</color>"), UITheme.SubHeaderStyle);
            _voiceVolume = GUILayout.HorizontalSlider(_voiceVolume, 0f, 1f);
            GUILayout.Space(10f);

            // 3. Mouse Sensitivity
            GUILayout.Label(UITheme.T(
                $"<b>Mouse Look Sensitivity:</b> <color=#{goldHex}>{_sensitivity:F1}x</color>",
                $"<b>حساسیت دوربین ماوس:</b> <color=#{goldHex}>{_sensitivity:F1}x</color>"), UITheme.SubHeaderStyle);
            _sensitivity = GUILayout.HorizontalSlider(_sensitivity, 0.2f, 4.0f);
            GUILayout.Space(10f);

            // 4. Graphics Quality
            GUILayout.Label(UITheme.T("<b>Visual Quality Preset:</b>", "<b>کیفیت گرافیکی:</b>"), UITheme.SubHeaderStyle);
            GUILayout.BeginHorizontal();
            string[] names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                var btnStyle = _quality == i ? UITheme.PrimaryButtonStyle : UITheme.ButtonStyle;
                string qLabel = names[i].ToUpper();
                if (isFa)
                {
                    string qFa = names[i].ToLowerInvariant() switch
                    {
                        "very low" => "خیلی پایین",
                        "low" => "پایین",
                        "medium" => "متوسط",
                        "high" => "بالا",
                        "very high" => "خیلی بالا",
                        "ultra" => "فوق‌العاده",
                        _ => names[i]
                    };
                    qLabel = UITheme.Shape(qFa);
                }
                if (GUILayout.Button(qLabel, btnStyle, GUILayout.Height(28f)))
                {
                    _quality = i;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);

            // 5. Display Mode
            GUILayout.Label(UITheme.T("<b>Display Mode:</b>", "<b>حالت نمایش صفحه:</b>"), UITheme.SubHeaderStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(UITheme.T("FULLSCREEN", "تمام‌صفحه"), _fullscreen ? UITheme.PrimaryButtonStyle : UITheme.ButtonStyle, GUILayout.Height(28f)))
            {
                _fullscreen = true;
            }
            GUILayout.Space(8f);
            if (GUILayout.Button(UITheme.T("WINDOWED", "پنجره‌ای"), !_fullscreen ? UITheme.PrimaryButtonStyle : UITheme.ButtonStyle, GUILayout.Height(28f)))
            {
                _fullscreen = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);

            // 6. HUD Scaling
            GUILayout.Label(UITheme.T(
                $"<b>Interface Scale:</b> <color=#{goldHex}>{_hudScale:F2}x</color>",
                $"<b>مقیاس رابط کاربری:</b> <color=#{goldHex}>{_hudScale:F2}x</color>"), UITheme.SubHeaderStyle);
            _hudScale = GUILayout.HorizontalSlider(_hudScale, 0.75f, 1.25f);

            GUILayout.EndArea();
        }

        private void DrawControlsTab(Rect bodyArea, bool isFa)
        {
            _groupHeaderStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_groupHeaderStyle);
            _groupHeaderStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            _rowLabelStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_rowLabelStyle);
            _rowLabelStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            _statusStyle ??= new GUIStyle(UITheme.BodyMutedStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            UITheme.EnsureFont(_statusStyle);
            _statusStyle.alignment = TextAnchor.MiddleCenter;

            // Top bar: brief hint + Reset Defaults button
            Rect infoRect = new Rect(bodyArea.x, bodyArea.y, bodyArea.width - 170f, 28f);
            string topInfo = _listeningAction.HasValue
                ? UITheme.T(
                    $"Press new key/mouse button for '{InputBindings.GetActionDisplayName(_listeningAction.Value, false)}'  (ESC cancels)",
                    $"کلید یا دکمه ماوس جدید برای «{InputBindings.GetActionDisplayName(_listeningAction.Value, true)}» را بزنید (ESC لغو)")
                : (!string.IsNullOrEmpty(_rebindStatusText)
                    ? UITheme.Shape(_rebindStatusText)
                    : UITheme.T(
                        "Click any key badge to rebind. Duplicate keys swap automatically.",
                        "روی هر کلید کلیک کنید تا تغییرش دهید. کلید تکراری خودکار جابه‌جا می‌شود."));
            _statusStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _statusStyle.normal.textColor = _listeningAction.HasValue
                ? UITheme.BrassHighlight
                : (!string.IsNullOrEmpty(_rebindStatusText) ? UITheme.PeacockTeal : UITheme.TextMuted);
            GUI.Label(infoRect, topInfo, _statusStyle);

            Rect resetRect = new Rect(bodyArea.xMax - 162f, bodyArea.y, 162f, 28f);
            if (GUI.Button(resetRect, UITheme.T("RESET DEFAULTS", "بازگردانی پیش‌فرض"), UITheme.CompactButtonStyle))
            {
                CancelCapture();
                InputBindings.ResetToDefaults();
                AudioManager.Instance?.PlayPaperRustle();
                _rebindStatusText = isFa ? "تمام کلیدها به حالت پیش‌فرض بازگشت." : "All controls restored to defaults.";
                _rebindStatusTimer = 3.0f;
            }

            Rect scrollArea = new Rect(bodyArea.x, bodyArea.y + 34f, bodyArea.width, bodyArea.height - 38f);
            GUILayout.BeginArea(scrollArea);
            _controlsScroll = GUILayout.BeginScrollView(_controlsScroll);

            DrawControlGroup(UITheme.T("MOVEMENT", "حرکت"), InputBindings.MovementActions, isFa);
            GUILayout.Space(8f);
            DrawControlGroup(UITheme.T("INTERACTION", "تعامل"), InputBindings.InteractionActions, isFa);
            GUILayout.Space(8f);
            DrawControlGroup(UITheme.T("DETECTIVE TOOLS & MENUS", "ابزارهای کارآگاه و منوها"), InputBindings.ToolActions, isFa);

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawControlGroup(string header, ControlAction[] actions, bool isFa)
        {
            GUILayout.Label(header, _groupHeaderStyle, GUILayout.Height(20f));
            for (int i = 0; i < actions.Length; i++)
            {
                ControlAction act = actions[i];
                bool isListening = _listeningAction.HasValue && _listeningAction.Value == act;

                Rect rowRect = GUILayoutUtility.GetRect(10f, 32f, GUILayout.ExpandWidth(true));
                UITheme.DrawSolidRect(rowRect, isListening
                    ? new Color(0.18f, 0.16f, 0.08f, 0.96f)
                    : new Color(0.07f, 0.10f, 0.15f, 0.88f));
                UITheme.DrawBorder(rowRect, isListening
                    ? UITheme.BrassHighlight
                    : new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.25f), 1f);

                float badgeW = 166f;
                Rect labelRect = isFa
                    ? new Rect(rowRect.x + badgeW + 14f, rowRect.y + 2f, rowRect.width - badgeW - 24f, rowRect.height - 4f)
                    : new Rect(rowRect.x + 12f, rowRect.y + 2f, rowRect.width - badgeW - 24f, rowRect.height - 4f);
                Rect keyBtnRect = isFa
                    ? new Rect(rowRect.x + 6f, rowRect.y + 3f, badgeW, rowRect.height - 6f)
                    : new Rect(rowRect.xMax - badgeW - 6f, rowRect.y + 3f, badgeW, rowRect.height - 6f);

                GUI.Label(labelRect, UITheme.Shape(InputBindings.GetActionDisplayName(act, isFa)), _rowLabelStyle);

                string btnText = isListening
                    ? UITheme.T("PRESS KEY... [ESC]", "کلید جدید... [ESC]")
                    : InputBindings.GetBracketTag(act);

                if (GUI.Button(keyBtnRect, btnText, isListening ? UITheme.CompactPrimaryButtonStyle : UITheme.CompactButtonStyle))
                {
                    if (isListening)
                    {
                        CancelCapture();
                    }
                    else
                    {
                        StartCapture(act);
                    }
                }

                GUILayout.Space(3f);
            }
        }
    }
}
