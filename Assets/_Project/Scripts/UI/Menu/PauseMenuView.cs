using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.NPC;
using TomorrowsCrime.Player;
using TomorrowsCrime.Procedural.Core;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Intro;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Menu
{
    /// <summary>
    /// AAA Two-Column Pause & Investigation Command Hub for Tomorrow's Crime.
    /// Features live case telemetry (clock, floor/room, 4 Cluedo pillars, clue & alibi counts),
    /// quick bilingual language toggle (English / فارسی), quick audio sliders, detective controls strip,
    /// direct shortcuts to Case Dossier & Partner Arthur, and full simulation pause safety.
    /// </summary>
    public class PauseMenuView : MonoBehaviour
    {
        private GUIStyle _noticeStyle;
        private GUIStyle _cardHeadStyle;
        private GUIStyle _statLabelStyle;
        private GUIStyle _statValStyle;
        private GUIStyle _pillarBadgeStyle;
        private GUIStyle _ctrlStyle;
        private GUIStyle _faBtnStyle;
        private GUIStyle _faBtnPrimaryStyle;
        private bool _audioSettingsDirty;

        private void Update()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.PauseMenu) return;
            if (StoryIntroVideoController.IsPlayingIntro) return;

            if (Input.GetKeyDown(KeyCode.R))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.TriggerLoopResetFromMenu();
            }
        }

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.PauseMenu) return;
            if (StoryIntroVideoController.IsPlayingIntro) return;

            UITheme.ApplySkinFonts();
            float scale = Screen.height < 640f ? Mathf.Clamp(Screen.height / 640f, 0.48f, 1f) : 1f;
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;
            var prevMatrix = GUI.matrix;
            if (scale < 0.999f)
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            }

            bool isFa = LocalizationManager.IsPersian;

            // Deep atmospheric theater overlay
            UITheme.DrawSolidRect(new Rect(0, 0, vw, vh), new Color(0.025f, 0.04f, 0.07f, 0.88f));

            bool twoCol = vw >= 820f;
            float panelW = twoCol ? Mathf.Min(860f, vw - 48f) : Mathf.Min(460f, vw - 40f);
            float panelH = Mathf.Min(568f, vh - 40f);
            float x = (vw - panelW) * 0.5f;
            float y = (vh - panelH) * 0.5f;
            Rect panelRect = new Rect(x, y, panelW, panelH);

            UITheme.DrawShadow(panelRect, 10f, 0.65f);
            UITheme.DrawSolidRect(panelRect, new Color(0.038f, 0.062f, 0.102f, 0.96f));
            UITheme.DrawOrnateFrame(panelRect, UITheme.PolishedBrass, UITheme.BrassHighlight, 2f);
            UITheme.DrawSolidRect(new Rect(x, y + 18f, 4.5f, panelH - 36f), UITheme.PolishedBrass);

            // Top Header Plaque with Wax Seal & Instant Language Pill
            Rect headerRect = new Rect(x + 18f, y + 14f, panelW - 36f, 56f);
            UITheme.DrawSolidRect(headerRect, UITheme.ObsidianSurface);
            UITheme.DrawBorder(headerRect, UITheme.PolishedBrass, 1.5f);

            UITheme.DrawWaxSeal(new Rect(headerRect.x + 10f, headerRect.y + 8f, 40f, 40f));

            Rect titleRect = new Rect(headerRect.x + 60f, headerRect.y + 6f, headerRect.width - 266f, 26f);
            Rect subRect = new Rect(headerRect.x + 60f, headerRect.y + 31f, headerRect.width - 266f, 18f);
            GUI.Label(titleRect, UITheme.T("INVESTIGATION PAUSED", "توقف موقت پرونده"), UITheme.TitleStyle);
            GUI.Label(subRect, UITheme.T("MERIDIAN HOUSE  ·  SIMULATION SUSPENDED", "هتل مریدین  ·  زمان پرونده متوقف است"), UITheme.SubHeaderStyle);

            // Quick Bilingual Switcher Pill inside Pause Header
            float langW = 176f;
            Rect langRect = new Rect(headerRect.xMax - langW - 12f, headerRect.y + 14f, langW, 28f);
            UITheme.DrawSolidRect(langRect, new Color(0.04f, 0.06f, 0.10f, 0.95f));
            UITheme.DrawBorder(langRect, UITheme.PolishedBrass, 1.1f);
            float halfL = (langW - 4f) * 0.5f;
            if (GUI.Button(new Rect(langRect.x + 2f, langRect.y + 2f, halfL, 24f), "ENGLISH",
                !isFa ? UITheme.CompactPrimaryButtonStyle : UITheme.CompactButtonStyle))
            {
                if (isFa) { LocalizationManager.SetLanguage(GameLanguage.English); AudioManager.Instance?.PlayPaperRustle(); }
            }
            GUIStyle faPauseStyle;
            if (isFa)
            {
                _faBtnPrimaryStyle ??= new GUIStyle(UITheme.CompactPrimaryButtonStyle);
                faPauseStyle = _faBtnPrimaryStyle;
            }
            else
            {
                _faBtnStyle ??= new GUIStyle(UITheme.CompactButtonStyle);
                faPauseStyle = _faBtnStyle;
            }
            UITheme.EnsureFontForText(faPauseStyle, "فارسی");
            if (GUI.Button(new Rect(langRect.x + 2f + halfL, langRect.y + 2f, halfL, 24f), PersianTextShaper.Shape("فارسی"),
                faPauseStyle))
            {
                if (!isFa) { LocalizationManager.SetLanguage(GameLanguage.Persian); AudioManager.Instance?.PlayPaperRustle(); }
            }

            UITheme.DrawArtDecoDivider(new Rect(x + 28f, y + 76f, panelW - 56f, 6f), UITheme.PolishedBrass);

            // Content Area
            float contentTop = y + 90f;
            float contentH = panelH - 126f;

            if (twoCol)
            {
                float leftW = panelW * 0.44f - 24f;
                float rightW = panelW - leftW - 64f;
                DrawCommandColumn(new Rect(x + 24f, contentTop, leftW, contentH), uiMgr);
                DrawCaseStatusColumn(new Rect(x + 40f + leftW, contentTop, rightW, contentH), isFa);
            }
            else
            {
                DrawCommandColumn(new Rect(x + 24f, contentTop, panelW - 48f, contentH), uiMgr);
            }

            // Bottom Persistence Guarantee Notice
            Rect noticeRect = new Rect(x + 20f, y + panelH - 30f, panelW - 40f, 22f);
            _noticeStyle ??= new GUIStyle(UITheme.BodyMutedStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                normal = { textColor = UITheme.TextMuted }
            };
            UITheme.EnsureFont(_noticeStyle);
            _noticeStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(noticeRect, UITheme.T(
                "<i>Your discovered clues and witness statements remain safely cataloged in your Case Dossier.</i>",
                "تمام سرنخ‌ها و اظهارات ثبت‌شده شما به صورت امن در پرونده کارآگاهی حفظ می‌شوند."), _noticeStyle);

            GUI.matrix = prevMatrix;
        }

        private void DrawCommandColumn(Rect rect, UIManager uiMgr)
        {
            float curY = rect.y;
            float w = rect.width;
            float btnH = 40f;
            float gap = 8f;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH + 4f),
                UITheme.T("RESUME INVESTIGATION  [ESC]", "ادامه تحقیقات  [ESC]"), isPrimary: true))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.SetState(UIState.InGameHUD);
            }
            curY += btnH + gap + 4f;

            string dossierTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);
            string arthurTag = InputBindings.GetBracketTag(ControlAction.AskArthur);

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T($"OPEN CASE DOSSIER  {dossierTag}", $"باز کردن پرونده و سرنخ‌ها  {dossierTag}"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.SetState(UIState.InvestigationNotebook);
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T($"CONSULT PARTNER ARTHUR  {arthurTag}", $"مشورت با دستیار آرتور  {arthurTag}"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                var partner = DetectiveAssistantCompanion.Instance;
                var npc = partner != null ? partner.GetComponent<NPCController>() : null;
                if (npc != null)
                {
                    uiMgr.ShowDialogueModal(npc);
                }
                else
                {
                    uiMgr.SetState(UIState.InGameHUD);
                }
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T("RESTART 20-MIN ROUND  [R]", "شروع مجدد نوبت ۲۰ دقیقه‌ای"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.TriggerLoopResetFromMenu();
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T("WATCH STORY INTRO", "تماشای ویدیوی آغازین"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                StoryIntroVideoController.PlayStoryIntro(null, forceReplay: true);
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T("SETTINGS, AUDIO & CONTROLS", "تنظیمات، گرافیک و کنترل‌ها"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.SetState(UIState.SettingsMenu);
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T("RETURN TO START MENU", "بازگشت به منوی اصلی"), isPrimary: false))
            {
                AudioManager.Instance?.PlayPaperRustle();
                uiMgr.SetState(UIState.MainMenu);
            }
            curY += btnH + gap;

            if (UITheme.DrawLuxeButton(new Rect(rect.x, curY, w, btnH),
                UITheme.T("QUIT TO DESKTOP", "خروج از بازی"), isPrimary: false))
            {
                Application.Quit();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif
            }
        }

        private void DrawCaseStatusColumn(Rect rect, bool isFa)
        {
            _cardHeadStyle ??= new GUIStyle(UITheme.SubHeaderStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_cardHeadStyle);
            _cardHeadStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            _statLabelStyle ??= new GUIStyle(UITheme.BodyMutedStyle) { fontSize = 11 };
            UITheme.EnsureFont(_statLabelStyle);
            _statLabelStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            _statValStyle ??= new GUIStyle(UITheme.BodyStyle) { fontSize = 13, fontStyle = FontStyle.Bold };
            UITheme.EnsureFont(_statValStyle);
            _statValStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;

            float y = rect.y;
            float w = rect.width;

            // --- CARD 1: LIVE CASE TELEMETRY & 4 CLUEDO PILLARS ---
            Rect statusCard = new Rect(rect.x, y, w, 214f);
            UITheme.DrawSolidRect(statusCard, UITheme.ObsidianSurface);
            UITheme.DrawBorder(statusCard, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.55f), 1.2f);

            float cx = statusCard.x + 14f;
            float cy = statusCard.y + 10f;
            float cw = statusCard.width - 28f;

            GUI.Label(new Rect(cx, cy, cw, 22f), UITheme.T("ACTIVE CASE STATUS", "وضعیت فعلی پرونده"), _cardHeadStyle);
            cy += 24f;

            var sim = SimulationManager.Instance;
            float rem = sim != null && sim.Clock != null ? sim.Clock.RemainingSeconds : 1200f;
            string timeStr = $"{(int)(rem / 60f):D2}:{(int)(rem % 60f):D2}";
            var player = FindAnyObjectByType<PlayerController>();
            string roomName = player != null && !string.IsNullOrEmpty(player.CurrentRoomName) ? player.CurrentRoomName : "Grand Lobby";
            string roomLocalized = isFa ? LocalizationManager.TranslateRoomName(roomName) : roomName;
            var snap = CaseGuidanceService.EvaluateProgress();
            var session = GameSessionManager.Instance;
            string seed = session != null ? session.ActiveSeedCode : "TC-1A2B3C4D";

            // 2x2 Telemetry Grid
            float half = (cw - 8f) * 0.5f;
            DrawStatBox(new Rect(cx, cy, half, 42f), UITheme.T("TIME REMAINING", "زمان باقی‌مانده"), timeStr, rem <= 180f ? UITheme.StatusOrange : UITheme.BrassHighlight, isFa);
            DrawStatBox(new Rect(cx + half + 8f, cy, half, 42f), UITheme.T("CURRENT LOCATION", "موقعیت فعلی"), UITheme.Shape(roomLocalized), UITheme.TextIvory, isFa);
            cy += 48f;
            DrawStatBox(new Rect(cx, cy, half, 42f), UITheme.T("CLUES & ALIBIS", "سرنخ‌ها و بازجویی‌ها"),
                UITheme.T($"{snap.EvidenceDiscovered} Clues  ·  {snap.SuspectsQuestioned} Alibis", $"{snap.EvidenceDiscovered} سرنخ  ·  {snap.SuspectsQuestioned} مظنون"), UITheme.TextIvory, isFa);
            DrawStatBox(new Rect(cx + half + 8f, cy, half, 42f), UITheme.T("CASE SEED", "کد پرونده"), seed, UITheme.TextGold, isFa);
            cy += 50f;

            // 4 Cluedo Pillar Chips
            _pillarBadgeStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            UITheme.EnsureFont(_pillarBadgeStyle);
            _pillarBadgeStyle.alignment = TextAnchor.MiddleCenter;

            (string en, string fa, bool done)[] pillars =
            {
                ("Crime Scene", "صحنه جرم", snap.HasCrimeSceneLead),
                ("Weapon Trail", "سلاح قتل", snap.HasWeaponLead),
                ("Motive / Key", "انگیزه / کلید", snap.HasAccessOrMotiveLead),
                ("Alibis (3+)", "بازجویی (+3)", snap.HasSufficientAlibis)
            };
            float pW = (cw - 12f) * 0.25f;
            for (int i = 0; i < 4; i++)
            {
                Rect pr = new Rect(cx + i * (pW + 4f), cy, pW, 28f);
                Color bg = pillars[i].done ? new Color(0.11f, 0.30f, 0.20f, 0.95f) : new Color(0.08f, 0.10f, 0.14f, 0.92f);
                Color bd = pillars[i].done ? UITheme.BrassHighlight : new Color(0.45f, 0.48f, 0.52f, 0.40f);
                UITheme.DrawSolidRect(pr, bg);
                UITheme.DrawBorder(pr, bd, 1.1f);
                _pillarBadgeStyle.normal.textColor = pillars[i].done ? UITheme.BrassHighlight : UITheme.TextMuted;
                string mark = pillars[i].done ? "+ " : "· ";
                GUI.Label(pr, UITheme.T(mark + pillars[i].en, mark + pillars[i].fa), _pillarBadgeStyle);
            }

            y = statusCard.yMax + 12f;

            // --- CARD 2: QUICK AUDIO CONTROLS ---
            Rect audioCard = new Rect(rect.x, y, w, 108f);
            UITheme.DrawSolidRect(audioCard, UITheme.ObsidianSurface);
            UITheme.DrawBorder(audioCard, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f), 1.1f);

            var sm = GameSettingsManager.Instance;
            float masterVol = sm != null ? sm.MasterVolume : AudioListener.volume;
            float voiceVol = sm != null ? sm.VoiceVolume : NPCTextToSpeechService.VoiceVolume;

            float ay = audioCard.y + 8f;
            GUI.Label(new Rect(cx, ay, cw, 20f), UITheme.T("QUICK AUDIO MIX", "تنظیم سریع صدا"), _cardHeadStyle);
            ay += 24f;

            GUI.Label(new Rect(cx, ay, cw, 18f),
                UITheme.T($"Master Volume: {Mathf.RoundToInt(masterVol * 100f)}%", $"صدای کل بازی: {Mathf.RoundToInt(masterVol * 100f)}%"), _statLabelStyle);
            float newMaster = GUI.HorizontalSlider(new Rect(cx, ay + 19f, cw, 16f), masterVol, 0f, 1f);
            if (Mathf.Abs(newMaster - masterVol) > 0.002f && sm != null)
            {
                sm.SetMasterVolume(newMaster);
                _audioSettingsDirty = true;
            }
            ay += 38f;

            GUI.Label(new Rect(cx, ay, cw, 18f),
                UITheme.T($"Character Voices: {Mathf.RoundToInt(voiceVol * 100f)}%", $"صدای دیالوگ شخصیت‌ها: {Mathf.RoundToInt(voiceVol * 100f)}%"), _statLabelStyle);
            float newVoice = GUI.HorizontalSlider(new Rect(cx, ay + 19f, cw, 16f), voiceVol, 0f, 1f);
            if (Mathf.Abs(newVoice - voiceVol) > 0.002f && sm != null)
            {
                sm.SetVoiceVolume(newVoice);
                _audioSettingsDirty = true;
            }

            if (_audioSettingsDirty && sm != null && Event.current != null && Event.current.type == EventType.MouseUp)
            {
                sm.SaveSettings();
                _audioSettingsDirty = false;
            }

            y = audioCard.yMax + 12f;

            // --- CARD 3: QUICK CONTROLS REFERENCE ---
            float ctrlH = Mathf.Max(80f, rect.yMax - y);
            Rect ctrlCard = new Rect(rect.x, y, w, ctrlH);
            UITheme.DrawSolidRect(ctrlCard, UITheme.ObsidianSurface);
            UITheme.DrawBorder(ctrlCard, new Color(UITheme.PeacockTeal.r, UITheme.PeacockTeal.g, UITheme.PeacockTeal.b, 0.55f), 1.1f);

            GUI.Label(new Rect(cx, ctrlCard.y + 8f, cw - 108f, 20f), UITheme.T("DETECTIVE SHORTCUTS", "کلیدهای سریع کارآگاه"), _cardHeadStyle);
            if (GUI.Button(new Rect(ctrlCard.xMax - 110f, ctrlCard.y + 6f, 98f, 22f),
                UITheme.T("REBIND", "تغییر کلیدها"), UITheme.CompactPrimaryButtonStyle))
            {
                AudioManager.Instance?.PlayPaperRustle();
                SettingsMenuView.RequestControlsTabOnNextOpen();
                UIManager.Instance?.SetState(UIState.SettingsMenu);
            }
            _ctrlStyle ??= new GUIStyle(UITheme.BodyMutedStyle)
            {
                fontSize = 11,
                wordWrap = true,
                richText = true
            };
            UITheme.EnsureFont(_ctrlStyle);
            _ctrlStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

            string eTag = InputBindings.GetBracketTag(ControlAction.Interact);
            string kTag = InputBindings.GetBracketTag(ControlAction.KnockDoor);
            string fTag = InputBindings.GetBracketTag(ControlAction.Flashlight);
            string mTag = InputBindings.GetBracketTag(ControlAction.Magnifier);
            string tTag = InputBindings.GetBracketTag(ControlAction.PocketWatch);
            string hTag = InputBindings.GetBracketTag(ControlAction.AskArthur);
            string tabTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);

            string cheatsheet = UITheme.T(
                $"<color=#F5D973>{eTag}</color> Interact / Question   ·   <color=#F5D973>{kTag}</color> Knock on Door\n<color=#F5D973>{fTag}</color> Brass Flashlight   ·   <color=#F5D973>{mTag}</color> Magnifying Glass\n<color=#F5D973>{tTag}</color> Pocket Watch   ·   <color=#F5D973>{hTag}</color> Ask Arthur   ·   <color=#F5D973>{tabTag}</color> Dossier",
                $"<color=#F5D973>{eTag}</color> تعامل و گفت‌وگو   ·   <color=#F5D973>{kTag}</color> در زدن روی در\n<color=#F5D973>{fTag}</color> چراغ‌قوه برنجی   ·   <color=#F5D973>{mTag}</color> ذره‌بین کارآگاهی\n<color=#F5D973>{tTag}</color> ساعت جیبی   ·   <color=#F5D973>{hTag}</color> دستیار آرتور   ·   <color=#F5D973>{tabTag}</color> پرونده");
            GUI.Label(new Rect(cx, ctrlCard.y + 30f, cw, ctrlH - 36f), cheatsheet, _ctrlStyle);
        }

        private void DrawStatBox(Rect r, string label, string val, Color valColor, bool isFa)
        {
            UITheme.DrawSolidRect(r, new Color(0.07f, 0.095f, 0.14f, 0.92f));
            UITheme.DrawBorder(r, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.25f), 1f);
            GUI.Label(new Rect(r.x + 8f, r.y + 2f, r.width - 16f, 16f), label, _statLabelStyle);
            _statValStyle.normal.textColor = valColor;
            GUI.Label(new Rect(r.x + 8f, r.y + 18f, r.width - 16f, 20f), val, _statValStyle);
        }
    }
}
