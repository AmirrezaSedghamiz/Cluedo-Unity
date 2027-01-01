using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using TomorrowsCrime.Settings;

namespace TomorrowsCrime.Localization
{
    public enum GameLanguage
    {
        English = 0,
        Persian = 1
    }

    /// <summary>
    /// Central Bilingual Localization Service (English / Persian - فارسی) for Tomorrow's Crime.
    /// Persists player preference in PlayerPrefs, fires live hot-switch notifications,
    /// and provides natural, literary 1928 detective Persian translations for all UI screens,
    /// HUD elements, Cluedo pillars, interaction prompts, character names, and spoken dialogue.
    /// </summary>
    public static class LocalizationManager
    {
        private const string PrefLanguageKey = "TC_Settings_Language";

        private static bool _initialized;
        private static GameLanguage _currentLanguage = GameLanguage.English;

        public static event Action<GameLanguage> OnLanguageChanged;

        public static GameLanguage CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return _currentLanguage;
            }
        }

        public static bool IsPersian => CurrentLanguage == GameLanguage.Persian;
        public static bool IsEnglish => CurrentLanguage == GameLanguage.English;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            OnLanguageChanged = null;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            int saved = PlayerPrefs.GetInt(PrefLanguageKey, (int)GameLanguage.English);
            _currentLanguage = saved == (int)GameLanguage.Persian ? GameLanguage.Persian : GameLanguage.English;
        }

        public static void SetLanguage(GameLanguage language)
        {
            EnsureInitialized();
            if (_currentLanguage == language) return;

            _currentLanguage = language;
            PlayerPrefs.SetInt(PrefLanguageKey, (int)language);
            PlayerPrefs.Save();
            PersianTextShaper.ClearCache();
            OnLanguageChanged?.Invoke(language);
        }

        public static void ToggleLanguage()
        {
            SetLanguage(IsPersian ? GameLanguage.English : GameLanguage.Persian);
        }

        /// <summary>
        /// Returns the localized raw string (unshaped) for a key, or chooses directly between en and fa.
        /// </summary>
        public static string Pick(string english, string persian)
        {
            return IsPersian ? persian : english;
        }

        /// <summary>
        /// Returns the display-ready string (automatically shaped for Unity IMGUI when Persian is active).
        /// </summary>
        public static string Display(string english, string persian, int wrapChars = 0)
        {
            return IsPersian ? PersianTextShaper.Shape(persian, wrapChars) : english;
        }

        /// <summary>
        /// Shapes any raw Persian text for Unity IMGUI (passthrough for English).
        /// </summary>
        public static string ShapeIfNeeded(string text, int wrapChars = 0)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (!IsPersian && !PersianTextShaper.ContainsRtl(text)) return text;
            return PersianTextShaper.Shape(text, wrapChars);
        }

        /// <summary>
        /// Translates a known English UI/dialogue/evidence/prompt phrase into Persian when Persian is active.
        /// Keeps English untouched when English is active.
        /// </summary>
        public static string TranslateText(string englishText)
        {
            if (string.IsNullOrEmpty(englishText) || !IsPersian) return englishText ?? string.Empty;

            if (ExactTranslations.TryGetValue(englishText.Trim(), out string exactFa))
            {
                return exactFa;
            }

            // Dynamic prompt & phrase patterns
            string s = englishText.Trim();

            string interactTag = InputBindings.GetBracketTag(ControlAction.Interact);
            string knockTag = InputBindings.GetBracketTag(ControlAction.KnockDoor);
            string grabTag = InputBindings.GetBracketTag(ControlAction.GrabProp);
            string dropLbl = InputBindings.GetKeyLabel(ControlAction.DropProp);
            string jumpLbl = InputBindings.GetKeyLabel(ControlAction.Jump);
            string interactLbl = InputBindings.GetKeyLabel(ControlAction.Interact);
            string fwdLbl = InputBindings.GetKeyLabel(ControlAction.MoveForward);

            // Dynamic secondary / contextual action prompts preserving rebound keys
            if (s.EndsWith("Knock on Door", StringComparison.OrdinalIgnoreCase))
                return $"{knockTag} در زدن روی در";
            if (s.EndsWith("Stand Up", StringComparison.OrdinalIgnoreCase))
            {
                if (s.IndexOf("WASD", StringComparison.OrdinalIgnoreCase) >= 0)
                    return $"[{jumpLbl} / {interactLbl} / WASD] بلند شدن";
                return $"[{jumpLbl} / {interactLbl} / {fwdLbl}] بلند شدن";
            }
            if (s.Contains("Set Down") && s.Contains("Throw"))
                return $"[LMB] پرتاب  •  [RMB / {dropLbl}] زمین گذاشتن  •  [Scroll] فاصله";
            if (s.StartsWith(grabTag + " Pick Up ", StringComparison.OrdinalIgnoreCase))
                return $"{grabTag} برداشتن " + TranslateDynamicTerms(s.Substring((grabTag + " Pick Up ").Length));
            if (s.StartsWith("Pick Up ", StringComparison.OrdinalIgnoreCase))
                return "برداشتن " + TranslateDynamicTerms(s.Substring("Pick Up ".Length));
            if (s.StartsWith("Switch On ", StringComparison.OrdinalIgnoreCase))
                return "روشن کردن " + TranslateDynamicTerms(s.Substring("Switch On ".Length));
            if (s.StartsWith("Switch Off ", StringComparison.OrdinalIgnoreCase))
                return "خاموش کردن " + TranslateDynamicTerms(s.Substring("Switch Off ".Length));
            if (s.StartsWith("Search ", StringComparison.OrdinalIgnoreCase))
                return "جست‌وجو در " + TranslateDynamicTerms(s.Substring("Search ".Length));
            if (s.StartsWith("Try Handle: ", StringComparison.OrdinalIgnoreCase))
                return "امتحان دستگیره: " + TranslateDynamicTerms(s.Substring("Try Handle: ".Length));
            if (s.Contains("bolted shut") && s.Contains("to knock"))
                return $"در قفل است. کارت کلید آن را پیدا کنید یا برای در زدن {knockTag} را بزنید.";
            if (s.Contains("added to your bag") && s.Contains("to unlock"))
                return $"کارت کلید به کیف پرونده اضافه شد. مقابل در قفل {interactTag} را بزنید.";

            // Interaction prompt patterns
            if (s.StartsWith("Question ", StringComparison.OrdinalIgnoreCase))
                return "گفت‌وگو با " + TranslateProperName(s.Substring("Question ".Length));
            if (s.StartsWith("Consult Partner ", StringComparison.OrdinalIgnoreCase))
                return $"مشورت با همکار {TranslateProperName(s.Substring("Consult Partner ".Length).Replace(interactTag, "").Replace("[E]", "").Trim())} {interactTag}";
            if (s.StartsWith("Consult ", StringComparison.OrdinalIgnoreCase))
                return $"مشورت با {TranslateProperName(s.Substring("Consult ".Length).Replace(interactTag, "").Replace("[E]", "").Trim())} {interactTag}";
            if (s.StartsWith("Examine ", StringComparison.OrdinalIgnoreCase))
                return "بررسی " + TranslateDynamicTerms(s.Substring("Examine ".Length));
            if (s.StartsWith("Inspect ", StringComparison.OrdinalIgnoreCase))
                return "بازرسی " + TranslateDynamicTerms(s.Substring("Inspect ".Length));
            if (s.StartsWith("Open ", StringComparison.OrdinalIgnoreCase))
                return "باز کردن " + TranslateDynamicTerms(s.Substring("Open ".Length));
            if (s.StartsWith("Close ", StringComparison.OrdinalIgnoreCase))
                return "بستن " + TranslateDynamicTerms(s.Substring("Close ".Length));
            if (s.StartsWith("Unlock ", StringComparison.OrdinalIgnoreCase))
                return "باز کردن قفل " + TranslateDynamicTerms(s.Substring("Unlock ".Length).Replace("(Using Keycard)", "(با کارت کلید)"));
            if (s.StartsWith("Switch Off ", StringComparison.OrdinalIgnoreCase))
                return "خاموش کردن " + TranslateDynamicTerms(s.Substring("Switch Off ".Length));
            if (s.StartsWith("Switch On ", StringComparison.OrdinalIgnoreCase))
                return "روشن کردن " + TranslateDynamicTerms(s.Substring("Switch On ".Length));
            if (s.StartsWith("Switch Lamp", StringComparison.OrdinalIgnoreCase) || s.StartsWith("Toggle Lamp", StringComparison.OrdinalIgnoreCase))
                return $"روشن/خاموش کردن چراغ {interactTag}";
            if (s.StartsWith("Ring Reception", StringComparison.OrdinalIgnoreCase))
                return $"زدن زنگ پذیرش {interactTag}";
            if (s.StartsWith("Seated in ", StringComparison.OrdinalIgnoreCase))
                return "نشسته روی " + TranslateDynamicTerms(s.Substring("Seated in ".Length));
            if (s.StartsWith("Sit in ", StringComparison.OrdinalIgnoreCase))
                return "نشستن روی " + TranslateDynamicTerms(s.Substring("Sit in ".Length));
            if (s.StartsWith("Sit ", StringComparison.OrdinalIgnoreCase))
                return $"نشستن {interactTag}";
            if (s.Equals("[Space / E / W] Stand Up", StringComparison.OrdinalIgnoreCase) ||
                s.StartsWith("Stand Up", StringComparison.OrdinalIgnoreCase))
                return $"بلند شدن [{jumpLbl} / {interactLbl}]";
            if (s.Equals("Elevator Button", StringComparison.OrdinalIgnoreCase))
                return "دکمه آسانسور";
            if (s.StartsWith("Elevator En Route to Floor ", StringComparison.OrdinalIgnoreCase))
                return "آسانسور در حال حرکت به طبقه " + s.Substring("Elevator En Route to Floor ".Length).TrimEnd('.');
            if (s.StartsWith("Heading to Floor ", StringComparison.OrdinalIgnoreCase))
                return "حرکت به طبقه " + TranslateDynamicTerms(s.Substring("Heading to Floor ".Length));
            if (s.StartsWith("Go to Floor ", StringComparison.OrdinalIgnoreCase))
                return "رفتن به طبقه " + TranslateDynamicTerms(s.Substring("Go to Floor ".Length));
            if (s.StartsWith("Queue Floor ", StringComparison.OrdinalIgnoreCase))
                return "رزرو طبقه " + TranslateDynamicTerms(s.Substring("Queue Floor ".Length));
            if (s.StartsWith("Call Elevator", StringComparison.OrdinalIgnoreCase))
                return $"فراخوانی آسانسور {interactTag}";
            if (s.StartsWith("Press Floor ", StringComparison.OrdinalIgnoreCase))
                return "رفتن به طبقه " + s.Substring("Press Floor ".Length);
            if (s.StartsWith("Floor ", StringComparison.OrdinalIgnoreCase) && s.Contains("Elevator Here"))
                return s.Replace("Floor ", "طبقه ").Replace("• Elevator Here", "• آسانسور اینجاست");
            if (s.StartsWith("Floor ", StringComparison.OrdinalIgnoreCase) && s.Contains("(Current)"))
                return TranslateDynamicTerms(s.Replace("Floor ", "طبقه ").Replace("(Current)", "(فعلی)"));
            if (s.StartsWith("Press E to pick up ", StringComparison.OrdinalIgnoreCase))
                return $"برداشتن {TranslateDynamicTerms(s.Substring("Press E to pick up ".Length))} {interactTag}";
            if (s.StartsWith("Press E to place ", StringComparison.OrdinalIgnoreCase))
                return $"گذاشتن {TranslateDynamicTerms(s.Substring("Press E to place ".Length))} {interactTag}";
            if (s.StartsWith("Pick Up ", StringComparison.OrdinalIgnoreCase))
                return "برداشتن " + TranslateDynamicTerms(s.Substring("Pick Up ".Length));
            if (s.StartsWith("[G] Pick Up ", StringComparison.OrdinalIgnoreCase))
                return "[G] برداشتن " + TranslateDynamicTerms(s.Substring("[G] Pick Up ".Length));
            if (s.StartsWith("Drop [E]", StringComparison.OrdinalIgnoreCase))
                return $"رها کردن {interactTag} | پرتاب [کلیک چپ]";
            if (s.Equals("[K] Knock on Door", StringComparison.OrdinalIgnoreCase))
                return $"{knockTag} در زدن";
            if (s.StartsWith("[LMB] Throw", StringComparison.OrdinalIgnoreCase))
                return "[کلیک چپ] پرتاب • [کلیک راست / Q] زمین گذاشتن • [اسکرول] فاصله";
            if (s.Equals("DOOR UNLOCKED", StringComparison.OrdinalIgnoreCase))
                return "در باز شد";
            if (s.Equals("DOOR LOCKED", StringComparison.OrdinalIgnoreCase))
                return "در قفل است";
            if (s.Equals("DOOR KNOCK", StringComparison.OrdinalIgnoreCase))
                return "تق‌تق در";
            if (s.Equals("RECEPTION BELL", StringComparison.OrdinalIgnoreCase))
                return "زنگ پذیرش";
            if (s.EndsWith(" unlocked using keycard.", StringComparison.OrdinalIgnoreCase))
                return TranslateDynamicTerms(s.Substring(0, s.Length - " unlocked using keycard.".Length)) + " با کارت کلید باز شد.";
            if (s.EndsWith(" is bolted shut. Find its keycard or press [K] to knock.", StringComparison.OrdinalIgnoreCase))
                return $"{TranslateDynamicTerms(s.Substring(0, s.Length - " is bolted shut. Find its keycard or press [K] to knock.".Length))} قفل است. کارت کلید را بیابید یا {knockTag} بزنید.";
            if (s.EndsWith("'s alibi logged in Case Dossier.", StringComparison.OrdinalIgnoreCase))
                return "اظهارات " + TranslateProperName(s.Substring(0, s.Length - "'s alibi logged in Case Dossier.".Length)) + " در پرونده ثبت شد.";
            if (s.StartsWith("Suspicious activity lead logged by ", StringComparison.OrdinalIgnoreCase))
                return "سرنخ فعالیت مشکوک از " + TranslateProperName(s.Substring("Suspicious activity lead logged by ".Length).TrimEnd('.')) + " ثبت شد.";
            int confrontIdx = s.IndexOf(" confronted with ", StringComparison.OrdinalIgnoreCase);
            if (confrontIdx > 0)
                return TranslateProperName(s.Substring(0, confrontIdx)) + " با «" + TranslateDynamicTerms(s.Substring(confrontIdx + " confronted with ".Length).TrimEnd('.')) + "» روبه‌رو شد.";
            if (s.StartsWith("Destination: ", StringComparison.OrdinalIgnoreCase))
                return "مقصد: " + TranslateRoomName(s.Substring("Destination: ".Length));
            if (s.StartsWith("Now at: ", StringComparison.OrdinalIgnoreCase))
                return "موقعیت فعلی: " + TranslateRoomName(s.Substring("Now at: ".Length));

            return TranslateDynamicTerms(s);
        }

        public static string TranslateProperName(string name)
        {
            if (string.IsNullOrEmpty(name) || !IsPersian) return name ?? string.Empty;
            string clean = name.Trim();
            if (NameMap.TryGetValue(clean, out string fa)) return fa;

            string result = clean;
            foreach (var kvp in NameMap)
            {
                if (result.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result = ReplaceCaseInsensitive(result, kvp.Key, kvp.Value);
                }
            }
            return result;
        }

        public static string TranslateRoomName(string room)
        {
            if (string.IsNullOrEmpty(room) || !IsPersian) return room ?? string.Empty;
            string clean = room.Trim();
            if (RoomMap.TryGetValue(clean, out string fa)) return fa;
            foreach (var kvp in RoomMap)
            {
                if (clean.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kvp.Value;
            }
            return TranslateDynamicTerms(clean);
        }

        public static string TranslateWeaponName(string weapon)
        {
            if (string.IsNullOrEmpty(weapon) || !IsPersian) return weapon ?? string.Empty;
            string clean = weapon.Trim();
            if (WeaponMap.TryGetValue(clean, out string fa)) return fa;
            foreach (var kvp in WeaponMap)
            {
                if (clean.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kvp.Value;
            }
            return clean;
        }

        public static string TranslateMotiveName(string motive)
        {
            if (string.IsNullOrEmpty(motive) || !IsPersian) return motive ?? string.Empty;
            string clean = motive.Trim();
            if (MotiveMap.TryGetValue(clean, out string fa)) return fa;
            foreach (var kvp in MotiveMap)
            {
                if (clean.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kvp.Value;
            }
            return clean;
        }

        public static string TranslateCategory(string category)
        {
            if (string.IsNullOrEmpty(category) || !IsPersian) return category ?? string.Empty;
            switch (category.Trim().ToLowerInvariant())
            {
                case "all": return "همه";
                case "forensics":
                case "forensic": return "پزشکی قانونی";
                case "documents":
                case "document": return "اسناد";
                case "keys":
                case "key": return "کلیدها";
                case "weapons":
                case "weapon": return "سلاح‌ها";
                case "tools":
                case "tool": return "ابزارها";
                case "items":
                case "item":
                case "physical clue": return "اشیا";
                default: return category;
            }
        }

        public static string TranslateRole(string role)
        {
            if (string.IsNullOrEmpty(role) || !IsPersian) return role ?? string.Empty;
            string r = role.Trim().ToLowerInvariant();
            if (r.Contains("assistant") || r.Contains("partner")) return "دستیار کارآگاه • اسکاتلند یارد";
            if (r.Contains("police") || r.Contains("officer") || r.Contains("inspector")) return "پلیس متروپولیتن";
            if (r.Contains("concierge")) return "سرپیشخدمت هتل";
            if (r.Contains("receptionist")) return "مسئول پذیرش";
            if (r.Contains("chef")) return "سرآشپز ارشد";
            if (r.Contains("maid") || r.Contains("housekeeping")) return "خدمتکار طبقه";
            if (r.Contains("engineer")) return "مهندس تأسیسات";
            if (r.Contains("manager")) return "مدیر کل هتل";
            if (r.Contains("noble") || r.Contains("lord")) return "اشراف‌زاده مهمان";
            if (r.Contains("society") || r.Contains("madame")) return "بانوی اشرافی";
            if (r.Contains("doctor") || r.Contains("surgeon")) return "پزشک و سم‌شناس";
            if (r.Contains("journalist")) return "روزنامه‌نگار تحقیقی";
            return role;
        }

        public static string TranslateDynamicTerms(string raw)
        {
            if (string.IsNullOrEmpty(raw) || !IsPersian) return raw ?? string.Empty;

            // Translate structured multi-line briefings, parameterized evidence templates,
            // scenario titles, forensic notes, and catalog items FIRST (before partial token replacement).
            string s = TranslateEvidenceNarrative(raw);

            // Replace longer phrases first
            foreach (var kvp in CasePhraseMap)
                s = ReplaceCaseInsensitive(s, kvp.Key, kvp.Value);
            foreach (var kvp in RoomMap)
                s = ReplaceCaseInsensitive(s, kvp.Key, kvp.Value);
            foreach (var kvp in WeaponMap)
                s = ReplaceCaseInsensitive(s, kvp.Key, kvp.Value);
            foreach (var kvp in MotiveMap)
                s = ReplaceCaseInsensitive(s, kvp.Key, kvp.Value);
            foreach (var kvp in NameMap)
                s = ReplaceCaseInsensitive(s, kvp.Key, kvp.Value);

            s = ReplaceCaseInsensitive(s, "Police Dispatch:", "گزارش پلیس:");
            s = ReplaceCaseInsensitive(s, "Victim Body:", "جسد مقتول:");
            s = ReplaceCaseInsensitive(s, "Initial Forensics: Time & Access", "پزشکی قانونی اولیه: زمان و دسترسی");
            s = ReplaceCaseInsensitive(s, "Forensic Trace Sample", "نمونه آثار پزشکی قانونی");
            s = ReplaceCaseInsensitive(s, "Coroner's Preliminary Report", "گزارش اولیه پزشکی قانونی");
            s = ReplaceCaseInsensitive(s, "Room 102 VIP Keycard", "کارت کلید ویژه اتاق 102");
            s = ReplaceCaseInsensitive(s, "Room 102 Gold Keycard", "کارت کلید طلایی اتاق 102");
            s = ReplaceCaseInsensitive(s, "Room 101 Brass Keycard", "کارت کلید برنجی اتاق 101");
            s = ReplaceCaseInsensitive(s, "Room 103 Suite Keycard", "کارت کلید سوئیت اتاق 103");
            s = ReplaceCaseInsensitive(s, "Executive Office Keycard", "کارت کلید دفتر مدیریت");
            s = ReplaceCaseInsensitive(s, "Boiler Room Keycard", "کارت کلید موتورخانه");
            s = ReplaceCaseInsensitive(s, "VIP Keycard", "کارت کلید ویژه");
            s = ReplaceCaseInsensitive(s, "VIP Suite", "سوئیت ویژه");
            s = ReplaceCaseInsensitive(s, "VIP", "ویژه");
            s = ReplaceCaseInsensitive(s, "Brass Keycard", "کارت کلید برنجی");
            s = ReplaceCaseInsensitive(s, "Brass Key", "کلید برنجی");
            s = ReplaceCaseInsensitive(s, "Keycard", "کارت کلید");
            s = ReplaceCaseInsensitive(s, "Locked", "قفل است");
            s = Regex.Replace(s, @"\bDoor\b", "در", RegexOptions.IgnoreCase);
            s = ReplaceCaseInsensitive(s, "Drawer", "کشو");
            s = ReplaceCaseInsensitive(s, "Art Deco Velvet Armchair", "صندلی مخملی آرت‌دکو");
            s = ReplaceCaseInsensitive(s, "Tufted Chesterfield Sofa", "کاناپه چسترفیلد");
            s = ReplaceCaseInsensitive(s, "Art Deco Barstool", "چهارپایه بار آرت‌دکو");
            s = ReplaceCaseInsensitive(s, "Velvet Armchair", "صندلی مخملی");
            s = Regex.Replace(s, @"\bBarstool\b", "چهارپایه بار", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bArmchair\b", "صندلی راحتی", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bSofa\b", "کاناپه", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\bChair\b", "صندلی", RegexOptions.IgnoreCase);
            s = ReplaceCaseInsensitive(s, "Desk Lamp", "چراغ رومیزی");
            s = Regex.Replace(s, @"\bLamp\b", "چراغ", RegexOptions.IgnoreCase);
            s = ReplaceCaseInsensitive(s, "Ground Floor", "طبقه همکف");
            s = ReplaceCaseInsensitive(s, "First Floor", "طبقه اول");
            s = ReplaceCaseInsensitive(s, "Second Floor", "طبقه دوم");
            s = ReplaceCaseInsensitive(s, "Third Floor", "طبقه سوم");
            s = ReplaceCaseInsensitive(s, "West Wing", "بال غربی");
            s = ReplaceCaseInsensitive(s, "East Wing", "بال شرقی");
            s = ReplaceCaseInsensitive(s, "Central Hall", "تالار مرکزی");
            s = ReplaceCaseInsensitive(s, "Detective Arrival", "ورود کارآگاه");
            s = ReplaceCaseInsensitive(s, "Alibi Inquiry", "بررسی حضور در صحنه");
            s = ReplaceCaseInsensitive(s, "Police Briefing", "گزارش پلیس");
            s = ReplaceCaseInsensitive(s, "Forensic Analysis", "تحلیل پزشکی قانونی");
            s = ReplaceCaseInsensitive(s, "Witness Interrogation", "بازجویی از شاهد");
            // Also replace common UI keys/words safely in Persian strings
            if (s.IndexOf("Meridian House", StringComparison.OrdinalIgnoreCase) >= 0)
                s = ReplaceCaseInsensitive(s, "Meridian House", "هتل مریدین");
            if (s.IndexOf("Preliminary forensics confirm", StringComparison.OrdinalIgnoreCase) >= 0)
                s = ReplaceCaseInsensitive(s, "Preliminary forensics confirm", "بررسی‌های اولیه پزشکی قانونی تأیید می‌کند");
            if (s.IndexOf("Case Dossier", StringComparison.OrdinalIgnoreCase) >= 0)
                s = ReplaceCaseInsensitive(s, "Case Dossier", "پرونده کارآگاهی");
            if (s.IndexOf("Room ", StringComparison.OrdinalIgnoreCase) >= 0)
                s = ReplaceCaseInsensitive(s, "Room ", "اتاق ");
            if (s.IndexOf("Suite ", StringComparison.OrdinalIgnoreCase) >= 0)
                s = ReplaceCaseInsensitive(s, "Suite ", "سوئیت ");
            return s;
        }

        /// <summary>
        /// Translates multi-line case briefings, parameterized CrimeSceneBuilder templates,
        /// all 6 CrimeScenarioGenerator narratives, RoomObjectPlacer catalog items, and
        /// recorded observation logs into pure literary Persian.
        /// </summary>
        public static string TranslateEvidenceNarrative(string raw)
        {
            if (string.IsNullOrEmpty(raw) || !IsPersian) return raw ?? string.Empty;

            if (raw.IndexOf('\n') >= 0)
            {
                string[] lines = raw.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    lines[i] = TranslateSingleEvidenceLine(lines[i].TrimEnd('\r'));
                }
                return string.Join("\n", lines);
            }

            return TranslateSingleEvidenceLine(raw);
        }

        private static string TranslateSingleEvidenceLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return line ?? string.Empty;
            string t = line.Trim();

            // Exact match against full evidence/catalog/scenario map
            if (ExactTranslations.TryGetValue(t, out string exact)) return exact;
            if (CasePhraseMap.TryGetValue(t, out string exactCase)) return exactCase;

            // --- MULTI-LINE BRIEFING HEADERS (CrimeSceneBuilder.PrepopulateCrimeSceneFacts) ---
            if (t.StartsWith("CASE BRIEFING:", StringComparison.OrdinalIgnoreCase))
                return "خلاصه پرونده: " + TranslateDynamicTerms(t.Substring("CASE BRIEFING:".Length).Trim());
            if (t.StartsWith("VICTIM:", StringComparison.OrdinalIgnoreCase))
                return "مقتول: " + TranslateDynamicTerms(t.Substring("VICTIM:".Length).Trim());
            if (t.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))
                return "محل وقوع جرم: " + TranslateDynamicTerms(t.Substring("LOCATION:".Length).Trim());
            if (t.StartsWith("PRELIMINARY METHOD:", StringComparison.OrdinalIgnoreCase))
                return "روش احتمالی قتل: " + TranslateDynamicTerms(t.Substring("PRELIMINARY METHOD:".Length).Trim());
            if (t.StartsWith("SCENE NOTES:", StringComparison.OrdinalIgnoreCase))
                return "یادداشت‌های صحنه: " + TranslateDynamicTerms(t.Substring("SCENE NOTES:".Length).Trim());
            if (t.StartsWith("OBJECTIVE:", StringComparison.OrdinalIgnoreCase))
                return "هدف پرونده: " + TranslateDynamicTerms(t.Substring("OBJECTIVE:".Length).Trim());

            // --- PARAMETERIZED EVIDENCE TITLES ---
            if (t.StartsWith("Police Dispatch:", StringComparison.OrdinalIgnoreCase))
                return "گزارش پلیس: " + TranslateProperName(t.Substring("Police Dispatch:".Length).Trim());
            if (t.StartsWith("Victim Body:", StringComparison.OrdinalIgnoreCase))
                return "جسد مقتول: " + TranslateProperName(t.Substring("Victim Body:".Length).Trim());

            // --- PARAMETERIZED CRIME SCENE DESCRIPTIONS (Regex) ---
            // "Initial dispatch log for '<title>' in <room>."
            var m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Initial dispatch log for '(.+?)' in (.+?)\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"گزارش اولیه اعزام پلیس برای پرونده «{TranslateDynamicTerms(m.Groups[1].Value)}» در {TranslateDynamicTerms(m.Groups[2].Value)}.";
            }

            // "Crime occurred around <time>; room required '<key>'."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Crime occurred around ([0-9:]+);\s*room required '(.+?)'\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"زمان تقریبی وقوع جرم حوالی {m.Groups[1].Value} است؛ ورود به اتاق نیازمند «{TranslateDynamicTerms(m.Groups[2].Value)}» بوده است.";
            }

            // "The body of <victim> discovered in <room>."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^The body of (.+?) discovered in (.+?)\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"جسد {TranslateProperName(m.Groups[1].Value)} در {TranslateDynamicTerms(m.Groups[2].Value)} کشف شد.";
            }

            // "Preliminary forensics confirm <victim> was killed in <room>. Entry required access key '<key>'. Three police officers are currently securing the scene."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Preliminary forensics confirm (.+?) was killed in (.+?)\.\s*Entry required access key '(.+?)'\.\s*Three police officers are currently securing the scene\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"بررسی‌های اولیه پزشکی قانونی تأیید می‌کند {TranslateProperName(m.Groups[1].Value)} در {TranslateDynamicTerms(m.Groups[2].Value)} به قتل رسیده است. ورود به اتاق نیازمند «{TranslateDynamicTerms(m.Groups[3].Value)}» بوده است. سه مأمور پلیس در حال حاضر صحنه را ایمن کرده‌اند.";
            }

            // "Coroner inspection of <victim>: Cause of death consistent with <method>. <summary> Estimated time of death: ~<time> into the evening."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Coroner inspection of (.+?):\s*Cause of death consistent with (.+?)\.\s*(.+?)\s*Estimated time of death:\s*~?([0-9:]+) into the evening\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"معاینه پزشکی قانونی {TranslateProperName(m.Groups[1].Value)}: علت مرگ منطبق با {TranslateDynamicTerms(m.Groups[2].Value)} است. {TranslateDynamicTerms(m.Groups[3].Value)} زمان تخمینی مرگ: حدود {m.Groups[4].Value} پس از آغاز شب.";
            }

            // "Preliminary scene notes for <title>."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Preliminary scene notes for (.+?)\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"یادداشت‌های اولیه صحنه جرم برای پرونده «{TranslateDynamicTerms(m.Groups[1].Value)}».";
            }

            // "Preliminary Report (<title>): Victim <victim> found in <room>. Method: <method>. Key/Access required for room: <key>. Officers on scene are conducting perimeter interviews."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Preliminary Report \((.+?)\):\s*Victim (.+?) found in (.+?)\.\s*Method:\s*(.+?)\.\s*Key/Access required for room:\s*(.+?)\.\s*Officers on scene are conducting perimeter interviews\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"گزارش اولیه ({TranslateDynamicTerms(m.Groups[1].Value)}): جسد {TranslateProperName(m.Groups[2].Value)} در {TranslateDynamicTerms(m.Groups[3].Value)} کشف شد. روش قتل: {TranslateDynamicTerms(m.Groups[4].Value)}. کلید موردنیاز برای ورود: {TranslateDynamicTerms(m.Groups[5].Value)}. مأموران حاضر در صحنه مشغول بازجویی از شاهدان پیرامون هستند.";
            }

            // "Forensic Detail: <summary> Weapon Match: <weaponNote>"
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Forensic Detail:\s*(.+?)\s*Weapon Match:\s*(.+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"جزئیات پزشکی قانونی: {TranslateDynamicTerms(m.Groups[1].Value)} تطابق سلاح: {TranslateDynamicTerms(m.Groups[2].Value)}";
            }

            // "Arrived at <room>. Victim <victim> found deceased (<method>). Police perimeter established."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^Arrived at (.+?)\.\s*Victim (.+?) found deceased \((.+?)\)\.\s*Police perimeter established\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"ورود به {TranslateDynamicTerms(m.Groups[1].Value)}. جسد {TranslateProperName(m.Groups[2].Value)} کشف شد ({TranslateDynamicTerms(m.Groups[3].Value)}). محدوده امنیتی پلیس برقرار شده است.";
            }

            // "TESTIMONY: <name> stated: "<stmt>""
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^TESTIMONY:\s*(.+?)\s*stated:\s*""(.+)""$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"اظهارات {TranslateProperName(m.Groups[1].Value)}: «{TranslateText(m.Groups[2].Value)}»";
            }

            // "LEAD: <name> observed: "<stmt>""
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^LEAD:\s*(.+?)\s*observed:\s*""(.+)""$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"سرنخ از {TranslateProperName(m.Groups[1].Value)}: «{TranslateText(m.Groups[2].Value)}»";
            }

            // "POLICE BRIEFING (<name>): Victim <victim> murdered in <room> via <method>."
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^POLICE BRIEFING \((.+?)\):\s*Victim (.+?) murdered in (.+?) via (.+?)\.?$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"گزارش پلیس ({TranslateProperName(m.Groups[1].Value)}): مقتول {TranslateProperName(m.Groups[2].Value)} در {TranslateDynamicTerms(m.Groups[3].Value)} با روش {TranslateDynamicTerms(m.Groups[4].Value)} به قتل رسیده است.";
            }

            // "FORENSICS (<name>): <method> — <note>"
            m = System.Text.RegularExpressions.Regex.Match(
                t, @"^FORENSICS \((.+?)\):\s*(.+?)\s*[—-]\s*(.+)$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return $"پزشکی قانونی ({TranslateProperName(m.Groups[1].Value)}): {TranslateDynamicTerms(m.Groups[2].Value)} — {TranslateDynamicTerms(m.Groups[3].Value)}";
            }

            return t;
        }

        // =====================================================================
        // CASE TITLES, SCENARIO FORENSICS, MOTIVES & CATALOG ITEMS (EN -> FA)
        // =====================================================================
        private static readonly Dictionary<string, string> CasePhraseMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // --- 6 SCENARIO TITLES ---
            ["The Cyanide Draught of Madame Valerie"] = "جرعه سیانور مادام والری",
            ["The Scullery Cleaver Vendetta"] = "انتقام ساطور آشپزخانه",
            ["The Bloodline Candlestick Tragedy"] = "تراژدی شمعدان خاندان",
            ["The Boiler Room Sabotage"] = "خرابکاری در موتورخانه",
            ["The Stolen Contraband Jewels"] = "جواهرات قاچاق دزدیده‌شده",
            ["The Tabloid Blackmail Exposé"] = "افشاگری باج‌گیری روزنامه‌ای",

            // --- COMMON BRIEFING SENTENCES ---
            ["Examine the body, question the officers on scene and hotel suspects, and submit your accusation within 20 minutes."]
                = "جسد را معاینه کنید، از مأموران صحنه و مظنونان هتل بازجویی نمایید و ظرف ۲۰ دقیقه اتهام نهایی خود را ثبت کنید.",
            ["Physical residue collected beside the victim's body."]
                = "بقایای فیزیکی جمع‌آوری‌شده از کنار جسد مقتول.",
            ["Three police officers are currently securing the scene."]
                = "سه مأمور پلیس در حال حاضر صحنه را ایمن کرده‌اند.",
            ["Officers on scene are conducting perimeter interviews."]
                = "مأموران حاضر در صحنه مشغول بازجویی از شاهدان پیرامون هستند.",

            // --- 6 SCENARIO MOTIVES ---
            ["Blackmail Silence: Madame Valerie discovered Pierre selling duplicate guest safe keys and threatened ruin."]
                = "حق‌السکوت و اخاذی: مادام والری متوجه شد پیر کلیدهای المثنای گاوصندوق مهمانان را می‌فروشد و تهدید به افشای او کرد.",
            ["Financial Embezzlement: Adler pocketed the kitchen supplier payments and threatened Marcel with termination."]
                = "اختلاس مالی: آدلر پول تأمین‌کنندگان آشپزخانه را بالا کشیده و مارسل را به اخراج تهدید کرده بود.",
            ["Family Inheritance: Harrington was redrafting his last will to disinherit Dr. Sterling over gambling debts."]
                = "ارث خانوادگی: هرینگتون در حال بازنویسی وصیت‌نامه خود بود تا دکتر استرلینگ را به‌خاطر بدهی‌های قمار از ارث محروم کند.",
            ["Stolen Industrial Patents: Adler sold Otto's revolutionary pneumatic steam blueprints to a rival syndicate."]
                = "سرقت حق اختراع: آدلر نقشه‌های پیشرفته دیگ بخار اتو را به یک شرکت رقیب فروخته بود.",
            ["Contraband Jewels: Clara was caught prying open the jewelry vanity in Suite 102 for Valerie's diamond necklace."]
                = "جواهرات قاچاق: کلارا هنگام باز کردن جعبه جواهرات سوئیت 102 برای سرقت گردنبند الماس والری لو رفت.",
            ["Blackmail Silence: Harrington threatened to expose Monroe's forged press credentials to suppress her exposé."]
                = "حق‌السکوت و اخاذی: هرینگتون تهدید کرد کارت خبرنگاری جعلی مونرو را افشا می‌کند تا مانع چاپ گزارشش شود.",

            // --- 6 SCENARIO CLUE / WEAPON / MOTIVE SUMMARIES ---
            ["Champagne coupe in Suite 102 contaminated with cyanide alkaloid."]
                = "جام شامپاین در سوئیت 102 آلوده به آلکالوئید سیانور بوده است.",
            ["Amber apothecary bottle with dropper hidden behind reception desk with bitter almond residue."]
                = "شیشه دارویی کهربایی با قطره‌چکان و بقایای بوی بادام تلخ پشت میز پذیرش پنهان شده بود.",
            ["Torn blackmail note demanding £500 in exchange for silence regarding stolen safe keys."]
                = "یادداشت پاره‌شده اخاذی که ۵۰۰ پوند در ازای سکوت درباره کلیدهای دزدیده‌شده گاوصندوق مطالبه کرده است.",

            ["Blunt laceration trauma on the victim matching a heavy French meat cleaver."]
                = "جراحت عمیق بر بدن مقتول که با ضربه یک ساطور سنگین فرانسوی هم‌خوانی دارد.",
            ["Rosewood-handled meat cleaver missing from the kitchen rack, wiped with a stained apron."]
                = "ساطور با دسته چوب رز که از پایه آشپزخانه گم شده و با پیشبندی لکه‌دار پاک شده است.",
            ["Accounting register detailing withheld staff salaries and Adler's offshore deposits."]
                = "دفتر حسابداری که حقوق‌های معوق کارکنان و واریزهای مخفیانه آدلر را نشان می‌دهد.",

            ["Bludgeoning trauma with brass oxide residues matching dining room candelabra."]
                = "آثار ضربه سنگین همراه با بقایای اکسید برنج منطبق با شمعدان‌های تالار غذاخوری.",
            ["Solid cast-brass Art Deco candlestick displaced from dining table to upper hallway table."]
                = "شمعدان برنجی سنگین به سبک آرت دکو که از میز غذاخوری به میز راهروی بالا منتقل شده است.",
            ["Torn draft of Harrington's will transferring the family estate to London charity."]
                = "پیش‌نویس پاره‌شده وصیت‌نامه هرینگتون که املاک خانوادگی را به خیریه‌ای در لندن واگذار می‌کند.",

            ["Victim struck behind the high-pressure boiler valves with heavy pipe tool."]
                = "مقتول پشت شیرهای فشار قوی دیگ بخار با یک آچار لوله سنگین هدف ضربه قرار گرفته است.",
            ["14-inch drop-forged steel pipe wrench with grease and impact striations."]
                = "آچار لوله فولادی ۱۴ اینچی آغشته به گریس و آثار برخورد شدید.",
            ["Confidential patent contract signed by Adler selling the hotel's boiler schematics."]
                = "قرارداد محرمانه ثبت اختراع با امضای آدلر برای فروش نقشه‌های دیگ بخار هتل.",

            ["Poisoned glass of water left by the bedside nightstand."]
                = "لیوان آب مسموم‌شده روی میز پاتختی رها شده است.",
            ["Apothecary vial stashed inside the housekeeping linen cart."]
                = "شیشه دارویی پنهان‌شده درون چرخ حمل ملحفه‌های خانه‌داری.",
            ["Pawn ticket signed by Clara Vance for an antique pearl brooch."]
                = "رسید گروگذاری با امضای کلارا ونس برای یک سنجاق‌سینه مروارید عتیقه.",

            ["Impact marks consistent with heavy brass base near Lord Harrington's writing desk."]
                = "آثار ضربه منطبق با پایه سنگین برنجی در نزدیکی میز تحریر لرد هرینگتون.",
            ["Candlestick with smudged fingerprint wax left near the door."]
                = "شمعدانی با لکه اثر انگشت روی موم که کنار در رها شده است.",
            ["Journalist draft exposing Harrington's secret offshore bribery operations."]
                = "پیش‌نویس گزارش خبرنگاری که عملیات رشوه‌خواری پنهانی هرینگتون را افشا می‌کند.",

            // --- ROOMOBJECTPLACER CATALOG (KEYS, WEAPONS, DOCUMENTS, PROPS) ---
            ["Room 101 Brass Key"] = "کلید برنجی اتاق 101",
            ["Brass guest key stamped with '101 - Meridian House'."] = "کلید برنجی مهمان با مهر «101 - هتل مریدین».",
            ["Heavy brass hotel key for Room 101. Standard guest access."] = "کلید سنگین برنجی اتاق 101 برای دسترسی استاندارد مهمان.",

            ["Room 102 Gold Keycard"] = "کارت کلید طلایی اتاق 102",
            ["A magnetic hotel keycard stamped with 'Room 102 - Meridian House'."] = "کارت کلید مغناطیسی هتل با مهر «اتاق 102 - هتل مریدین».",
            ["Standard electronic guest keycard for Room 102. Concierge schedule targets this key at 00:30."] = "کارت کلید الکترونیکی اتاق 102. برنامه سرپیشخدمت تحویل این کلید را در ساعت 00:30 ثبت کرده است.",

            ["Room 103 Keycard"] = "کارت کلید اتاق 103",
            ["Plastic-coated keycard stamped with 'Room 103'."] = "کارت کلید روکش‌دار با مهر «اتاق 103».",
            ["Guest access card for Room 103."] = "کارت دسترسی مهمان برای اتاق 103.",

            ["Manager's Master Key"] = "کلید مادر مدیریت",
            ["Heavy brass skeleton key labeled 'MANAGEMENT'."] = "کلید برنجی سنگین با برچسب «مدیریت».",
            ["Master key opening the Manager's Staff Office and executive records."] = "کلید اصلی برای باز کردن دفتر مدیر هتل و اسناد محرمانه.",

            ["Room 104 Key"] = "کلید اتاق 104",
            ["Polished brass key stamped 'Room 104'."] = "کلید برنجی صیقلی با مهر «اتاق 104».",
            ["Key for Baroness Dupuis's guest suite."] = "کلید سوئیت مهمان بارونس دوپوی.",

            ["Crown Penthouse Master Key"] = "کلید مادر پنت‌هاوس سلطنتی",
            ["Gilded master key stamped 'CROWN PENTHOUSE'."] = "کلید اصلی طلاکوب با مهر «پنت‌هاوس سلطنتی».",
            ["Grants access to the top-floor Penthouse Grand Salon and Presidential Suite."] = "دسترسی به تالار بزرگ پنت‌هاوس و سوئیت ریاست‌جمهوری در طبقه آخر.",

            ["Observatory Brass Key"] = "کلید برنجی رصدخانه",
            ["Ancient brass skeleton key stamped 'OBSERVATORY'."] = "کلید برنجی قدیمی با مهر «رصدخانه».",
            ["Unlocks the Clock Tower Observatory mechanism and telescope dome."] = "درِ سازوکار برج ساعت و گنبد تلسکوپ رصدخانه را باز می‌کند.",

            ["A heavy French steel meat cleaver with a rosewood handle."] = "ساطور سنگین فولادی فرانسوی با دسته چوب رز.",
            ["Professional chef's cleaver with a razor-sharp edge. Stored in the kitchen pantry."] = "ساطور حرفه‌ای سرآشپز با تیغه بسیار تیز که در انبار آشپزخانه نگهداری می‌شود.",

            ["A solid cast-brass Art Deco candlestick with candle wax remnants."] = "شمعدان برنجی ریخته‌گری‌شده به سبک آرت دکو همراه با بقایای موم.",
            ["Extremely dense brass candlestick. Heavy enough to serve as a bludgeon."] = "شمعدان برنجی بسیار سنگین؛ آن‌قدر متراکم که به‌عنوان سلاح ضربه‌ای به کار رود.",

            ["Amber Tincture Bottle"] = "شیشه تنتور کهربایی",
            ["A small dark amber apothecary bottle labeled 'Alkaloid Solution'."] = "شیشه دارویی کوچک کهربایی با برچسب «محلول آلکالوئید».",
            ["Apothecary bottle with an eye-dropper cap. Residue smells faintly of bitter almonds."] = "شیشه دارویی با درپوش قطره‌چکان؛ بقایای آن بوی خفیف بادام تلخ می‌دهد.",

            ["A 14-inch drop-forged steel pipe wrench with grease stains."] = "آچار لوله فولادی ۱۴ اینچی آغشته به لکه‌های گریس.",
            ["Heavy utility wrench used for hotel plumbing and radiator maintenance."] = "آچار سنگین تأسیسات برای تعمیر لوله‌کشی و رادیاتورهای هتل.",

            ["Concierge Night Shift Memo"] = "یادداشت شیفت شب سرپیشخدمت",
            ["Concierge Night Shift duty memo on Meridian House letterhead."] = "یادداشت کشیک شب سرپیشخدمت روی سربرگ رسمی هتل مریدین.",
            ["Memo detailing scheduled lobby rounds: 00:00 midnight inspection, 00:30 retrieve Room 102 keycard, 00:35 inspect Suite 102."] = "یادداشت برنامه گشت‌زنی لابی: 00:00 بازرسی نیمه‌شب، 00:30 تحویل گرفتن کارت اتاق 102، 00:35 سرکشی به سوئیت 102.",

            ["Torn Handwritten Letter"] = "نامه دست‌نویس پاره‌شده",
            ["A folded slip of paper with aggressive cursive handwriting."] = "برگه‌ای تاشده با دست‌خطی تند و خشمگین.",
            ["Reads: 'Midnight is your last chance to pay what you owe. Once the doors lock, there is no leaving Meridian House.'"] = "متن نامه: «نیمه‌شب آخرین فرصت پرداخت بدهی‌ات است. وقتی درها قفل شوند، راه خروجی از هتل مریدین نیست.»",

            ["Meridian House Ledger"] = "دفتر ثبت مهمانان هتل مریدین",
            ["Bound leather registry book recording tonight's registered guests."] = "دفتر چرمی صحافی‌شده شامل فهرست مهمانان ثبت‌نام‌شده امشب.",
            ["Ledger confirming Room 101 occupied by Lord Harrington, Room 102 by Madame Valerie, and Room 103 by Dr. Sterling."] = "دفتر تأیید می‌کند اتاق 101 در اختیار لرد هرینگتون، اتاق 102 در اختیار مادام والری و اتاق 103 در اختیار دکتر استرلینگ است.",

            ["Empty Vintage Wine Bottle"] = "بطری خالی نوشیدنی کهنه",
            ["An opened green glass bottle of 1921 Chateau Latour."] = "بطری شیشه‌ای سبز بازشده محصول سال ۱۹۲۱.",
            ["Empty wine bottle, uncorked earlier in the evening."] = "بطری خالی که در ساعات اولیه شب باز شده است.",

            ["Cut Crystal Tumbler"] = "لیوان کریستال تراش‌خورده",
            ["Heavy lead crystal tumbler with amber liquor dregs."] = "لیوان کریستال سنگین با ته‌مانده نوشیدنی کهربایی.",
            ["Drink glass left on the table."] = "لیوانی که روی میز رها شده است.",

            ["Housekeeping Wash Bucket"] = "سطل شست‌وشوی خانه‌داری",
            ["Galvanized zinc wash bucket with scrubbing rags."] = "سطل فلزی گالوانیزه به همراه دستمال‌های نظافت.",
            ["Standard cleaning bucket used by housekeeping staff."] = "سطل نظافت استاندارد مورد استفاده کارکنان خانه‌داری.",

            ["Carved Ivory & Ebony Chessboard"] = "تخته شطرنج منبت عاج و آبنوس",
            ["A folding walnut chessboard with hand-carved pieces set in mid-game."] = "تخته شطرنج تاشو از چوب گردو با مهره‌های دست‌تراش در میانه بازی.",
            ["An ongoing game of chess. White's queen is pinning black's knight."] = "یک بازی شطرنج نیمه‌تمام؛ وزیر سفید اسب سیاه را میخکوب کرده است.",

            ["Handwritten Sonata Score"] = "نت دست‌نویس سونات",
            ["Original manuscript sheet music stamped 'Conservatoire de Paris'."] = "نسخه اصلی نت موسیقی با مهر «کنسرواتوار پاریس».",
            ["Vocal score with handwritten annotations in the margins."] = "نت آوازی با حاشیه‌نویسی‌های دست‌خط در کنار صفحه.",

            ["Pocket Brass Telescope"] = "تلسکوپ جیبی برنجی",
            ["A collapsible brass astronomical telescope with quartz lenses."] = "تلسکوپ نجومی تاشو از جنس برنج با عدسی‌های کوارتز.",
            ["Precision nautical and celestial spotting glass."] = "دوربین رصد دقیق دریایی و نجومی.",

            ["Cedar Cigar Humidor"] = "جعبه سیگار چوب سدر",
            ["Inlaid Spanish cedar humidor filled with Havana cigars."] = "جعبه خاتم‌کاری‌شده از چوب سدر اسپانیایی پر از سیگار برگ.",
            ["Luxury cigar humidor smelling of cured tobacco and cedar."] = "جعبه مجلل سیگار با بوی توتون کهنه و چوب سدر.",

            ["Gilded Terrestrial Globe"] = "کره جغرافیایی طلاکوب",
            ["A 12-inch terrestrial globe mounted on a brass meridian gimbal."] = "کره جغرافیایی ۱۲ اینچی سوار بر حلقه نصف‌النهار برنجی.",
            ["Detailed 19th-century cartographic globe."] = "کره نقشه‌نگاری دقیق قرن نوزدهم.",

            ["Underwood Standard Typewriter"] = "ماشین تحریر آندروود",
            ["A 1920s Underwood No. 5 typewriter with a two-color ink ribbon."] = "ماشین تحریر دهه ۱۹۲۰ با نوار جوهر دورنگ.",
            ["Heavy mechanical typewriter loaded with clean cream bond paper."] = "ماشین تحریر مکانیکی سنگین با برگه کرم‌رنگ آماده تایپ.",

            ["Heavy Bakelite Rotary Telephone"] = "تلفن چرخشی باکالیت",
            ["A black bakelite pyramid telephone with a chrome rotary dial."] = "تلفن هرمی سیاه با شماره‌گیر چرخشی کروم.",
            ["Hotel internal extension phone connected to the lobby switchboard."] = "تلفن داخلی هتل متصل به مرکز تلفن لابی.",

            ["Wind-Up Brass Alarm Clock"] = "ساعت زنگ‌دار کوکی برنجی",
            ["A twin-bell mechanical brass clock ticking softly."] = "ساعت مکانیکی برنجی دوزنگ که آرام تیک‌تاک می‌کند.",
            ["Mechanical bedside clock stopped at 12:14 AM."] = "ساعت رومیزی مکانیکی که روی ساعت ۰۰:۱۴ نیمه‌شب متوقف شده است.",

            ["Cut Crystal Perfume Atomizer"] = "عطرپاش کریستال تراش‌خورده",
            ["An ornate crystal perfume flask with a braided silk pump bulb."] = "شیشه عطر مجلل کریستال با پمپ ابریشمی بافته‌شده.",
            ["French Bulgarian rosewater perfume, highly favored by society ladies."] = "عطر گلاب فرانسوی که محبوب بانوان اشرافی است.",

            ["Velvet-Lined Inlaid Jewelry Casket"] = "جعبه جواهرات مخمل‌دوزی خاتم",
            ["A rosewood jewelry box inlaid with mother-of-pearl."] = "جعبه جواهرات از چوب رز با خاتم صدف.",
            ["Lined in burgundy silk. An empty velvet indentation reveals a missing diamond necklace."] = "آسترکشی‌شده با ابریشم زرشکی؛ جای خالی روی مخمل نشان از گم شدن یک گردنبند الماس دارد.",

            ["Silver Room Service Food Cloche"] = "درپوش نقره‌ای غذای اتاق",
            ["A domed polished silver dish cover with an ornate handle ring."] = "درپوش گنبدی نقره صیقلی با دسته حلقه‌ای مجلل.",
            ["Room service platter cover covering cold oysters and roasted duck remnants."] = "درپوش ظرف سرویس اتاق روی بقایای صدف سرد و اردک کبابی.",

            ["Art Deco Brass Cocktail Shaker"] = "شیکر برنجی آرت دکو",
            ["A sleek three-piece geometric cocktail shaker with built-in strainer."] = "شیکر سه‌تکه هندسی و براق با صافی داخلی.",
            ["Professional bar shaker smelling of gin, vermouth, and bitters."] = "ظرف حرفه‌ای بار با بوی نوشیدنی‌های تلخ و عطری.",

            ["Monogrammed Leather Steamer Trunk"] = "چمدان چرمی نشان‌دار سفر",
            ["A brass-cornered vulcanized fiber travel trunk covered in ocean liner decals."] = "چمدان مسافرتی با گوشه‌های برنجی و برچسب‌های کشتی مسافربری.",
            ["Heavy trunk labeled 'Cunard White Star Line - Southampton to Cherbourg'."] = "صندوق سنگین با برچسب خط کشتیرانی ساوت‌همپتون به شربورگ.",

            ["Emerald Banker's Desk Lamp"] = "چراغ مطالعه سبز زمردی",
            ["A heavy brass desk lamp with an oblong emerald-green glass shade."] = "چراغ رومیزی سنگین برنجی با حباب شیشه‌ای سبز زمردی.",
            ["Classic banker's lamp casting a warm emerald hue over the blotter."] = "چراغ کلاسیک بانکی که نوری گرم و زمردی روی میز می‌تاباند.",

            ["Black Leather Doctor's Valise"] = "کیف چرم سیاه پزشک",
            ["A Gladstone physician's bag with brass latch and initials 'S.S.'."] = "کیف پزشکی با قفل برنجی و حروف اول نام «S.S».",
            ["Doctor Sterling's medical satchel containing glass vials, morphine ampoules, and a nickel stethoscope."] = "کیف پزشکی دکتر استرلینگ حاوی شیشه‌های دارویی، آمپول‌های مرفین و گوشی پزشکی نیکلی.",

            // --- ALL HOTEL DOORS & ARCHWAYS (HotelLayoutTemplate.cs) ---
            ["Front Reception Archway"] = "طاق ورودی پذیرش",
            ["Dining Hall Grand Archway"] = "طاق بزرگ تالار غذاخوری",
            ["East Wing Transport Archway"] = "طاق راهروی بال شرقی",
            ["Grand Staircase Open Archway"] = "طاق باز راه‌پله اصلی",
            ["Bar Lounge Entrance"] = "ورودی سالن بار",
            ["Luggage Room Door"] = "در اتاق چمدان‌ها",
            ["Kitchen Service Door"] = "در سرویس آشپزخانه",
            ["Conservatory Glass Door"] = "در شیشه‌ای گلخانه",
            ["Manager's Office Door"] = "در دفتر مدیریت",
            ["Utility Room Door"] = "در موتورخانه",
            ["Grand Library Archway"] = "طاق بزرگ کتابخانه",
            ["Room 101 Door"] = "در اتاق 101",
            ["Room 102 VIP Suite Door"] = "در سوئیت ویژه اتاق 102",
            ["Room 103 Door"] = "در اتاق 103",
            ["Housekeeping Storage Door"] = "در انبار خانه‌داری",
            ["Card Room Door"] = "در اتاق ورق",
            ["Linen Annex Door"] = "در اتاق ملحفه‌ها",
            ["Interconnecting Suite Door"] = "در رابط سوئیت‌ها",
            ["Service Door to 105"] = "در سرویس اتاق 105",
            ["Billiards Hall Grand Archway"] = "طاق بزرگ سالن بیلیارد",
            ["Deluxe Suite 201 Door"] = "در سوئیت لوکس 201",
            ["Deluxe Suite 202 Door"] = "در سوئیت لوکس 202",
            ["Deluxe Suite 203 Door"] = "در سوئیت لوکس 203",
            ["Floor 2 Service Annex Door"] = "در سرویس طبقه دوم",
            ["Music Salon Double Door"] = "در دوتایی سالن موسیقی",
            ["Cigar Lounge Door"] = "در سالن سیگار",
            ["Connecting Door to 204"] = "در رابط اتاق 204",
            ["Private Door to 205"] = "در خصوصی اتاق 205",
            ["Crown Penthouse Gilded Double Door"] = "در دوتایی طلاکوب پنت‌هاوس سلطنتی",
            ["Clock Tower Observatory Door"] = "در رصدخانه برج ساعت",
            ["Royal Penthouse 301 Door"] = "در پنت‌هاوس سلطنتی 301",
            ["Rooftop Solarium French Doors"] = "درهای فرانسوی تالار شیشه‌ای بام",
            ["Royal Penthouse 302 Door"] = "در پنت‌هاوس سلطنتی 302",
            ["Presidential Bedroom Door"] = "در اتاق خواب ریاست‌جمهوری",
            ["Presidential Study Door"] = "در اتاق مطالعه ریاست‌جمهوری",
            ["Access Door to Motor Room"] = "در دسترسی موتورخانه",
            ["Roof Garden Lookout Door"] = "در باغ‌بام"
        };

        private static string ReplaceCaseInsensitive(string source, string search, string replacement)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(search)) return source;
            int idx = source.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return source;
            var sb = new System.Text.StringBuilder(source.Length + 16);
            int prev = 0;
            while (idx >= 0)
            {
                sb.Append(source, prev, idx - prev);
                sb.Append(replacement);
                prev = idx + search.Length;
                idx = source.IndexOf(search, prev, StringComparison.OrdinalIgnoreCase);
            }
            sb.Append(source, prev, source.Length - prev);
            return sb.ToString();
        }

        // =====================================================================
        // CHARACTER, ROOM, WEAPON & MOTIVE BILINGUAL DICTIONARIES
        // =====================================================================
        private static readonly Dictionary<string, string> NameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Concierge Pierre"] = "پیر (سرپیشخدمت)",
            ["Celeste Moreau"] = "سلست مورو (پذیرش)",
            ["Receptionist Celeste"] = "سلست مورو (پذیرش)",
            ["Chef Marcel"] = "سرآشپز مارسل",
            ["Clara Vance (Housekeeping)"] = "کلارا ونس (خدمتکار)",
            ["Clara Vance"] = "کلارا ونس",
            ["Maid Clara"] = "کلارا (خدمتکار)",
            ["Otto Krause (Engineer)"] = "اتو کراوزه (مهندس)",
            ["Otto Krause"] = "اتو کراوزه",
            ["Engineer Otto"] = "مهندس اتو",
            ["Julian Adler (Manager)"] = "جولیان آدلر (مدیر هتل)",
            ["Manager Adler"] = "مدیر آدلر",
            ["Julian Adler"] = "جولیان آدلر",
            ["Lord Harrington"] = "لرد هرینگتون",
            ["Madame Valerie"] = "مادام والری",
            ["Dr. Sterling"] = "دکتر استرلینگ",
            ["Vivian Monroe (Journalist)"] = "ویویان مونرو (روزنامه‌نگار)",
            ["Vivian Monroe"] = "ویویان مونرو",
            ["Inspector Vance"] = "بازرس ونس",
            ["Officer Miller"] = "افسر میلر",
            ["Officer Hayes"] = "افسر هیز",
            ["Partner Arthur Finch"] = "آرتور فینچ (دستیار کارآگاه)",
            ["Arthur Finch"] = "آرتور فینچ",
            ["Detective Partner Arthur"] = "دستیار آرتور فینچ"
        };

        private static readonly Dictionary<string, string> RoomMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Room 101 (Guest Suite)"] = "اتاق 101 (سوئیت مهمان)",
            ["Room 101 Guest Suite"] = "اتاق 101 (سوئیت مهمان)",
            ["room_guest_101"] = "اتاق 101 (سوئیت مهمان)",
            ["Suite 101"] = "سوئیت 101",
            ["Room 101"] = "اتاق 101",
            ["Room 102 (VIP Suite)"] = "اتاق 102 (سوئیت ویژه)",
            ["Room 102 VIP Suite"] = "اتاق 102 (سوئیت ویژه)",
            ["Room 102 Suite"] = "اتاق 102 (سوئیت ویژه)",
            ["room_guest_102"] = "اتاق 102 (سوئیت ویژه)",
            ["Suite 102"] = "سوئیت 102",
            ["Room 102"] = "اتاق 102",
            ["Room 103 (Dr. Sterling Suite)"] = "اتاق 103 (سوئیت دکتر استرلینگ)",
            ["Room 103 Suite"] = "اتاق 103 (سوئیت مهمان)",
            ["room_guest_103"] = "اتاق 103 (سوئیت دکتر استرلینگ)",
            ["Suite 103"] = "سوئیت 103",
            ["Room 103"] = "اتاق 103",
            ["Executive Staff Office"] = "دفتر مدیریت هتل",
            ["room_staff_office"] = "دفتر مدیریت هتل",
            ["Maintenance & Boiler Room"] = "موتورخانه و تأسیسات",
            ["Maintenance Utility Room"] = "موتورخانه و تأسیسات",
            ["room_utility"] = "موتورخانه و تأسیسات",
            ["Grand Dining Hall"] = "تالار بزرگ غذاخوری",
            ["room_dining"] = "تالار بزرگ غذاخوری",
            ["Hotel Kitchen & Scullery"] = "آشپزخانه و شست‌وشو",
            ["room_kitchen"] = "آشپزخانه و شست‌وشو",
            ["Grand Marble Lobby"] = "لابی بزرگ مرمرین",
            ["Grand Lobby"] = "لابی بزرگ هتل",
            ["room_lobby"] = "لابی بزرگ هتل",
            ["Front Reception Desk"] = "میز پذیرش اصلی",
            ["room_reception"] = "میز پذیرش اصلی",
            ["Grand Library"] = "کتابخانه بزرگ",
            ["room_library"] = "کتابخانه بزرگ",
            ["Housekeeping Storage"] = "انبار خانه‌داری",
            ["room_housekeeping"] = "انبار خانه‌داری",
            ["First Floor Gallery"] = "گالری طبقه اول",
            ["Second Floor Gallery"] = "گالری طبقه دوم",
            ["Penthouse Suite"] = "سوئیت پنت‌هاوس"
        };

        private static readonly Dictionary<string, string> WeaponMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Heavy Meat Cleaver"] = "ساطور سنگین آشپزخانه",
            ["Sharp Blade — Meat Cleaver"] = "سلاح سرد — ساطور قصابی",
            ["SharpCleaver"] = "سلاح سرد — ساطور قصابی",
            ["Heavy Brass Candlestick"] = "شمعدان سنگین برنجی",
            ["Blunt Force — Brass Candlestick"] = "ضربه سنگین — شمعدان برنجی",
            ["BluntForceCandlestick"] = "ضربه سنگین — شمعدان برنجی",
            ["Amber Alkaloid Poison Vial"] = "شیشه سم آلکالوئید کهربایی",
            ["Cyanide Poison Tincture"] = "تنتور سم سیانور",
            ["PoisonTincture"] = "تنتور سم سیانور",
            ["Steel Pipe Wrench"] = "آچار لوله فولادی سنگین",
            ["Blunt Force — Steel Pipe Wrench"] = "ضربه سنگین — آچار لوله فولادی",
            ["BluntForceWrench"] = "ضربه سنگین — آچار لوله فولادی"
        };

        private static readonly Dictionary<string, string> MotiveMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Blackmail Silence"] = "حق‌السکوت و اخاذی",
            ["Financial Embezzlement"] = "اختلاس مالی",
            ["Family Inheritance"] = "ارث و میراث خانوادگی",
            ["Stolen Industrial Patents"] = "سرقت حق اختراع صنعتی",
            ["Contraband Jewels"] = "جواهرات قاچاق"
        };

        // =====================================================================
        // FULL SPOKEN DIALOGUE & ARTHUR GUIDANCE LITERARY 1928 PERSIAN SCRIPT
        // Matches voice_manifest.json + Arthur Finch lines 1:1 for studio TTS!
        // =====================================================================
        private static readonly Dictionary<string, string> ExactTranslations = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // --- GREETINGS (ALL 14 CHARACTERS) ---
            ["Ah, Detective. Good evening. I trust Meridian House meets your standards. The front desk remains entirely at your service, though I assure you protocol has been strictly maintained."]
                = "آه، کارآگاه. عصر بخیر. امیدوارم هتل مریدین در شأن و تراز شما باشد. میز پذیرش کاملاً در خدمت شماست، هرچند اطمینان می‌دهم تمام تشریفات با دقت کامل رعایت شده است.",

            ["Bonsoir, Detective! Please keep your voice down—the walls have ears tonight. What can I check in the registration ledger for you?"]
                = "بونسوار کارآگاه! لطفاً کمی آهسته‌تر صحبت کنید... امشب حتی دیوارها هم گوش دارند! بگویید، چه چیزی را برایتان در دفتر ثبت مهمانان بررسی کنم؟",

            ["Sacré bleu, Detective! Unless you are here to compliment my midnight consommé, make it fast! I have prep work for tomorrow and my kitchen is not a police precinct!"]
                = "ساکره بلو، کارآگاه! اگر نیامده‌اید از سوپ کنسومه نیمه‌شب من تعریف کنید، سریع حرفتان را بزنید! برای فردا کار دارم و آشپزخانه من کلانتری نیست!",

            ["O-oh! Good evening, Detective... Please excuse the mess, I was just finishing turn-down service. Has... has something terrible happened in the hotel?"]
                = "اوه... عصر بخیر کارآگاه... ببخشید این همه شلوغی را، تازه داشتم مرتب کردن اتاق‌ها را تمام می‌کردم. آیا... آیا اتفاق هولناکی در هتل افتاده؟",

            ["Guten Abend. If you're here to complain about hot water on the upper floors, go speak to the manager. Otherwise, speak up—these boilers are deafening."]
                = "گوتن آبند. اگر برای شکایت از آب گرم طبقات بالا آمده‌اید، بروید سراغ مدیر هتل. در غیر این صورت بلندتر حرف بزنید؛ صدای این دیگ‌های بخار آدم را کر می‌کند.",

            ["Ah, Detective. I trust you are conducting your inquiries with utmost discretion? Meridian House caters to an elite clientele and we cannot afford sensationalized scandal."]
                = "آه، کارآگاه. امیدوارم تحقیقاتتان را با نهایت رازداری انجام دهید. هتل مریدین میزبان مهمانان برجسته است و ما به هیچ وجه طاقت یک رسوایی پرسرصدا را نداریم.",

            ["Hmph. Who gave you permission to interrupt me, officer? If this is about the commotion in the east corridor, your staff has already failed my expectations."]
                = "همف! چه کسی به شما اجازه داد مزاحم من شوید افسر؟ اگر موضوع درباره هیاهوی راهروی شرقی است، نیروهایتان همین حالا هم از انتظار من بسیار پایین‌تر بوده‌اند.",

            ["Oh, darling! You have the intense look of an inquisitor. Tell me, is this dreary hotel finally producing some excitement, or are you just admiring my pearls?"]
                = "اوه عزیزم! چه نگاه نافذی دارید، درست مثل یک بازجوی سخت‌گیر... به من بگویید، بالاخره در این هتل کسل‌کننده اتفاق هیجان‌انگیزی افتاده یا فقط محو مرواریدهای من شده‌اید؟",

            ["Good evening, Inspector. If someone requires immediate resuscitation or medical attention, take me to them at once. Otherwise, I am attempting to finish my toxicology papers."]
                = "عصر بخیر بازرس. اگر کسی نیاز فوری به احیا یا مراقبت پزشکی دارد، بی‌درنگ مرا پیش او ببرید. در غیر این صورت دارم مقالات سم‌شناسی‌ام را تمام می‌کنم.",

            ["Well, well. If it isn't the law. Look, Detective, you give me the scoop on what's going down, and I'll give you the real dirt on this gilded snake pit. Deal?"]
                = "به به، ببین کی اینجاست؛ خودِ قانون! گوش کن کارآگاه، تو خبر داغ ماجرا را به من بده، من هم کثافت‌کاری‌های واقعی این لانه مارِ طلاکوب را برایت رو می‌کنم. قبوله؟",

            ["Detective, glad you made it. We've cordoned off the body and kept the hotel staff inside the building. Ask me for the crime briefing, forensics, or suspect leads."]
                = "کارآگاه، خوشحالم که رسیدید. اطراف جسد را قرنطینه کرده‌ایم و تمام کارکنان هتل را داخل ساختمان نگه داشته‌ایم. درباره گزارش صحنه جرم، پزشکی قانونی یا سرنخ مظنونین از من بپرسید.",

            ["Detective! I've been dusting the perimeter and cataloging trace residue around the victim. I have the forensic weapon profile ready whenever you want to hear it."]
                = "کارآگاه! داشتم اطراف صحنه را انگشت‌نگاری و بقایای اطراف مقتول را ثبت می‌کردم. گزارش دقیق سلاح قتل از پزشکی قانونی آماده است؛ هر وقت خواستید بشنوید در خدمتم.",

            ["Evening, Detective. I secured the doorway and interviewed the nearest witnesses on the floor. Ask me about room access, the key trail, or suspicious movements."]
                = "عصر بخیر کارآگاه. ورودی اتاق را ایمن کردم و با نزدیک‌ترین شاهدان این طبقه صحبت کردم. درباره نحوه ورود به اتاق، رد کلید یا ترددهای مشکوک از من بپرسید.",

            ["Evening, Chief. Arthur Finch, assigned to assist your inquiry at Meridian House. Take your time — the murder scene is right beside us, and I'll help keep our leads straight without jumping to conclusions."]
                = "عصر بخیر رئیس! آرتور فینچ هستم؛ مأمور همراه شما در پرونده هتل مریدین. عجله نکنید، صحنه جرم همین کنار ماست و من کمکتان می‌کنم سرنخ‌ها را منظم کنار هم بگذاریم، بی‌آنکه پیش‌داوری کنیم.",

            // --- CULPRIT ALIBIS ---
            ["I remained stationed behind the reception desk all evening, Detective! If anyone claims they saw me upstairs near the suites with an apothecary vial, they are lying to ruin my reputation!"]
                = "من تمام شب پشت میز پذیرش ایستاده بودم کارآگاه! اگر کسی ادعا کند مرا طبقه بالا کنار سوئیت‌ها با یک شیشه دارو دیده، دروغ می‌گوید تا آبروی مرا ببرد!",

            ["I was at my cooking range all night, sweat dripping off my brow! If someone took my French cleaver into the executive office, they stole it while I was in the pantry! I am an artist, not a murderer!"]
                = "من تمام شب پای اجاق عرق می‌ریختم! اگر کسی ساطور فرانسوی مرا به دفتر مدیریت برده، وقتی توی انبار بودم دزدیده! من یک هنرمندم، نه یک قاتل!",

            ["I was folding towels in housekeeping all night, Detective! Please believe me, I would never harm a guest! I... I only entered the guest rooms to drop off clean linens!"]
                = "من تمام شب در بخش خانه‌داری حوله تا می‌کردم کارآگاه! باور کنید، هرگز به هیچ مهمانی آسیب نمی‌زنم! من... من فقط برای گذاشتن ملحفه تمیز وارد اتاق‌ها شدم!",

            ["I was bleeding the valves on Boiler #2 down in the utility basement! The wrench missing from my chest? Anyone could have forced the lock while the blowoff was venting!"]
                = "پایین در موتورخانه داشتم شیرهای دیگ بخار شماره دو را هواگیری می‌کردم! آچاری که از جعبه‌ام گم شده؟ وقتی بخار تخلیه می‌شد، هر کسی می‌توانست قفلش را بشکند!",

            ["I was locked inside my private executive office balancing the confidential hotel accounts! I had no knowledge of any violence until the alarm was raised! My door was bolted from the inside!"]
                = "درِ دفتر خصوصی‌ام قفل بود و مشغول تراز کردن حساب‌های محرمانه هتل بودم! تا پیش از به صدا درآمدن آژیر هیچ اطلاعی از جنایت نداشتم! در از داخل چفت بود!",

            ["I was in my private suite resting, as befits a gentleman of my years and standing! I have no need to account for my movements to inquisitive detectives!"]
                = "در سوئیت خصوصی‌ام استراحت می‌کردم، همان‌طور که در شأن یک نجیب‌زاده با سن و جایگاه من است! هیچ نیازی نمی‌بینم رفت‌وآمدم را به کارآگاهان کنجکاو پس بدهم!",

            ["I was sitting at my vanity arranging my pearls! A lady does not account for her every minute to strangers, Detective, especially when tragedy strikes!"]
                = "پشت میز آرایشم نشسته بودم و مرواریدهایم را مرتب می‌کردم! یک بانو تک‌تک دقایقش را به غریبه‌ها گزارش نمی‌دهد کارآگاه، به‌خصوص وسط یک فاجعه!",

            ["I was in Suite 103 reviewing clinical toxicology case studies! I had no reason to harm anyone with blunt force or poison! I took an oath to preserve human life!"]
                = "در سوئیت 103 مشغول بررسی پرونده‌های سم‌شناسی بالینی بودم! هیچ انگیزه‌ای برای ضربه زدن یا مسموم کردن کسی نداشتم! من قسم خورده‌ام جان انسان‌ها را حفظ کنم!",

            ["I was sitting right there in the lobby lounge typing notes for my society column! If I slipped into the corridors, it was strictly for journalistic background, not murder!"]
                = "همین‌جا توی سالن لابی نشسته بودم و یادداشت‌های ستون اجتماعی‌ام را تایپ می‌کردم! اگر هم سری به راهروها زدم، فقط برای گزارش خبری بود، نه قتل!",

            ["I was in my quarters all night, Detective. I know nothing about any crime and I assure you I am completely innocent."]
                = "تمام شب در اتاق خودم بودم کارآگاه. هیچ اطلاعی از این جنایت ندارم و به شما اطمینان می‌دهم کاملاً بی‌گناهم.",

            // --- INNOCENT ALIBIS ---
            ["From 00:00 to 01:10 I stood behind the reception desk checking keys. Between 01:10 and 02:20 I inspected the central lobby and east transport hallway. Mademoiselle Celeste saw me at the front desk when she brought the ledger."]
                = "از نیمه‌شب تا ساعت 01:10 پشت میز پذیرش کلیدها را بررسی می‌کردم. بین 01:10 تا 02:20 لابی مرکزی و راهروی شرقی را سرکشی کردم. مادمازل سلست وقتی دفتر را آورد مرا پشت میز دید.",

            ["I was stationed at the reception counter until 01:30 logging guest telegrams. Between 01:30 and 02:45 I took billing invoices to Mr. Adler's office, then stopped by the lounge for water before returning."]
                = "تا ساعت 01:30 پشت پیشخوان پذیرش تلگراف مهمانان را ثبت می‌کردم. بین 01:30 تا 02:45 صورت‌حساب‌ها را به دفتر آقای آدلر بردم و پیش از برگشت، برای نوشیدن آب سری به سالن زدم.",

            ["At midnight I was prepping beef consommé at the cooking range. At 01:20 I was in the dry pantry checking spices, and by 02:30 I carried fresh rolls into the dining room. My apron was covered in broth and flour."]
                = "نیمه‌شب پای اجاق مشغول آماده کردن کنسومه گوشت بودم. ساعت 01:20 در انبار خشک ادویه‌ها را چک کردم و ساعت 02:30 نان‌های تازه را به تالار غذاخوری بردم. پیشبندم هنوز پر از آرد و عصاره است.",

            ["From midnight to 01:15 I was in the linen room sorting fresh towels. Then I did turn-down service in Room 101, dusted the reading tables in the library, and swept the gallery runner. I didn't leave the second floor all night."]
                = "از نیمه‌شب تا 01:15 در اتاق ملحفه‌ها حوله‌های تازه را جدا می‌کردم. بعد اتاق 101 را آماده کردم، میزهای کتابخانه را گردگیری کردم و فرش گالری را جارو زدم. تمام شب از آن طبقه بیرون نرفتم.",

            ["From midnight to 01:15 I was bleeding the valves on Boiler #2. Then I checked the electrical breakers at 01:30 and walked the ground service corridor inspecting steam traps. You can still smell the machine grease on my hands."]
                = "از نیمه‌شب تا 01:15 شیرهای دیگ شماره دو را هواگیری می‌کردم. ساعت 01:30 فیوزهای برق را چک کردم و در راهروی سرویس همکف تله‌های بخار را دیدم. هنوز بوی گریس از دست‌هایم می‌آید.",

            ["I was sequestered in my executive office until 01:40 reviewing accounts. Afterward, I made a brief inspection of the dining hall and lobby before returning to lock the safe at 03:55."]
                = "تا ساعت 01:40 در دفتر مدیریت مشغول بررسی حساب‌ها بودم. پس از آن گشتی کوتاه در تالار غذاخوری و لابی زدم و ساعت 03:55 برای قفل کردن گاوصندوق برگشتم.",

            ["At midnight I was drafting correspondence in Suite 101. At 01:25 I walked to the library to consult an atlas, glanced into the chess room, and returned to my suite. My valet can confirm my routine."]
                = "نیمه‌شب در سوئیت 101 مشغول نوشتن مکاتباتم بودم. ساعت 01:25 به کتابخانه رفتم تا اطلس را ببینم، نگاهی به اتاق شطرنج انداختم و به سوئیتم برگشتم. پیشخدمت شخصی‌ام هم تأیید می‌کند.",

            ["Midnight found me at my vanity in Suite 102 fixing my jewelry. Around 01:20 I stepped into the library archive for a volume of poetry, then took the midnight air on the balcony before returning to my desk."]
                = "نیمه‌شب در سوئیت 102 پای میز آرایش جواهراتم را مرتب می‌کردم. حدود 01:20 برای برداشتن یک دیوان شعر به کتابخانه رفتم و بعد کمی هوای نیمه‌شب را در بالکن تنفس کردم.",

            ["From midnight to 01:30 I was reading medical treatises in Suite 103. At 01:30 I took a brief stroll to the library to check a pharmacological text, then paced the gallery before turning in."]
                = "از نیمه‌شب تا 01:30 در سوئیت 103 رساله‌های پزشکی می‌خواندم. ساعت 01:30 قدمی تا کتابخانه زدم تا مرجع داروشناسی را ببینم و پیش از خواب کمی در گالری راه رفتم.",

            ["I was in the lobby lounge until 01:20 keeping my eyes peeled. Then I checked the ground corridor and had a drink at the Golden Quill bar. Several patrons saw me taking notes."]
                = "تا ساعت 01:20 در سالن لابی نشسته بودم و چهارچشمی اطراف را می‌پاییدم. بعد راهروی همکف را دیدم و در بار گلدن کویل نوشیدنی خوردم. چند مهمان مرا در حال یادداشت‌برداری دیدند.",

            // --- DUTIES ---
            ["I have served as Head Concierge at Meridian House for twelve years. I manage guest arrivals, supervise the luggage staff, and hold sole custody of the brass key cabinet. Discretion is my highest creed."]
                = "دوازده سال است سرپیشخدمت هتل مریدین هستم. ورود مهمانان، کارمندان چمدان و نگهداری انحصاری کمد کلیدهای برنجی بر عهده من است. رازداری والاترین اصل من است.",

            ["I manage guest check-ins, telephone switchboard dispatches, and registration records. People assume receptionists just stamp receipts, but we see who arrives in the dead of night and who pays in unmarked banknotes."]
                = "پذیرش مهمانان، مرکز تلفن و دفتر ثبت با من است. مردم خیال می‌کنند مسئول پذیرش فقط رسید مُهر می‌زند، اما ما می‌بینیم چه کسی دل شب می‌آید و چه کسی با اسکناس‌های بی‌شماره پول می‌دهد!",

            ["I am the culinary director of Meridian House! I command the kitchen, prepare the banquet courses, and protect my pantry from cheap bureaucrats like Julian Adler who try to slash my cream and truffle budget!"]
                = "من سرآشپز ارشد هتل مریدین هستم! فرمانده این آشپزخانه‌ام، ضیافت‌ها را آماده می‌کنم و انبارم را از دست مدیران خسیسی مثل جولیان آدلر که می‌خواهند بودجه خامه و قارچ مرا ببرند نجات می‌دهم!",

            ["I am the second-floor chambermaid, sir. I change the linens, air out the suites, turn down beds, and polish the brass fixtures. I try to stay invisible—distinguished guests prefer not to notice servants."]
                = "خدمتکار طبقه هستم آقا. ملحفه‌ها را عوض می‌کنم، هوای سوئیت‌ها را تازه می‌کنم، تخت‌ها را می‌چینم و برنج‌ها را برق می‌اندازم. سعی می‌کنم نامرئی باشم؛ مهمانان متشخص دوست ندارند خدمتکاران به چشم بیایند.",

            ["I keep this grand palace from falling apart. Steam boilers, electrical dynamos, elevator counterweights, plumbing valves. Without me, these wealthy aristocrats would be freezing in the dark."]
                = "من این قصر مجلل را سرپا نگه می‌دارم. دیگ‌های بخار، دینام‌های برق، وزنه‌های آسانسور و شیرهای لوله. بدون من این اشراف‌زاده‌های ثروتمند توی تاریکی یخ می‌زدند.",

            ["I am the General Manager. I oversee all operations, balance the books, and ensure our distinguished clientele experiences luxury without vulgar disturbances. The hotel's reputation is in my hands."]
                = "مدیر کل هتل هستم. بر تمام بخش‌ها نظارت دارم، دفاتر را تراز می‌کنم و مطمئن می‌شوم مهمانان برجسته ما بدون هیچ آشوبی از شکوه هتل لذت ببرند. اعتبار مریدین در دست من است.",

            ["I am Lord Harrington, 7th Earl of Westlake. I do not have 'duties'; I have ancestral estates, investments to safeguard, and family members who seem incapable of living within their means."]
                = "من لرد هرینگتون، هفتمین ارلِ وست‌لیک هستم. من «وظیفه» ندارم؛ املاک اجدادی و سرمایه‌هایی دارم که باید حفظ کنم و خویشاوندانی که انگار بلد نیستند اندازه جیبشان زندگی کنند.",

            ["Duties? Mon cher, my duty is to look glamorous, entertain European society, and survive the suffocating boredom of provincial nobility. I am a patron of high art and fine champagne."]
                = "وظیفه؟ مون شر، وظیفه من این است که باشکوه به نظر برسم، محافل اروپایی را گرم کنم و از ملال خفه‌کننده اشراف شهرستانی جان سالم به در ببرم. من حامی هنر والا و شامپاین نابم!",

            ["I am a fellow of the Royal College of Surgeons, specializing in toxicology and internal pathology. I am staying at Meridian House while completing my treatise on poisonous alkaloid counter-agents."]
                = "عضو کالج سلطنتی جراحان هستم با تخصص در سم‌شناسی و آسیب‌شناسی داخلی. در هتل مریدین اقامت دارم تا رساله‌ام درباره پادزهرهای آلکالوئیدهای سمی را به پایان برسانم.",

            ["Senior investigative correspondent for the Daily Chronicle. I uncover corporate blackmail, political payoffs, and high-society scandals. And believe me, Meridian House is crawling with secrets."]
                = "خبرنگار ارشد تحقیقی روزنامه دیلی کرونیکل. من اخاذی‌های شرکتی، رشوه‌های سیاسی و رسوایی‌های اشرافی را افشا می‌کنم. و باور کن، مریدین پر از رازهای کثیف است.",

            // --- WITNESS OBSERVATIONS ---
            ["Around 02:00, Manager Adler left his executive office in high agitation, clutching a leather ledger. And earlier, I noticed the brass tag for Suite 102 was missing from the key cabinet."]
                = "حدود ساعت 02:00 مدیر آدلر با اضطراب شدید در حالی که دفترچه‌ای چرمی را به سینه چسبانده بود از دفترش بیرون آمد. و پیش‌تر دیدم برچسب برنجی سوئیت 102 از کمد کلیدها غیبش زده است.",

            ["Keep this between us, Detective: Vivian Monroe was lurking near the elevator shaft taking notes. And Dr. Sterling looked terribly pale when he crossed the lobby—his hands were trembling as he asked for the time."]
                = "بین خودمان بماند کارآگاه: ویویان مونرو کنار چاه آسانسور کمین کرده بود و یادداشت برمی‌داشت. و دکتر استرلینگ وقتی از لابی رد شد رنگش مثل گچ پریده بود؛ موقع پرسیدن ساعت دست‌هایش می‌لرزید!",

            ["Otto, that greasy wrench-turner, was snooping near my kitchen service entrance smelling of coal smoke! And Madame Valerie complained that her champagne tasted 'bitter and metallic'—my cellar is spotless!"]
                = "اتو، آن مکانیک روغنی، با بوی دود زغال‌سنگ کنار در سرویس آشپزخانه من سرک می‌کشید! و مادام والری شکایت کرد شامپاینش طعم تلخ و فلزی می‌دهد... در حالی که سرداب من بی‌نقص است!",

            ["While dusting outside Suite 102, I smelled a strange scent—sweet French perfume mixed with something bitter, like crushed almonds. And the interconnecting door to Suite 104 had been unlocked from inside!"]
                = "وقتی بیرون سوئیت 102 گردگیری می‌کردم بوی عجیبی حس کردم؛ عطر شیرین فرانسوی که با بوی تلخی شبیه بادام له شده قاطی بود! و درِ رابط سوئیت 104 هم از داخل باز شده بود!",

            ["The freight lift was called to Floor 1 at 02:40 without my authorization. I heard the cable drum whine from the boiler room. Someone was moving between floors without using the grand staircase."]
                = "آسانسور باربری ساعت 02:40 بدون اجازه من به طبقه اول فراخوانده شد. صدای زوزه قرقره کابل را از موتورخانه شنیدم. کسی بدون استفاده از پله‌های اصلی بین طبقات رفت‌وآمد می‌کرد.",

            ["Lord Harrington was in a foul temper earlier—I overheard him in the card room shouting that he would disinherit Dr. Sterling. And Miss Monroe has been attempting to bribe staff for guest files."]
                = "لرد هرینگتون زودتر به‌شدت عصبانی بود؛ از اتاق ورق شنیدم فریاد می‌زد دکتر استرلینگ را از ارث محروم می‌کند. و خانم مونرو هم سعی داشت برای گرفتن پرونده مهمانان به کارکنان رشوه بدهد.",

            ["My nephew Alistair—Dr. Sterling—came to my suite demanding an advance on his inheritance to satisfy reckless debts. When I refused, he stormed out looking murderous. The man has lost all restraint."]
                = "برادرزاده‌ام الیستر — همین دکتر استرلینگ — به سوئیتم آمد و برای پرداخت بدهی‌های بی‌پروایش پیش‌پرداخت ارثش را خواست. وقتی رد کردم، با نگاهی قاتلانه بیرون زد. این مرد دیگر هیچ کنترلی ندارد.",

            ["Between us, chéri, Julian Adler has been sweating through his collars all week. I saw him stuffing thick envelopes into his coat. And Pierre has been having whispered meetings by the rear door."]
                = "بین خودمان بماند شری، جولیان آدلر تمام هفته از استرس عرق می‌ریخت. دیدم پاکت‌های کلفتی را توی کتش چپاند. و پیر هم کنار در پشتی قرارهای پچ‌پچی مشکوکی داشته است.",

            ["From a clinical perspective, several guests exhibited acute sympathetic nervous arousal tonight. Manager Adler's pupils were dilated and his carotid pulse was visibly elevated. Furthermore, I detected a faint odor of cyanide near the east corridor."]
                = "از دیدگاه بالینی، چند مهمان امشب دچار برانگیختگی حاد عصبی بودند. مردمک‌های مدیر آدلر گشاد و نبض گردنش به‌وضوح بالا بود. علاوه بر این، نزدیک راهروی شرقی بوی خفیف سیانور حس کردم.",

            ["Get your pencil out, Detective: Chef Marcel was in a shouting match with Adler near the scullery about withheld salaries. And at 02:15, someone slipped through the service door without turning on lights!"]
                = "مدادت را دربیار کارآگاه: سرآشپز مارسل کنار شست‌وشوخانه سر حقوق‌های پرداخت‌نشده با آدلر دعوای لفظی شدیدی داشت. و ساعت 02:15 کسی بی‌آنکه چراغی روشن کند از در سرویس خزید تو!",

            ["We have secured the crime scene perimeter. Examine the body and question all hotel guests and staff."]
                = "محدوده صحنه جرم را کاملاً ایمن کرده‌ایم. جسد را بررسی کنید و از تمام مهمانان و کارکنان هتل بازجویی کنید.",

            ["Forensic team is still processing trace evidence around the body."]
                = "تیم پزشکی قانونی هنوز در حال بررسی آثار و بقایای اطراف جسد است.",

            ["Doorway forensics indicate the killer used a hotel keycard to enter quietly without forcing the lock."]
                = "آثار روی چارچوب در نشان می‌دهد قاتل از کارت کلید هتل استفاده کرده و بدون شکستن قفل، بی‌صدا وارد شده است.",

            // --- EVIDENCE CONFRONTATIONS (SPECIFIC & GENERIC) ---
            ["Let me examine that vial... Highly concentrated potassium cyanide in an almond vehicle. That is a lethal dose for three adult men. Such compounds require a licensed chemist's signature—or theft from a dispensary!"]
                = "بگذارید آن شیشه را ببینم... سیانور پتاسیم بسیار غلیظ در پایه بادام. این مقدار سه مرد بالغ را از پا درمی‌آورد! چنین ترکیبی یا امضای داروساز مجاز می‌خواهد، یا از داروخانه دزدیده شده!",

            ["A vial smelling of bitter almonds?! Heavens, get it away from me! My champagne tasted strange earlier—thank God I poured most of it into the fern on the terrace!"]
                = "شیشه‌ای با بوی بادام تلخ؟! وای خدای من، آن را از من دور کنید! شامپاینم زودتر طعم عجیبی داشت... خدا را شکر بیشترش را پای گلدان تراس ریختم!",

            ["Poison?! If anyone suggests that bitter almond filth came from my spice pantry, I will duel them! Bitter almond extract is kept under lock and key!"]
                = "سم؟! اگر کسی جرات کند بگوید آن کثافت بادام تلخ از انبار ادویه من آمده، با او دوئل می‌کنم! عصاره بادام تلخ من همیشه زیر قفل و کلید است!",

            ["Cyanide in an apothecary vial?! That did not come from my desk! Though... Madame Valerie did mention feeling unwell after her evening aperitif..."]
                = "سیانور در شیشه دارویی؟! این از میز من نیامده! هرچند... مادام والری اشاره کرد بعد از نوشیدنی عصرش حالش ناخوش شده بود...",

            ["A vial of lethal poison?! That is horrifying, Detective. Who would bring such deadly compounds into Meridian House?"]
                = "یک شیشه سم مهلک؟! این وحشتناک است کارآگاه. چه کسی چنین ماده مرگباری را وارد هتل مریدین کرده؟",

            ["Mon dieu! My 12-inch French meat cleaver! It vanished from my magnetic kitchen rack right after 10 o'clock! Tell me who touched my steel and I will skin them!"]
                = "مون دیو! ساطور دوازده اینچی فرانسوی من! درست بعد از ساعت ده از پایه مغناطیسی آشپزخانه غیبش زد! بگویید چه کسی دست به تیغه من زده تا پوستش را بکنم!",

            ["A culinary meat cleaver belongs in Chef Marcel's scullery, not among guests. Marcel is notoriously possessive of his cutlery."]
                = "ساطور آشپزی جایش در آشپزخانه سرآشپز مارسل است، نه میان مهمانان. مارسل به حساسیت شدید روی چاقوهایش معروف است.",

            ["A heavy kitchen cleaver with dark stains?! That clearly came from the hotel kitchen. Chef Marcel must know who touched it!"]
                = "یک ساطور سنگین آشپزخانه با لکه‌های تیره؟! مسلماً از آشپزخانه هتل آمده. سرآشپز مارسل باید بداند چه کسی دست به آن زده!",

            ["A Georgian brass candlestick? Good God, is that one of the heavy pieces from the dining table? It looks dented... Do not wave that near me!"]
                = "شمعدان برنجی جرجی؟ خدای بزرگ، این یکی از همان شمعدان‌های سنگین میز غذاخوری است؟ انگار تو رفتگی دارد... آن را جلو صورت من تکان ندهید!",

            ["Oh saints preserve us! That candlestick was on the dining sideboard earlier! Is... is that blood on the base?!"]
                = "اوه پناه بر خدا! آن شمعدان زودتر روی بوفه تالار غذاخوری بود! آیا... آیا روی پایه‌اش خون است؟!",

            ["A heavy brass candlestick... The blunt impact from such an object would be devastating."]
                = "یک شمعدان برنجی سنگین... ضربه مستقیم با چنین شیئی واقعاً مرگبار و خردکننده خواهد بود.",

            ["Ja, that's a 14-inch Stilsen wrench from my tool chest. What's it doing stained? Someone forced the padlock on my locker while I was at the boilers!"]
                = "یا، آن آچار چهارده اینچی استیلسن از جعبه ابزار خودِ من است. چرا لکه‌دار شده؟ وقتی پای دیگ‌های بخار بودم کسی قفل کمدم را شکسته!",

            ["A heavy mechanic's pipe wrench... That clearly originated from the basement utility workshop."]
                = "یک آچار لوله سنگین مکانیکی... مشخص است که از کارگاه موتورخانه زیرزمین آورده شده.",

            ["That is the master brass key! The tag was taken from my cubby board while I was inspecting the lobby! Whoever held this could enter any suite unhindered."]
                = "این کلید مادر برنجی است! وقتی لابی را سرکشی می‌کردم، تگش را از تابلوی من برداشته‌اند! هرکس این را داشته می‌توانسته بی‌مانع وارد هر سوئیتی شود.",

            ["That key! I saw it hanging on the board before dinner, but by midnight the hook was empty!"]
                = "آن کلید! پیش از شام دیدم روی تابلو آویزان است، اما تا نیمه‌شب قلابش خالی شده بود!",

            ["A room keycard... That proves the killer did not need to force the lock to enter the crime scene."]
                = "کارت کلید اتاق... این ثابت می‌کند قاتل برای ورود به صحنه جرم نیازی به شکستن قفل نداشته است.",

            ["Where did you get those documents?! That is private hotel business! You have no legal authorization to examine confidential accounting records!"]
                = "این اسناد را از کجا آورده‌اید؟! این امور خصوصی هتل است! شما هیچ مجوز قانونی برای بررسی دفاتر محرمانه حسابداری ندارید!",

            ["Mon dieu... That note! Someone was demanding five hundred pounds or threatened to ruin my reputation before Paris society!"]
                = "مون دیو... آن یادداشت! کسی پانصد پوند می‌خواست و تهدید کرده بود آبرویم را در محافل پاریس می‌برد!",

            ["My confidential testamentary draft! Yes, I intended to strike Alistair from my estate! That is my sovereign right as head of the family!"]
                = "پیش‌نویس محرمانه وصیت‌نامه‌ام! بله، قصد داشتم نام الیستر را از ارث خط بزنم! به عنوان بزرگ خاندان، این حق مسلم من است!",

            ["Bingo! That's the smoking gun! That typing matches the ribbon ink on the manager's office typewriter—I'd bet my front-page byline on it!"]
                = "بینگو! خودِ مدرک جرم است! فونت تایپش دقیقاً با جوهر نوار ماشین تحریر دفتر مدیر می‌خواند؛ سر تیتر صفحه اولم رویش شرط می‌بندم!",

            ["This document proves premeditation and a clear motive. The paper trail doesn't lie, Detective."]
                = "این سند نشان از نقشه‌ای از پیش طراحی‌شده و انگیزه‌ای روشن دارد. ردپای کاغذی هرگز دروغ نمی‌گوید کارآگاه.",

            ["Where did you uncover that?! I... I assure you that has a completely innocent explanation, Detective! Do not jump to baseless accusations!"]
                = "این را از کجا پیدا کردید؟! من... به شما اطمینان می‌دهم توضیح کاملاً بی‌گناهی دارد کارآگاه! عجولانه اتهام بی‌اساس نزنید!",

            // --- PARTNER ARTHUR FINCH (17 STUDIO LINES) ---
            ["Right behind you, Chief. Lead the way — I'll keep an eye out as we check the rooms."]
                = "پشت سرتان هستم رئیس. شما جلو بروید؛ هنگام بررسی اتاق‌ها حواسم کاملاً به اطراف هست.",

            ["Understood, Chief. I'll hold position here and keep our case notes organized. Press H whenever you want my thoughts."]
                = "بسیار خب رئیس. همین‌جا می‌مانم و یادداشت‌های پرونده را مرتب نگه می‌دارم. هر وقت نظرم را خواستید کلید H را بزنید.",

            ["Start right here at the crime scene, Chief. Examine the victim's body and forensic markers with your magnifying glass, and get Inspector Vance's scene briefing before we fan out."]
                = "از همین‌جا، از خودِ صحنه جرم شروع کنید رئیس. جسد مقتول و نشانگرهای پزشکی قانونی را با ذره‌بین بررسی کنید و پیش از جست‌وجوی هتل، گزارش بازرس ونس را بشنوید.",

            ["We still need to trace the murder weapon, Chief. Think about where that type of item belongs in a grand hotel — kitchens, dining halls, utility basements, or private suites — and search carefully with your torch."]
                = "هنوز باید رد سلاح قتل را پیدا کنیم رئیس. فکر کنید چنین وسیله‌ای در یک هتل بزرگ کجاست؛ آشپزخانه، تالار غذاخوری، موتورخانه یا سوئیت‌های خصوصی... با چراغ‌قوه با دقت بگردید.",

            ["A murder at Meridian House always has a paper trail or a stolen key, Chief. Check reception, the executive office, and nearby suites for letters, ledgers, or missing keycards."]
                = "قتل در هتل مریدین همیشه رد یک سند یا کلید دزدیده‌شده دارد رئیس. میز پذیرش، دفتر مدیریت و سوئیت‌های اطراف را برای نامه، دفتر حساب یا کارت کلید گمشده بررسی کنید.",

            ["Physical clues only tell half the story, Chief. Question at least three guests or staff members about their midnight alibis, and watch closely for anyone whose timeline clashes with another witness."]
                = "مدارک فیزیکی فقط نیمی از ماجرا را می‌گویند رئیس. دست‌کم از سه مهمان یا کارمند درباره حضورشان در نیمه‌شب بپرسید و ببینید روایت چه کسی با بقیه تناقض دارد.",

            ["You've assembled solid pieces across every Cluedo pillar, Chief! Confront your top suspects with the evidence you found, then open your Case Dossier with Tab whenever you're ready to make the final accusation."]
                = "در هر چهار رکن کلیدو سرنخ‌های محکمی جمع کرده‌اید رئیس! مدارک را جلوی مظنونان اصلی رو کنید و هر وقت آماده بودید با کلید Tab پرونده را باز کنید و اتهام نهایی را ثبت کنید.",

            ["Our notebook is still blank, Chief! Examine the victim and talk to the officers at the scene first, then bring me back whatever clues you uncover and we'll piece the puzzle together."]
                = "دفترچه‌مان هنوز خالی است رئیس! اول مقتول را معاینه کنید و با افسران صحنه صحبت کنید، بعد هر سرنخی یافتید بیاورید تا پازل را با هم بچینیم.",

            ["Show me any piece of physical evidence you've collected, Chief, and I'll help you think through where it fits."]
                = "هر مدرک فیزیکی که جمع کرده‌اید نشانم دهید رئیس تا با هم تحلیل کنیم کجای ماجرا قرار می‌گیرد.",

            ["Concentrated alkaloid poison isn't something a casual traveler carries, Chief. Think about who has medical training, access to private drinks, or a reason to poison quietly without a struggle."]
                = "سم آلکالوئید غلیظ چیزی نیست که هر مسافری همراه داشته باشد رئیس. فکر کنید چه کسی دانش پزشکی دارد، به نوشیدنی‌ها دسترسی دارد یا می‌خواسته بی‌سرصدا و بدون درگیری قتل را انجام دهد.",

            ["A heavy butcher's cleaver points straight toward the hotel kitchen and service corridors, Chief. Confront Chef Marcel and ask who was lurking near the scullery around midnight."]
                = "ساطور سنگین قصابی مستقیماً به آشپزخانه و راهروهای سرویس اشاره دارد رئیس. با سرآشپز مارسل روبه‌رو شوید و بپرسید نیمه‌شب چه کسی اطراف شست‌وشوخانه پرسه می‌زده.",

            ["A solid Georgian brass candlestick from the dining rooms — a weapon of opportunity or sudden rage. Check who visited the dining hall or upper suites late tonight."]
                = "شمعدان برنجی سنگین تالار غذاخوری... سلاحی دم‌دستی یا نشانه خشمی ناگهانی! بررسی کنید چه کسی دیروقت به تالار غذاخوری یا سوئیت‌های بالا سر زده.",

            ["A heavy engineer's pipe wrench from the boiler workshop, Chief. Either Otto knows who broke into his tool locker, or someone used the service lift to carry it upstairs unnoticed."]
                = "آچار لوله سنگین کارگاه موتورخانه است رئیس. یا اتو می‌داند چه کسی درِ کمد ابزارش را شکسته، یا کسی آن را بی‌صدا با آسانسور سرویس به طبقات بالا برده است.",

            ["A hotel keycard changes everything, Chief — the killer didn't force the lock. Press Reception and Housekeeping on who had access to the key cabinet before midnight."]
                = "کارت کلید هتل همه چیز را عوض می‌کند رئیس؛ قاتل قفل را نشکسته است! از بخش پذیرش و خانه‌داری بپرسید پیش از نیمه‌شب چه کسی به کمد کلیدها دسترسی داشته.",

            ["Follow the money and the secrets, Chief! A document like this establishes real motive. Confront whoever is tied to those papers and watch how quickly their calm mask cracks."]
                = "رد پول و رازها را بگیرید رئیس! چنین سندی انگیزه واقعی را ثابت می‌کند. هرکس به این اوراق ربط دارد را با آن روبه‌رو کنید و ببینید نقاب آرامشش چطور می‌شکند.",

            ["That's a strong piece of physical evidence, Chief. Try presenting it during suspect interviews — guilty parties almost always slip up when you put hard proof under their nose."]
                = "این مدرک فیزیکی بسیار محکمی است رئیس. هنگام بازجویی جلوی مظنونان رو کنید؛ قاتل واقعی وقتی مدرک قطعی می‌بیند تقریباً همیشه سوتی می‌دهد.",

            ["Here is how we crack a Meridian House case cleanly, Chief: solve four questions — Culprit, Weapon, Crime Scene, and Motive. Press F for your brass torch in dark rooms, hold Right-Click for your magnifying glass, press K to knock on closed doors, and press Tab anytime to review clues and submit your final accusation."]
                = "برای حل بی‌نقص پرونده مریدین چهار پرسش را روشن کنید رئیس: قاتل، سلاح، اتاق جرم و انگیزه. کلید F برای چراغ‌قوه، کلیک راست برای ذره‌بین، کلید K برای در زدن و کلید Tab برای باز کردن پرونده و ثبت اتهام نهایی.",

            // --- TOASTS & HUD STATUS ---
            ["CRIME SCENE SECURED"] = "صحنه جرم ایمن‌سازی شد",
            ["Examine the body, question the officers on scene, and solve the case within 20 minutes."]
                = "جسد را بررسی کنید، از مأموران بازجویی کنید و ظرف ۲۰ دقیقه پرونده را حل نمایید.",
            ["NEW CASE BEGUN"] = "پرونده جدید آغاز شد",
            ["A fresh investigation has commenced at Meridian House."] = "پرونده جنایی تازه‌ای در هتل مریدین آغاز شد.",
            ["TESTIMONY RECORDED"] = "اظهارات ثبت شد",
            ["LEAD ACQUIRED"] = "سرنخ جدید ثبت شد",
            ["SUSPECT REACTION"] = "واکنش مظنون",
            ["ELEVATOR ASCENDING"] = "حرکت آسانسور به بالا",
            ["ELEVATOR DESCENDING"] = "حرکت آسانسور به پایین",
            ["ELEVATOR ARRIVED"] = "آسانسور به مقصد رسید",
            ["Grand Lobby"] = "لابی بزرگ"
        };
    }
}
