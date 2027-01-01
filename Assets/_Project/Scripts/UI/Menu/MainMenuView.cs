using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Procedural.Core;
using TomorrowsCrime.Settings;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Intro;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Menu
{
    /// <summary>
    /// AAA 1928 Art Deco Start Menu for Tomorrow's Crime (Meridian House).
    /// Features:
    /// - Fullscreen Meridian House nocturnal key art with subtle breathing drift & golden dust motes
    /// - Top cinema bar with instant live Bilingual Switcher (English / فارسی)
    /// - Asymmetric editorial command rail with Begin/Continue, New Random Case, Story Intro,
    ///   Field Guide & Controls, Settings, and Exit
    /// - Right-hand Scotland Yard Case Dossier Preview Card (or interactive Field Controls Manual)
    /// </summary>
    public class MainMenuView : MonoBehaviour
    {
        private Texture2D _heroArt;
        private bool _heroArtChecked;
        private bool _showFieldGuide;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _narrStyle;
        private GUIStyle _footStyle;
        private GUIStyle _topTagStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardBodyStyle;
        private GUIStyle _keyBadgeStyle;
        private GUIStyle _pillarStyle;
        private GUIStyle _faBtnStyle;
        private GUIStyle _faBtnPrimaryStyle;

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.MainMenu) return;
            if (StoryIntroVideoController.IsPlayingIntro) return;

            UITheme.ApplySkinFonts();
            GUI.depth = -100;

            if (!_heroArtChecked)
            {
                _heroArt = Resources.Load<Texture2D>("UI/Art/Menu_MeridianHouse_Hero");
                _heroArtChecked = true;
            }

            // Responsive virtual-height scaling so nothing clips even in compact docked Game views
            float scale = Screen.height < 640f ? Mathf.Clamp(Screen.height / 640f, 0.48f, 1f) : 1f;
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;
            var prevMatrix = GUI.matrix;
            if (scale < 0.999f)
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            }

            bool isFa = LocalizationManager.IsPersian;

            // 1. Fullscreen Key Art Backdrop with subtle cinematic drift + noir gradient shading
            DrawAnimatedBackdrop(vw, vh);

            // 2. Art Deco Perimeter Frame & Top Utility Header Bar
            UITheme.DrawOrnateFrame(new Rect(14f, 14f, vw - 28f, vh - 28f),
                new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.40f),
                UITheme.PolishedBrass, 1.25f);

            DrawTopUtilityBar(vw, isFa);

            // 3. Asymmetric Editorial Command Column + Right Dispatch / Controls Panel
            var session = GameSessionManager.Instance ?? FindAnyObjectByType<GameSessionManager>();
            string seedCode = session != null ? session.ActiveSeedCode : "TC-1A2B3C4D";
            int solvedCount = CaseAccusationService.CasesSolvedCount;
            bool hasActiveProgress = session != null && session.HasEnteredGameplayOnce;

            bool wideLayout = vw >= 900f;
            float menuWidth = Mathf.Clamp(vw * 0.35f, 390f, 448f);
            float menuHeight = Mathf.Min(612f, vh - 72f);
            float menuX = wideLayout ? 46f : (vw - menuWidth) * 0.5f;
            float menuY = 54f + (vh - 68f - menuHeight) * 0.5f;

            DrawCommandColumn(new Rect(menuX, menuY, menuWidth, menuHeight), uiMgr, session, seedCode, solvedCount, hasActiveProgress, isFa);

            if (wideLayout)
            {
                float rightW = Mathf.Clamp(vw - menuX - menuWidth - 96f, 340f, 460f);
                float rightH = _showFieldGuide ? Mathf.Min(500f, vh - 120f) : 340f;
                float rightX = vw - rightW - 46f;
                float rightY = vh - rightH - 44f;
                DrawRightContextCard(new Rect(rightX, rightY, rightW, rightH), session, seedCode, solvedCount, isFa);
            }

            GUI.matrix = prevMatrix;
        }

        private void DrawAnimatedBackdrop(float vw, float vh)
        {
            Rect full = new Rect(0, 0, vw, vh);
            UITheme.DrawSolidRect(full, UITheme.MeridianMidnight);

            if (_heroArt != null)
            {
                // Subtle living Ken-Burns pan so the title screen feels alive
                float t = Time.unscaledTime * 0.16f;
                float padX = 24f;
                float padY = 14f;
                float ox = Mathf.Sin(t) * 14f;
                float oy = Mathf.Cos(t * 0.7f) * 8f;
                Rect artRect = new Rect(-padX + ox, -padY + oy, vw + padX * 2f, vh + padY * 2f);
                GUI.DrawTexture(artRect, _heroArt, ScaleMode.ScaleAndCrop);
            }

            // Layered atmospheric vignette (darker on left command rail & top bar, open chandelier center)
            UITheme.DrawSolidRect(full, new Color(0.02f, 0.03f, 0.06f, 0.34f));
            UITheme.DrawSolidRect(new Rect(0, 0, vw * 0.44f, vh), new Color(0.015f, 0.025f, 0.05f, 0.42f));
            UITheme.DrawSolidRect(new Rect(0, 0, vw, 58f), new Color(0.01f, 0.02f, 0.04f, 0.65f));
            UITheme.DrawSolidRect(new Rect(0, vh - 46f, vw, 46f), new Color(0.01f, 0.02f, 0.04f, 0.58f));

            // Drifting golden Art Deco chandelier light motes
            float now = Time.unscaledTime;
            for (int i = 0; i < 24; i++)
            {
                float seed = i * 37.13f;
                float px = ((seed * 41.7f + now * (5.5f + (i % 4) * 2.2f)) % (vw - 60f)) + 30f;
                float py = ((seed * 23.9f + Mathf.Sin(now * 0.6f + i) * 22f + now * 4.5f) % (vh - 80f)) + 40f;
                float sz = 2f + (i % 3);
                float alpha = 0.12f + 0.22f * Mathf.Abs(Mathf.Sin(now * 1.1f + seed));
                UITheme.DrawSolidRect(new Rect(px, py, sz, sz), new Color(0.96f, 0.85f, 0.45f, alpha));
            }
        }

        private void DrawTopUtilityBar(float vw, bool isFa)
        {
            _topTagStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.86f, 0.78f, 0.56f, 0.92f) }
            };
            UITheme.EnsureFont(_topTagStyle);
            _topTagStyle.alignment = TextAnchor.MiddleLeft;

            string dispatchBadge = UITheme.T(
                "SCOTLAND YARD CASE ARCHIVE  ·  LONDON, 1928",
                "بایگانی پرونده‌های اسکاتلند یارد  ·  لندن، 1928");
            GUI.Label(new Rect(34f, 20f, 440f, 26f), dispatchBadge, _topTagStyle);

            // Live Bilingual Language Switcher Pill on Top-Right (English | فارسی)
            float langW = 196f;
            float langH = 28f;
            Rect langFrame = new Rect(vw - langW - 32f, 19f, langW, langH);
            UITheme.DrawSolidRect(langFrame, new Color(0.04f, 0.06f, 0.10f, 0.92f));
            UITheme.DrawBorder(langFrame, UITheme.PolishedBrass, 1.25f);

            float halfW = (langW - 4f) * 0.5f;
            Rect enBtn = new Rect(langFrame.x + 2f, langFrame.y + 2f, halfW, langH - 4f);
            Rect faBtn = new Rect(langFrame.x + 2f + halfW, langFrame.y + 2f, halfW, langH - 4f);

            if (GUI.Button(enBtn, "ENGLISH", !isFa ? UITheme.CompactPrimaryButtonStyle : UITheme.CompactButtonStyle))
            {
                if (isFa)
                {
                    LocalizationManager.SetLanguage(GameLanguage.English);
                    AudioManager.Instance?.PlayPaperRustle();
                }
            }
            GUIStyle faStyle;
            if (isFa)
            {
                _faBtnPrimaryStyle ??= new GUIStyle(UITheme.CompactPrimaryButtonStyle);
                faStyle = _faBtnPrimaryStyle;
            }
            else
            {
                _faBtnStyle ??= new GUIStyle(UITheme.CompactButtonStyle);
                faStyle = _faBtnStyle;
            }
            UITheme.EnsureFontForText(faStyle, "فارسی");
            if (GUI.Button(faBtn, PersianTextShaper.Shape("فارسی"), faStyle))
            {
                if (!isFa)
                {
                    LocalizationManager.SetLanguage(GameLanguage.Persian);
                    AudioManager.Instance?.PlayPaperRustle();
                }
            }
        }

        private void DrawCommandColumn(
            Rect menuRect, UIManager uiMgr, GameSessionManager session,
            string seedCode, int solvedCount, bool hasActiveProgress, bool isFa)
        {
            float x = menuRect.x;
            float y = menuRect.y;
            float w = menuRect.width;
            float h = menuRect.height;
            float padX = 28f;

            UITheme.DrawShadow(menuRect, 10f, 0.65f);
            UITheme.DrawSolidRect(menuRect, new Color(0.035f, 0.058f, 0.095f, 0.93f));
            UITheme.DrawOrnateFrame(menuRect, UITheme.PolishedBrass, UITheme.BrassHighlight, 2f);
            UITheme.DrawSolidRect(new Rect(x, y + 18f, 4.5f, h - 36f), UITheme.PolishedBrass);

            // Top Wax Seal Emblem
            float curY = y + 20f;
            float sealSize = 68f;
            UITheme.DrawWaxSeal(new Rect(x + (w - sealSize) * 0.5f, curY, sealSize, sealSize));
            curY += sealSize + 8f;

            // Title & Subtitle
            _titleStyle ??= new GUIStyle(UITheme.TitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_titleStyle, isDisplay: true);
            _titleStyle.alignment = TextAnchor.MiddleCenter;
            _titleStyle.fontSize = isFa ? 27 : 26;
            GUI.Label(new Rect(x + 14f, curY, w - 28f, 34f),
                UITheme.T("TOMORROW'S CRIME", "جنایت فردا"), _titleStyle);
            curY += 34f;

            _subStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_subStyle);
            _subStyle.alignment = TextAnchor.MiddleCenter;
            _subStyle.fontSize = isFa ? 12 : 11;
            GUI.Label(new Rect(x + 14f, curY, w - 28f, 20f),
                UITheme.T("MERIDIAN HOUSE  ·  1928 CLUEDO MYSTERY", "هتل مریدین  ·  معمای جنایی 1928"), _subStyle);
            curY += 22f;

            UITheme.DrawArtDecoDivider(new Rect(x + padX + 8f, curY, w - (padX + 8f) * 2f, 6f), UITheme.PolishedBrass);
            curY += 12f;

            // Narrative Hook (disable Unity wordWrap on pre-wrapped RTL Persian text to prevent double-wrapping!)
            _narrStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = new Color(0.90f, 0.88f, 0.82f, 0.94f) }
            };
            UITheme.EnsureFont(_narrStyle);
            _narrStyle.alignment = TextAnchor.MiddleCenter;
            _narrStyle.fontSize = 12;
            _narrStyle.wordWrap = !isFa;
            float hookW = w - (padX - 6f) * 2f;
            int hookWrapChars = Mathf.Clamp(Mathf.FloorToInt(hookW / 9.2f), 26, 40);
            string hookText = UITheme.T(
                "A murder has shattered Meridian House. Inspect the crime scene, interrogate nine suspects, and unmask the killer within twenty minutes.",
                "قتلی مرموز آرامش هتل مریدین را بر هم زده است. صحنه جرم را بررسی کنید، از نه مظنون بازجویی کنید و ظرف بیست دقیقه قاتل را رسوا سازید.",
                wrapChars: hookWrapChars);
            float hookH = Mathf.Max(54f, _narrStyle.CalcHeight(new GUIContent(hookText), hookW) + 10f);
            GUI.Label(new Rect(x + padX - 6f, curY, hookW, hookH), hookText, _narrStyle);
            curY += hookH + 8f;

            // Interactive AAA Command Stack (auto-fit height so footer never overlaps)
            float btnW = w - padX * 2f;
            float btnX = x + padX;
            float footerTop = menuRect.yMax - 34f;
            float availBtnArea = Mathf.Max(200f, footerTop - curY);
            float gap = availBtnArea < 276f ? 6f : 8f;
            float btnH = Mathf.Clamp((availBtnArea - gap * 5f - 2f) / 6f, 32f, 40f);

            string startLabel = hasActiveProgress
                ? UITheme.T("CONTINUE INVESTIGATION", "ادامه پرونده جاری")
                : UITheme.T("BEGIN INVESTIGATION", "شروع تحقیقات پرونده");

            if (UITheme.DrawLuxeButton(new Rect(btnX, curY, btnW, btnH + 2f), startLabel, isPrimary: true))
            {
                AudioManager.Instance?.PlayPaperRustle();
                if (session != null)
                {
                    session.LaunchGameplayFromMenu(startFreshCase: false);
                }
                else
                {
                    uiMgr.SetState(UIState.InGameHUD);
                }
            }
            curY += btnH + gap + 2f;

            if (UITheme.DrawLuxeButton(new Rect(btnX, curY, btnW, btnH),
                UITheme.T("START NEW CASE  [RANDOM SEED]", "شروع پرونده تصادفی جدید"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                if (session != null)
                {
                    session.LaunchGameplayFromMenu(startFreshCase: true);
                }
                else
                {
                    uiMgr.SetState(UIState.InGameHUD);
                }
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(btnX, curY, btnW, btnH),
                UITheme.T("WATCH STORY INTRO", "تماشای ویدیوی سینمایی آغازین"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                StoryIntroVideoController.PlayStoryIntro(null, forceReplay: true);
            }
            curY += btnH + gap;

            string guideBtnLabel = _showFieldGuide
                ? UITheme.T("HIDE FIELD GUIDE & CONTROLS", "بستن راهنما و کنترل‌ها")
                : UITheme.T("FIELD GUIDE & CONTROLS", "راهنمای کارآگاه و کنترل‌ها");
            if (UITheme.DrawLuxeButton(new Rect(btnX, curY, btnW, btnH), guideBtnLabel, isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                _showFieldGuide = !_showFieldGuide;
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(btnX, curY, btnW, btnH),
                UITheme.T("SETTINGS, AUDIO & CONTROLS", "تنظیمات، صدا و کنترل‌ها"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.SetState(UIState.SettingsMenu);
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(btnX, curY, btnW, btnH),
                UITheme.T("EXIT TO DESKTOP", "خروج از بازی"), isPrimary: false))
            {
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            }

            // Footer Bar inside Command Column
            Rect footerRect = new Rect(x + 14f, menuRect.yMax - 28f, w - 28f, 20f);
            _footStyle ??= new GUIStyle(UITheme.BodyMutedStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                normal = { textColor = UITheme.TextMuted }
            };
            UITheme.EnsureFont(_footStyle);
            _footStyle.alignment = TextAnchor.MiddleCenter;
            string goldHex = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);
            string amberHex = ColorUtility.ToHtmlStringRGB(UITheme.StatusAmber);
            string foot = isFa
                ? UITheme.Shape($"کد پرونده: <color=#{goldHex}>{seedCode}</color>  ·  پرونده‌های حل‌شده: <color=#{amberHex}>{solvedCount}</color>")
                : $"CASE SEED <color=#{goldHex}>{seedCode}</color>  ·  SOLVED <color=#{amberHex}>{solvedCount}</color>";
            GUI.Label(footerRect, foot, _footStyle);
        }

        private void DrawRightContextCard(Rect cardRect, GameSessionManager session, string seedCode, int solvedCount, bool isFa)
        {
            UITheme.DrawShadow(cardRect, 8f, 0.55f);
            UITheme.DrawSolidRect(cardRect, new Color(0.035f, 0.055f, 0.09f, 0.88f));
            UITheme.DrawOrnateFrame(cardRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.78f), UITheme.BrassHighlight, 1.5f);

            _cardTitleStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_cardTitleStyle);
            _cardTitleStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            _cardBodyStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 12,
                wordWrap = true,
                richText = true,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_cardBodyStyle);
            _cardBodyStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

            float x = cardRect.x + 20f;
            float y = cardRect.y + 16f;
            float w = cardRect.width - 40f;

            if (_showFieldGuide)
            {
                GUI.Label(new Rect(x, y, w - 134f, 24f),
                    UITheme.T("DETECTIVE FIELD MANUAL & CONTROLS", "راهنمای میدانی کارآگاه و کلیدهای کنترل"), _cardTitleStyle);
                if (GUI.Button(new Rect(x + w - 128f, y, 128f, 24f),
                    UITheme.T("REBIND KEYS", "تغییر کلیدها"), UITheme.CompactPrimaryButtonStyle))
                {
                    AudioManager.Instance?.PlayPaperRustle();
                    SettingsMenuView.RequestControlsTabOnNextOpen();
                    UIManager.Instance?.SetState(UIState.SettingsMenu);
                    return;
                }
                y += 28f;
                UITheme.DrawArtDecoDivider(new Rect(x, y, w, 6f), UITheme.PolishedBrass);
                y += 14f;

                (string key, string en, string fa)[] controls =
                {
                    (InputBindings.GetMoveGroupLabel(), "Walk through hotel floors", "حرکت در طبقات و اتاق‌های هتل"),
                    (InputBindings.GetKeyLabel(ControlAction.Interact), "Interact, inspect clues, question NPCs", "تعامل، بررسی سرنخ و گفت‌وگو"),
                    (InputBindings.GetKeyLabel(ControlAction.KnockDoor), "Knock on closed hotel doors", "در زدن روی درهای بسته"),
                    (InputBindings.GetKeyLabel(ControlAction.Flashlight), "Toggle 1928 Brass Flashlight", "روشن/خاموش کردن چراغ‌قوه برنجی"),
                    (InputBindings.GetKeyLabel(ControlAction.Magnifier), "Hold Brass Magnifying Glass zoom", "نگه داشتن ذره‌بین کارآگاهی"),
                    (InputBindings.GetKeyLabel(ControlAction.PocketWatch), "Check Pocket Watch chronometer", "نگاه به ساعت جیبی و زمان"),
                    (InputBindings.GetKeyLabel(ControlAction.AskArthur), "Call Partner Arthur Finch for advice", "مشورت فوری با دستیار آرتور فینچ"),
                    (InputBindings.GetKeyLabel(ControlAction.CaseDossier), "Open Case Dossier & Accusation Board", "باز کردن پرونده و تابلوی اتهام"),
                    (InputBindings.GetKeyLabel(ControlAction.ToggleLeadsBar), "Show / hide HUD Cluedo leads bar", "نمایش یا مخفی کردن نوار راهنما"),
                    ("ESC", "Pause menu & quick language switch", "منوی توقف و تغییر سریع زبان")
                };

                _keyBadgeStyle ??= new GUIStyle(UITheme.BadgeStyle)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                UITheme.EnsureFont(_keyBadgeStyle);

                float rowH = 32f;
                foreach (var c in controls)
                {
                    if (y + rowH > cardRect.yMax - 16f) break;
                    Rect rowRect = new Rect(x, y, w, rowH - 4f);
                    UITheme.DrawSolidRect(rowRect, new Color(0.08f, 0.11f, 0.16f, 0.72f));
                    float badgeW = Mathf.Clamp(c.key.Length * 7.2f + 16f, 64f, 118f);
                    Rect badgeRect = isFa
                        ? new Rect(rowRect.xMax - badgeW - 4f, rowRect.y + 3f, badgeW, rowRect.height - 6f)
                        : new Rect(rowRect.x + 4f, rowRect.y + 3f, badgeW, rowRect.height - 6f);
                    GUI.Box(badgeRect, c.key, _keyBadgeStyle);

                    Rect descRect = isFa
                        ? new Rect(rowRect.x + 8f, rowRect.y + 4f, rowRect.width - badgeW - 20f, rowRect.height - 6f)
                        : new Rect(badgeRect.xMax + 10f, rowRect.y + 4f, rowRect.width - badgeW - 20f, rowRect.height - 6f);
                    GUI.Label(descRect, UITheme.T(c.en, c.fa), _cardBodyStyle);
                    y += rowH;
                }
                return;
            }

            // Default Right Panel: Scotland Yard Active Case Dispatch Card
            GUI.Label(new Rect(x, y, w, 24f),
                UITheme.T("SCOTLAND YARD DISPATCH  ·  CASE BRIEF", "ابلاغیه اسکاتلند یارد  ·  خلاصه پرونده"), _cardTitleStyle);
            y += 26f;
            UITheme.DrawArtDecoDivider(new Rect(x, y, w, 6f), UITheme.PolishedBrass);
            y += 14f;

            // Partner Arthur Portrait + Welcome Quote
            Texture2D arthurTex = UITheme.LoadCharacterPortrait("npc_assistant_arthur");
            float pSize = 72f;
            Rect pRect = isFa ? new Rect(x + w - pSize, y, pSize, pSize) : new Rect(x, y, pSize, pSize);
            UITheme.DrawFramedPhoto(pRect, arthurTex, UITheme.T("ARTHUR", "آرتور"), isSelected: true);

            Rect quoteRect = isFa
                ? new Rect(x, y + 2f, w - pSize - 12f, pSize)
                : new Rect(pRect.xMax + 12f, y + 2f, w - pSize - 12f, pSize);
            _cardBodyStyle.wordWrap = !isFa;
            int quoteWrap = Mathf.Clamp(Mathf.FloorToInt((w - pSize - 14f) / 9.0f), 22, 34);
            string arthurWelcome = UITheme.T(
                "<color=#F5D973><b>Partner Arthur Finch:</b></color>\n\"Meridian House is sealed, Chief. Four Cluedo pillars stand between us and the killer.\"",
                "<color=#F5D973><b>دستیار آرتور فینچ:</b></color>\n«درهای هتل مریدین بسته شده رئیس. چهار رکن کلیدو میان ما و قاتل قرار دارد.»",
                wrapChars: quoteWrap);
            float quoteH = Mathf.Max(pSize, _cardBodyStyle.CalcHeight(new GUIContent(arthurWelcome), w - pSize - 12f) + 6f);
            quoteRect.height = quoteH;
            GUI.Label(quoteRect, arthurWelcome, _cardBodyStyle);
            _cardBodyStyle.wordWrap = true;
            y += quoteH + 12f;

            // 4 Cluedo Pillars Grid (2x2 visual status badges)
            GUI.Label(new Rect(x, y, w, 20f),
                UITheme.T("FOUR PILLARS OF DEDUCTION", "چهار رکن استنتاج کارآگاهی"), _cardTitleStyle);
            y += 24f;

            _pillarStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_pillarStyle);
            _pillarStyle.alignment = TextAnchor.MiddleCenter;

            string[] pillarsEn = { "1. THE CULPRIT", "2. THE WEAPON", "3. CRIME SCENE", "4. THE MOTIVE" };
            string[] pillarsFa = { "1. هویت قاتل", "2. سلاح قتل", "3. اتاق جرم", "4. انگیزه جنایت" };
            float half = (w - 8f) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Rect pr = new Rect(x + col * (half + 8f), y + row * 34f, half, 28f);
                UITheme.DrawSolidRect(pr, new Color(0.08f, 0.13f, 0.19f, 0.90f));
                UITheme.DrawBorder(pr, new Color(UITheme.PeacockTeal.r, UITheme.PeacockTeal.g, UITheme.PeacockTeal.b, 0.72f), 1.2f);
                GUI.Label(pr, UITheme.T(pillarsEn[i], pillarsFa[i]), _pillarStyle);
            }
            y += 76f;

            // Active Seed Strip + Randomize Seed Pill
            Rect seedRect = new Rect(x, y, w, 34f);
            UITheme.DrawSolidRect(seedRect, new Color(0.07f, 0.09f, 0.14f, 0.92f));
            UITheme.DrawBorder(seedRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f), 1f);

            Rect seedLblRect = new Rect(seedRect.x + 10f, seedRect.y + 6f, w - 120f, 22f);
            string gold = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);
            GUI.Label(seedLblRect,
                isFa ? UITheme.Shape($"کد پرونده: <color=#{gold}><b>{seedCode}</b></color>")
                     : $"SEED: <color=#{gold}><b>{seedCode}</b></color>  ·  20:00",
                _cardBodyStyle);

            Rect rerollRect = new Rect(seedRect.xMax - 102f, seedRect.y + 4f, 96f, 26f);
            if (GUI.Button(rerollRect, UITheme.T("NEW SEED", "کد جدید"), UITheme.CompactButtonStyle))
            {
                AudioManager.Instance?.PlayPaperRustle();
                if (session != null)
                {
                    session.PrepareNewCaseOnMenu();
                }
            }
        }
    }
}
