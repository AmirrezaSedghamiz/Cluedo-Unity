using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Settings;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Menu
{
    /// <summary>
    /// Bilingual Settings & Preferences view (Language, Master & Voice Volume, Mouse Sensitivity,
    /// Graphics Quality, Display Mode, and HUD Scale).
    /// </summary>
    public class SettingsMenuView : MonoBehaviour
    {
        private float _volume;
        private float _voiceVolume;
        private float _sensitivity;
        private int _quality;
        private bool _fullscreen;
        private float _hudScale;
        private bool _isLoaded;

        private void OnEnable()
        {
            LoadFromSettings();
        }

        private void LoadFromSettings()
        {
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

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.SettingsMenu) return;

            if (!_isLoaded) LoadFromSettings();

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

            float width = Mathf.Min(560f, vw - 48f);
            float height = Mathf.Min(600f, vh - 36f);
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
                UITheme.T("INVESTIGATION PREFERENCES", "تنظیمات و زبان بازی"),
                UITheme.T("LANGUAGE  ·  AUDIO  ·  CONTROLS  ·  DISPLAY", "زبان  ·  صدا  ·  کنترل‌ها  ·  نمایش"));
            UITheme.DrawArtDecoDivider(new Rect(x + 34f, y + 72f, width - 68f, 6f), UITheme.PolishedBrass);

            string goldHex = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);

            GUILayout.BeginArea(new Rect(x + 28f, y + 84f, width - 56f, height - 154f));

            // 0. Language Selector (Instant Live Switch)
            GUILayout.Label(UITheme.T("<b>Language:</b>", "<b>زبان نوشتار و صداگذاری:</b>"), UITheme.SubHeaderStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ENGLISH (EN)", !isFa ? UITheme.PrimaryButtonStyle : UITheme.ButtonStyle, GUILayout.Height(30f)))
            {
                LocalizationManager.SetLanguage(GameLanguage.English);
                AudioManager.Instance?.PlayPaperRustle();
            }
            GUILayout.Space(8f);
            if (GUILayout.Button(PersianTextShaper.Shape("فارسی (FA) — نوشتار و دوبله فارسی"), isFa ? UITheme.PrimaryButtonStyle : UITheme.ButtonStyle, GUILayout.Height(30f)))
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
            for (int i = 0; i < Mathf.Min(4, names.Length); i++)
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

            // Footer Actions
            float btnWidth = (width - 66f) * 0.5f;
            float btnY = y + height - 56f;

            Rect btnApply = new Rect(x + 28f, btnY, btnWidth, 42f);
            if (UITheme.DrawLuxeButton(btnApply, UITheme.T("APPLY & SAVE", "ذخیره تنظیمات"), isPrimary: true))
            {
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

            Rect btnCancel = new Rect(x + 38f + btnWidth, btnY, btnWidth, 42f);
            if (UITheme.DrawLuxeButton(btnCancel, UITheme.T("DISCARD  [BACK]", "انصراف و بازگشت"), isPrimary: false))
            {
                LoadFromSettings();
                uiMgr.HandleEscape();
            }

            GUI.matrix = prevMatrix;
        }
    }
}
