using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TomorrowsCrime.Core;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Procedural.Core;
using TomorrowsCrime.Procedural.Hotel;
using TomorrowsCrime.Procedural.Mystery;
using TomorrowsCrime.Procedural.Objects;
using TomorrowsCrime.Settings;
using TomorrowsCrime.World;

namespace TomorrowsCrime.Investigation
{
    public readonly struct CluedoProgressSnapshot
    {
        public readonly bool HasCrimeSceneLead;
        public readonly bool HasWeaponLead;
        public readonly bool HasAccessOrMotiveLead;
        public readonly bool HasSufficientAlibis;
        public readonly int SuspectsQuestioned;
        public readonly int EvidenceDiscovered;
        public readonly int CompletedPillars;
        public readonly string NextObjectiveShort;

        public CluedoProgressSnapshot(
            bool scene, bool weapon, bool accessOrMotive, bool alibis,
            int suspectsQuestioned, int evidenceCount, string nextShort)
        {
            HasCrimeSceneLead = scene;
            HasWeaponLead = weapon;
            HasAccessOrMotiveLead = accessOrMotive;
            HasSufficientAlibis = alibis;
            SuspectsQuestioned = suspectsQuestioned;
            EvidenceDiscovered = evidenceCount;
            CompletedPillars = (scene ? 1 : 0) + (weapon ? 1 : 0) + (accessOrMotive ? 1 : 0) + (alibis ? 1 : 0);
            NextObjectiveShort = nextShort;
        }
    }

    /// <summary>
    /// Balanced, non-spoiler Cluedo Deduction Guidance Engine for Detective Partner Arthur Finch.
    /// Evaluates the player's actual investigation progress across the 4 classic Cluedo pillars
    /// (Crime Scene & Method, Weapon Trail, Access & Motive Trail, Suspect Alibis)
    /// and delivers graduated hints (Gentle Nudge -> Focused Wing/Category Lead -> Socratic Synthesis)
    /// without EVER spoiling the killer's identity or robbing the player of deduction.
    /// </summary>
    public static class CaseGuidanceService
    {
        public const string PartnerNpcId = "npc_assistant_arthur";

        private static readonly string[] WeaponKeywords = { "poison", "vial", "cyanide", "cleaver", "candlestick", "wrench", "weapon", "blade", "blunt" };
        private static readonly string[] AccessMotiveKeywords = { "key", "letter", "note", "blackmail", "register", "will", "document", "ledger", "invoice", "patent", "jewel", "motive" };

        private static bool IsPrepopulatedBaselineEvidence(string evidenceId)
        {
            return string.Equals(evidenceId, "evidence_police_dispatch", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(evidenceId, "evidence_initial_forensics", StringComparison.OrdinalIgnoreCase);
        }

        public static CluedoProgressSnapshot EvaluateProgress()
        {
            var knowledge = InvestigationKnowledgeService.Instance;
            var allEvidence = knowledge != null ? knowledge.GetAllDiscoveredEvidence() : Array.Empty<DiscoveredEvidenceRecord>();
            var playerEvidence = allEvidence.Where(e => e?.Definition != null && !IsPrepopulatedBaselineEvidence(e.Definition.EvidenceId)).ToList();
            var observations = knowledge != null ? knowledge.GetAllObservations() : Array.Empty<PlayerObservationEntry>();

            bool hasScene = playerEvidence.Count > 0 || observations.Any(o =>
                !string.Equals(o.ObservationId, "obs_crime_scene_arrival", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(o.SourceOrSubject, "Detective Arrival", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(o.ContextSummary) &&
                (o.ContextSummary.IndexOf("Police", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 o.ContextSummary.IndexOf("Forensic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 o.ContextSummary.IndexOf("Victim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 o.ContextSummary.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0));

            bool hasWeapon = playerEvidence.Any(e => MatchesAny(e.Definition, WeaponKeywords));
            bool hasAccessOrMotive = playerEvidence.Any(e => MatchesAny(e.Definition, AccessMotiveKeywords));

            // Also count holding the required access key in WorldStateManager
            var gt = CaseAccusationService.Instance != null ? CaseAccusationService.Instance.CurrentGroundTruth : null;
            if (!hasAccessOrMotive && gt != null && !string.IsNullOrEmpty(gt.RequiredAccessKeyId) && WorldStateManager.Instance != null)
            {
                if (WorldStateManager.Instance.Registry.TryGetState<PropLocationState>(gt.RequiredAccessKeyId, out var keyState) &&
                    keyState == PropLocationState.HeldByPlayer)
                {
                    hasAccessOrMotive = true;
                }
            }

            var questionedSuspects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var obs in observations)
            {
                if (string.IsNullOrEmpty(obs.SourceOrSubject)) continue;
                string src = obs.SourceOrSubject;
                if (src.IndexOf("Inspector Vance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    src.IndexOf("Officer ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    src.IndexOf("Arthur", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    src.IndexOf("Detective Arrival", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                questionedSuspects.Add(src);
            }

            int questionedCount = questionedSuspects.Count;
            bool hasAlibis = questionedCount >= 3;

            string nextShort;
            if (!hasScene)
            {
                nextShort = LocalizationManager.Pick(
                    "Examine crime scene & speak with police or Arthur",
                    "صحنه جرم را بررسی کنید و با پلیس یا آرتور صحبت کنید");
            }
            else if (!hasWeapon)
            {
                nextShort = LocalizationManager.Pick(
                    "Locate the physical murder weapon trail",
                    "رد سلاح فیزیکی قتل را در هتل پیدا کنید");
            }
            else if (!hasAccessOrMotive)
            {
                nextShort = LocalizationManager.Pick(
                    "Find a motive document or room keycard",
                    "سند انگیزه یا کارت کلید اتاق را بیابید");
            }
            else if (!hasAlibis)
            {
                nextShort = LocalizationManager.Pick(
                    $"Question hotel suspects ({questionedCount}/3 alibis logged)",
                    $"بازجویی از مظنونان هتل ({questionedCount}/3 اظهارات ثبت شد)");
            }
            else
            {
                string dossierTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);
                nextShort = LocalizationManager.Pick(
                    $"Cross-check clues & open {dossierTag} to accuse",
                    $"سرنخ‌ها را تطبیق دهید و با {dossierTag} اتهام بزنید");
            }

            return new CluedoProgressSnapshot(
                hasScene, hasWeapon, hasAccessOrMotive, hasAlibis,
                questionedCount, playerEvidence.Count, nextShort);
        }

        /// <summary>
        /// TIER 1 — Gentle Nudge: Guides the player's next investigative step without naming rooms or suspects.
        /// Uses fixed studio-voiced phrases so Arthur responds with instant neural audio.
        /// </summary>
        public static string GetGentleNudge()
        {
            var p = EvaluateProgress();

            if (!p.HasCrimeSceneLead)
            {
                return LocalizationManager.Pick(
                    "Start right here at the crime scene, Chief. Examine the victim's body and forensic markers with your magnifying glass, and get Inspector Vance's scene briefing before we fan out.",
                    "از همین‌جا، از خودِ صحنه جرم شروع کنید رئیس. جسد مقتول و نشانگرهای پزشکی قانونی را با ذره‌بین بررسی کنید و پیش از جست‌وجوی هتل، گزارش بازرس ونس را بشنوید.");
            }
            if (!p.HasWeaponLead)
            {
                return LocalizationManager.Pick(
                    "We still need to trace the murder weapon, Chief. Think about where that type of item belongs in a grand hotel — kitchens, dining halls, utility basements, or private suites — and search carefully with your torch.",
                    "هنوز باید رد سلاح قتل را پیدا کنیم رئیس. فکر کنید چنین وسیله‌ای در یک هتل بزرگ کجاست؛ آشپزخانه، تالار غذاخوری، موتورخانه یا سوئیت‌های خصوصی... با چراغ‌قوه با دقت بگردید.");
            }
            if (!p.HasAccessOrMotiveLead)
            {
                return LocalizationManager.Pick(
                    "A murder at Meridian House always has a paper trail or a stolen key, Chief. Check reception, the executive office, and nearby suites for letters, ledgers, or missing keycards.",
                    "قتل در هتل مریدین همیشه رد یک سند یا کلید دزدیده‌شده دارد رئیس. میز پذیرش، دفتر مدیریت و سوئیت‌های اطراف را برای نامه، دفتر حساب یا کارت کلید گمشده بررسی کنید.");
            }
            if (!p.HasSufficientAlibis)
            {
                return LocalizationManager.Pick(
                    "Physical clues only tell half the story, Chief. Question at least three guests or staff members about their midnight alibis, and watch closely for anyone whose timeline clashes with another witness.",
                    "مدارک فیزیکی فقط نیمی از ماجرا را می‌گویند رئیس. دست‌کم از سه مهمان یا کارمند درباره حضورشان در نیمه‌شب بپرسید و ببینید روایت چه کسی با بقیه تناقض دارد.");
            }

            string dossierEn = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, false);
            string dossierFa = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, true);
            return LocalizationManager.Pick(
                $"You've assembled solid pieces across every Cluedo pillar, Chief! Confront your top suspects with the evidence you found, then open your Case Dossier with {dossierEn} whenever you're ready to make the final accusation.",
                $"در هر چهار رکن کلیدو سرنخ‌های محکمی جمع کرده‌اید رئیس! مدارک را جلوی مظنونان اصلی رو کنید و هر وقت آماده بودید با {dossierFa} پرونده را باز کنید و اتهام نهایی را ثبت کنید.");
        }

        /// <summary>
        /// TIER 2 — Focused Floor/Wing Lead: Points toward the general floor and wing of ONE undiscovered
        /// crucial clue category, strictly NEVER revealing the culprit's name or solving the puzzle.
        /// </summary>
        public static string GetFocusedLeadHint()
        {
            var p = EvaluateProgress();
            var gt = CaseAccusationService.Instance != null ? CaseAccusationService.Instance.CurrentGroundTruth : null;
            var knowledge = InvestigationKnowledgeService.Instance;

            if (gt == null)
            {
                return GetGentleNudge();
            }

            // Look for an undiscovered mandatory clue link (Weapon / Motive / Access Key) and describe ONLY its floor & wing
            if (gt.RequiredEvidenceLinks != null)
            {
                var catalog = RoomObjectPlacer.GetCatalog();
                foreach (var link in gt.RequiredEvidenceLinks)
                {
                    if (link == null || string.IsNullOrEmpty(link.EvidenceId)) continue;
                    bool discovered = IsClueLinkDiscovered(link, knowledge, catalog);
                    if (discovered) continue;

                    string areaHint = DescribeFloorAndWing(link.TargetRoomId);
                    if (LocalizationManager.IsPersian)
                    {
                        string catFa = link.ClueType switch
                        {
                            "PhysicalWeapon" => "سرنخی مربوط به سلاح قتل",
                            "AccessKey" => "رد کارت کلید ورود",
                            "MotiveDocument" => "سندی مهم درباره انگیزه قتل",
                            _ => "یک مدرک فیزیکی بررسی‌نشده"
                        };
                        return SanitizeNeverLeakCulprit(
                            $"بی‌آنکه جلوتر از استنتاج شما بروم رئیس، یادداشت‌های گشت من نشان می‌دهد {catFa} جایی در {areaHint} قرار دارد. میزها و کشوها را با دقت بگردید.",
                            gt);
                    }

                    string categoryLabel = link.ClueType switch
                    {
                        "PhysicalWeapon" => "a physical weapon lead",
                        "AccessKey" => "an access keycard trail",
                        "MotiveDocument" => "a crucial motive document",
                        _ => "an unexamined physical clue"
                    };

                    return SanitizeNeverLeakCulprit(
                        $"Without jumping ahead of your deduction, Chief — my floor sweep notes point toward {categoryLabel} somewhere in the {areaHint}. Check tables, desks, and sideboards closely.",
                        gt);
                }
            }

            // If physical clues are largely discovered, focus on cross-examination & confrontation
            if (!p.HasSufficientAlibis)
            {
                if (LocalizationManager.IsPersian)
                {
                    return SanitizeNeverLeakCulprit(
                        $"مدارک فیزیکی ما خوب شکل گرفته‌اند رئیس، اما فقط {p.SuspectsQuestioned} شهادت مظنون ثبت کرده‌ایم. به لابی بزرگ و گالری طبقه اول بروید و درباره محل حضور مهمانان در نیمه‌شب بازجویی کنید.",
                        gt);
                }
                return SanitizeNeverLeakCulprit(
                    $"Our physical evidence is shaping up, Chief, but we only have {p.SuspectsQuestioned} suspect statements on record. Head down to the Grand Lobby and First Floor gallery to press the guests on their midnight whereabouts.",
                    gt);
            }

            if (LocalizationManager.IsPersian)
            {
                string methodFa = gt.Method switch
                {
                    MurderMethod.PoisonTincture => "مسمومیت با سم",
                    MurderMethod.BluntForceCandlestick => "ضربه با شمعدان برنجی سنگین",
                    MurderMethod.BluntForceWrench => "ضربه با آچار لوله صنعتی",
                    MurderMethod.SharpCleaver => "ضربه با ساطور آشپزخانه",
                    _ => "جنایت مرموز"
                };
                string dossierFa = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, true);
                return SanitizeNeverLeakCulprit(
                    $"سرنخ‌های فیزیکی را کنار هم گذاشته‌ایم رئیس. شیوه قتل «{methodFa}» بوده است؛ پرونده را با {dossierFa} مرور کنید، ببینید چه کسی انگیزه و دسترسی به آن بخش را داشته و با مدرک به سراغ مظنون اصلی بروید!",
                    gt);
            }

            string dossierEn = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, false);
            return SanitizeNeverLeakCulprit(
                $"We've uncovered the physical threads, Chief. The killer's method was {FormatMethodNeutral(gt.Method)} — review your Case Dossier with {dossierEn}, compare who had motive and access to that wing, and confront your chief suspect with the evidence!",
                gt);
        }

        /// <summary>
        /// TIER 3 — Socratic Deduction Synthesis: Reviews ONLY what the player has already discovered
        /// and poses a sharp Cluedo question to help connect the dots.
        /// </summary>
        public static string GetDeductionSynthesis()
        {
            var p = EvaluateProgress();
            var knowledge = InvestigationKnowledgeService.Instance;
            var evidence = knowledge != null ? knowledge.GetAllDiscoveredEvidence() : Array.Empty<DiscoveredEvidenceRecord>();

            if (evidence.Count == 0 && p.SuspectsQuestioned == 0)
            {
                return LocalizationManager.Pick(
                    "Our notebook is still blank, Chief! Examine the victim and talk to the officers at the scene first, then bring me back whatever clues you uncover and we'll piece the puzzle together.",
                    "دفترچه‌مان هنوز خالی است رئیس! اول مقتول را معاینه کنید و با افسران صحنه صحبت کنید، بعد هر سرنخی یافتید بیاورید تا پازل را با هم بچینیم.");
            }

            if (LocalizationManager.IsPersian)
            {
                var sbFa = new StringBuilder();
                sbFa.Append($"بیایید یافته‌هایمان را مرور کنیم رئیس: تا اینجا {p.EvidenceDiscovered} مدرک فیزیکی و {p.SuspectsQuestioned} شهادت مظنون ثبت کرده‌ایم. ");
                if (p.CompletedPillars < 4)
                {
                    sbFa.Append($"الان مهم‌ترین گام بعدی ما این است: {p.NextObjectiveShort}. ");
                }
                sbFa.Append("مثلث کلاسیک کلیدو را از خود بپرسید: چه کسی انگیزه داشت، چه کسی به آن سلاح دسترسی داشت، و روایت نیمه‌شب چه کسی در مواجهه فرو می‌ریزد؟");
                return sbFa.ToString();
            }

            var sb = new StringBuilder();
            sb.Append($"Let's lay out what we have so far, Chief: {p.EvidenceDiscovered} physical clue");
            if (p.EvidenceDiscovered != 1) sb.Append("s");
            sb.Append($" and {p.SuspectsQuestioned} witness alibi");
            if (p.SuspectsQuestioned != 1) sb.Append("s");
            sb.Append(". ");

            if (evidence.Count > 0)
            {
                int showCount = Math.Min(3, evidence.Count);
                sb.Append("Key items on our board: ");
                for (int i = 0; i < showCount; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(evidence[i].Definition.DisplayName);
                }
                sb.Append(". ");
            }

            if (p.CompletedPillars < 4)
            {
                sb.Append($"Right now our clearest gap is: {p.NextObjectiveShort}. ");
            }

            sb.Append("Ask yourself the classic Cluedo triangle: who had the motive, who could reach that weapon, and whose midnight alibi falls apart when confronted?");
            return sb.ToString();
        }

        /// <summary>
        /// Gives Arthur's sharp, non-spoiler forensic commentary when the player discusses a discovered clue with him.
        /// </summary>
        public static string GetEvidenceAnalysis(EvidenceDefinition clue)
        {
            if (clue == null)
            {
                return LocalizationManager.Pick(
                    "Show me any piece of physical evidence you've collected, Chief, and I'll help you think through where it fits.",
                    "هر مدرک فیزیکی که جمع کرده‌اید نشانم دهید رئیس تا با هم تحلیل کنیم کجای ماجرا قرار می‌گیرد.");
            }

            string n = (clue.DisplayName ?? "").ToLowerInvariant();
            string id = (clue.EvidenceId ?? "").ToLowerInvariant();

            var gt = CaseAccusationService.Instance != null ? CaseAccusationService.Instance.CurrentGroundTruth : null;

            if (n.Contains("poison") || n.Contains("vial") || n.Contains("cyanide") || id.Contains("poison"))
            {
                return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                    "Concentrated alkaloid poison isn't something a casual traveler carries, Chief. Think about who has medical training, access to private drinks, or a reason to poison quietly without a struggle.",
                    "سم آلکالوئید غلیظ چیزی نیست که هر مسافری همراه داشته باشد رئیس. فکر کنید چه کسی دانش پزشکی دارد، به نوشیدنی‌ها دسترسی دارد یا می‌خواسته بی‌سرصدا و بدون درگیری قتل را انجام دهد."), gt);
            }
            if (n.Contains("cleaver") || id.Contains("cleaver"))
            {
                return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                    "A heavy butcher's cleaver points straight toward the hotel kitchen and service corridors, Chief. Speak with the kitchen staff and ask who was lurking near the scullery around midnight.",
                    "ساطور سنگین قصابی مستقیماً به آشپزخانه و راهروهای سرویس اشاره دارد رئیس. با کارکنان آشپزخانه صحبت کنید و بپرسید نیمه‌شب چه کسی اطراف شست‌وشوخانه پرسه می‌زده."), gt);
            }
            if (n.Contains("candlestick") || id.Contains("candlestick"))
            {
                return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                    "A solid Georgian brass candlestick from the dining rooms — a weapon of opportunity or sudden rage. Check who visited the dining hall or upper suites late tonight.",
                    "شمعدان برنجی سنگین تالار غذاخوری... سلاحی دم‌دستی یا نشانه خشمی ناگهانی! بررسی کنید چه کسی دیروقت به تالار غذاخوری یا سوئیت‌های بالا سر زده."), gt);
            }
            if (n.Contains("wrench") || id.Contains("wrench"))
            {
                return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                    "A heavy engineer's pipe wrench from the boiler workshop, Chief. Either the engineering staff know who broke into the tool locker, or someone used the service lift to carry it upstairs unnoticed.",
                    "آچار لوله سنگین کارگاه موتورخانه است رئیس. یا بخش تأسیسات می‌داند چه کسی درِ کمد ابزار را شکسته، یا کسی آن را بی‌صدا با آسانسور سرویس به طبقات بالا برده است."), gt);
            }
            if (n.Contains("key") || id.Contains("key"))
            {
                return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                    "A hotel keycard changes everything, Chief — the killer didn't force the lock. Press Reception and Housekeeping on who had access to the key cabinet before midnight.",
                    "کارت کلید هتل همه چیز را عوض می‌کند رئیس؛ قاتل قفل را نشکسته است! از بخش پذیرش و خانه‌داری بپرسید پیش از نیمه‌شب چه کسی به کمد کلیدها دسترسی داشته."), gt);
            }
            if (n.Contains("letter") || n.Contains("note") || n.Contains("blackmail") || n.Contains("register") || n.Contains("will") || id.Contains("letter"))
            {
                return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                    "Follow the money and the secrets, Chief! A document like this establishes real motive. Confront whoever is tied to those papers and watch how quickly their calm mask cracks.",
                    "رد پول و رازها را بگیرید رئیس! چنین سندی انگیزه واقعی را ثابت می‌کند. هرکس به این اوراق ربط دارد را با آن روبه‌رو کنید و ببینید نقاب آرامشش چطور می‌شکند."), gt);
            }

            return SanitizeNeverLeakCulprit(LocalizationManager.Pick(
                "That's a strong piece of physical evidence, Chief. Try presenting it during suspect interviews — guilty parties almost always slip up when you put hard proof under their nose.",
                "این مدرک فیزیکی بسیار محکمی است رئیس. هنگام بازجویی جلوی مظنونان رو کنید؛ قاتل واقعی وقتی مدرک قطعی می‌بیند تقریباً همیشه سوتی می‌دهد."), gt);
        }

        public static string GetFieldManualTip()
        {
            string torchEn = InputBindings.GetSpokenKeyName(ControlAction.Flashlight, false);
            string magEn = InputBindings.GetSpokenKeyName(ControlAction.Magnifier, false);
            string knockEn = InputBindings.GetSpokenKeyName(ControlAction.KnockDoor, false);
            string dossierEn = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, false);

            string torchFa = InputBindings.GetSpokenKeyName(ControlAction.Flashlight, true);
            string magFa = InputBindings.GetSpokenKeyName(ControlAction.Magnifier, true);
            string knockFa = InputBindings.GetSpokenKeyName(ControlAction.KnockDoor, true);
            string dossierFa = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, true);

            return LocalizationManager.Pick(
                $"Here is how we crack a Meridian House case cleanly, Chief: solve four questions — Culprit, Weapon, Crime Scene, and Motive. Press {torchEn} for your brass torch in dark rooms, hold {magEn} for your magnifying glass, press {knockEn} to knock on closed doors, and press {dossierEn} anytime to review clues and submit your final accusation.",
                $"برای حل بی‌نقص پرونده مریدین چهار پرسش را روشن کنید رئیس: قاتل، سلاح، اتاق جرم و انگیزه. {torchFa} برای چراغ‌قوه، {magFa} برای ذره‌بین، {knockFa} برای در زدن و {dossierFa} برای باز کردن پرونده و ثبت اتهام نهایی.");
        }

        /// <summary>
        /// Converts a room ID into a helpful, non-pinpoint Floor + Wing region description.
        /// </summary>
        public static string DescribeFloorAndWing(string roomId)
        {
            bool isFa = LocalizationManager.IsPersian;
            if (string.IsNullOrEmpty(roomId))
                return isFa ? "راهروهای اصلی هتل" : "the main hotel corridors";

            // Try dynamic room lookup first so floor numbers match the live layout
            var inv = GameSessionManager.Instance != null ? GameSessionManager.Instance.CurrentInvestigation : null;
            if (inv != null && inv.Rooms != null)
            {
                var room = inv.Rooms.Find(r => string.Equals(r.RoomId, roomId, StringComparison.OrdinalIgnoreCase));
                if (room != null)
                {
                    if (isFa)
                    {
                        string floorFa = room.FloorIndex switch
                        {
                            0 => "طبقه همکف",
                            1 => "طبقه اول",
                            2 => "طبقه دوم",
                            3 => "طبقه سوم (پنت‌هاوس)",
                            _ => $"طبقه {room.FloorIndex}"
                        };
                        string wingFa = room.Bounds.center.x < -5f ? "بال غربی"
                                      : room.Bounds.center.x > 5f ? "بال شرقی"
                                      : "تالار مرکزی";
                        return $"{floorFa} ({wingFa})";
                    }

                    string floorName = room.FloorIndex switch
                    {
                        0 => "Ground Floor",
                        1 => "First Floor",
                        2 => "Second Floor",
                        3 => "Third Floor Penthouse",
                        _ => $"Floor {room.FloorIndex}"
                    };
                    string wing = room.Bounds.center.x < -5f ? "West Wing"
                                : room.Bounds.center.x > 5f ? "East Wing"
                                : "Central Hall";
                    return $"{floorName} ({wing})";
                }
            }

            string lower = roomId.ToLowerInvariant();
            if (lower.Contains("kitchen") || lower.Contains("dining") || lower.Contains("conservatory"))
                return isFa ? "طبقه همکف (بال غربی — تالار غذاخوری و آشپزخانه)" : "Ground Floor (West Wing — Dining & Kitchen area)";
            if (lower.Contains("office") || lower.Contains("utility") || lower.Contains("boiler"))
                return isFa ? "طبقه همکف (بال شرقی — دفتر مدیریت و موتورخانه)" : "Ground Floor (East Wing — Staff Office & Utility area)";
            if (lower.Contains("lobby") || lower.Contains("reception") || lower.Contains("bar"))
                return isFa ? "طبقه همکف (لابی بزرگ و پذیرش)" : "Ground Floor (Central Lobby & Reception)";
            if (lower.Contains("library") || lower.Contains("101") || lower.Contains("103"))
                return isFa ? "طبقه اول (بال غربی — کتابخانه و سوئیت‌ها)" : "First Floor (West Wing — Library & Guest Suites)";
            if (lower.Contains("102") || lower.Contains("housekeeping"))
                return isFa ? "طبقه اول (بال شرقی — سوئیت ویژه و خانه‌داری)" : "First Floor (East Wing — VIP Suite & Housekeeping)";
            if (lower.Contains("201") || lower.Contains("202") || lower.Contains("203") || lower.Contains("204"))
                return isFa ? "طبقه دوم — سوئیت‌ها" : "Second Floor Suites";
            if (lower.Contains("301") || lower.Contains("302") || lower.Contains("penthouse"))
                return isFa ? "طبقه سوم — پنت‌هاوس" : "Third Floor Penthouse";

            return isFa ? "طبقات اصلی هتل" : "the main hotel floors";
        }

        private static string FormatMethodNeutral(MurderMethod method)
        {
            return method switch
            {
                MurderMethod.PoisonTincture => "poisoning",
                MurderMethod.BluntForceCandlestick => "a heavy blunt brass strike",
                MurderMethod.BluntForceWrench => "a heavy industrial blunt strike",
                MurderMethod.SharpCleaver => "a heavy kitchen blade",
                _ => "foul play"
            };
        }

        private static bool MatchesAny(EvidenceDefinition def, string[] keywords)
        {
            if (def == null) return false;
            string combined = ((def.EvidenceId ?? "") + " " + (def.DisplayName ?? "") + " " + (def.ShortDescription ?? "")).ToLowerInvariant();
            foreach (var kw in keywords)
            {
                if (combined.Contains(kw)) return true;
            }
            return false;
        }

        private static bool IsClueLinkDiscovered(
            EvidenceClueLink link,
            InvestigationKnowledgeService knowledge,
            List<ObjectDefinition> catalog)
        {
            if (link == null) return true;

            if (knowledge != null && !string.IsNullOrEmpty(link.EvidenceId) && knowledge.HasDiscoveredEvidence(link.EvidenceId))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(link.AssociatedObjectId))
            {
                if (catalog != null && knowledge != null)
                {
                    var objDef = catalog.Find(o => string.Equals(o.ObjectId, link.AssociatedObjectId, StringComparison.OrdinalIgnoreCase));
                    if (objDef != null && !string.IsNullOrEmpty(objDef.LinkedEvidenceId) && knowledge.HasDiscoveredEvidence(objDef.LinkedEvidenceId))
                    {
                        return true;
                    }
                }

                if (string.Equals(link.ClueType, "AccessKey", StringComparison.OrdinalIgnoreCase) &&
                    WorldStateManager.Instance != null &&
                    WorldStateManager.Instance.Registry.TryGetState<PropLocationState>(link.AssociatedObjectId, out var keyState) &&
                    keyState == PropLocationState.HeldByPlayer)
                {
                    return true;
                }
            }

            return false;
        }

        private static string SanitizeNeverLeakCulprit(string hint, MysteryGroundTruth gt)
        {
            if (string.IsNullOrEmpty(hint) || gt == null || string.IsNullOrEmpty(gt.CulpritName)) return hint;
            string replacement = LocalizationManager.Pick("the prime suspect", "مظنون اصلی");
            if (hint.IndexOf(gt.CulpritName, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                hint = Regex.Replace(hint, Regex.Escape(gt.CulpritName), replacement, RegexOptions.IgnoreCase);
            }
            if (LocalizationManager.IsPersian)
            {
                string faCulprit = LocalizationManager.TranslateProperName(gt.CulpritName);
                if (!string.IsNullOrEmpty(faCulprit) && hint.IndexOf(faCulprit, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hint = Regex.Replace(hint, Regex.Escape(faCulprit), replacement, RegexOptions.IgnoreCase);
                }
            }
            return hint;
        }
    }
}
