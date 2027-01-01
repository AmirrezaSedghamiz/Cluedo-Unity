using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Notebook
{
    public enum NotebookSection
    {
        EvidenceLibrary,
        LoopTimeline,
        DeductionBoard,
        HypothesisManager,
        FieldNotes,
        AccusationBoard
    }

    /// <summary>
    /// Streamlined, modern Investigation Workspace 2.0 for Tomorrow's Crime.
    /// Senior Game Designer & Programmer overhaul:
    /// - High signal-to-noise ratio: Eliminated walls of explanatory text and duplicate buttons.
    /// - Dynamic responsive layout: Expansive full-width canvas for Deduction and Accusation boards,
    ///   docked inspector for Evidence Archive.
    /// - Intuitive 3-step deductive connection tool replacing overflowing button grids.
    /// - Sleek 2x2 Cluedo Accusation Case Board with instant visual feedback.
    /// - Fast keyboard navigation and telegraphic case-dossier cards.
    /// </summary>
    public class InvestigationWorkspaceView : MonoBehaviour
    {
        [Header("State")]
        [SerializeField] private NotebookSection activeSection = NotebookSection.EvidenceLibrary;

        // Navigation & Filter state
        private string _evidenceCategoryFilter = "All";
        private string _selectedEvidenceId;
        private Vector2 _evidenceScroll;
        private Vector2 _timelineScroll;
        private Vector2 _hypothesesScroll;
        private Vector2 _boardScroll;
        private Vector2 _notesScroll;

        // Loop comparison state
        private bool _isComparisonMode = false;
        private int _comparisonLoopA = 1;
        private int _comparisonLoopB = 2;

        // Deduction board authoring state
        private int _sourceClueIndex = 0;
        private int _targetClueIndex = 1;
        private EvidenceRelationshipType _newRelType = EvidenceRelationshipType.Supports;
        private string _newRelExplanation = "";

        // Hypothesis authoring state
        private string _newHypoTitle = "";
        private string _newHypoExplanation = "";
        private readonly HashSet<string> _selectedSupportingEvidence = new();
        private bool _isEditingHypothesis = false;
        private string _editingHypoId = "";

        // Accusation state
        private string _accusedSuspect = "Concierge Pierre";
        private string _chosenWeapon = "Heavy Meat Cleaver";
        private string _chosenRoom = "Room 102 VIP Suite";
        private string _chosenMotive = "Blackmail Silence";
        private Vector2 _accusationScroll = Vector2.zero;
        private Vector2 _rightDetailScroll = Vector2.zero;
        private readonly Vector2[] _pillarScrolls = new Vector2[4];

        // Cached GUIStyles to avoid per-frame allocations in OnGUI
        private GUIStyle _topBarTitleStyle;
        private GUIStyle _topBarStatusStyle;
        private GUIStyle _sectionTabStyle;
        private GUIStyle _visualCardLabelStyle;
        private GUIStyle _summaryLabelStyle;

        public void SelectAccusationSuspect(string suspectName)
        {
            _accusedSuspect = suspectName;
            activeSection = NotebookSection.AccusationBoard;
        }

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.InvestigationNotebook) return;

            UITheme.ApplySkinFonts();
            // Full screen backdrop
            Rect fullScreen = new Rect(0, 0, Screen.width, Screen.height);
            UITheme.DrawSolidRect(fullScreen, UITheme.MeridianMidnight);

            // Top Header Bar (50px)
            float topBarHeight = 50f;
            DrawTopBar(topBarHeight);

            // Left Navigation Bar (205px)
            float navWidth = 205f;
            float mainHeight = Screen.height - topBarHeight;
            Rect navRect = new Rect(0, topBarHeight, navWidth, mainHeight);
            DrawNavigationColumn(navRect);

            // Dynamic Workspace Layout:
            // Evidence Library gets a docked 280px Right Inspector;
            // Deduction Board, Accusation Board, Timeline, and Notes get the FULL available width!
            bool showRightInspector = (activeSection == NotebookSection.EvidenceLibrary);
            float rightInspectorWidth = showRightInspector ? Mathf.Min(300f, Screen.width * 0.28f) : 0f;
            float centerWidth = Screen.width - navWidth - rightInspectorWidth;

            Rect centerRect = new Rect(navWidth, topBarHeight, centerWidth, mainHeight);
            DrawCenterWorkspace(centerRect);

            if (showRightInspector)
            {
                Rect rightRect = new Rect(navWidth + centerWidth, topBarHeight, rightInspectorWidth, mainHeight);
                DrawRightDetailPanel(rightRect);
            }
        }

        private void DrawTopBar(float height)
        {
            Rect barRect = new Rect(0, 0, Screen.width, height);
            UITheme.DrawSolidRect(barRect, UITheme.ObsidianSurface);
            UITheme.DrawBorder(barRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.7f), 1f);

            bool isFa = LocalizationManager.IsPersian;

            // Left Title (clamped clear of right clock & return button)
            float titleW = Mathf.Clamp(Screen.width - 372f, 160f, 380f);
            Rect titleRect = new Rect(16f, 12f, titleW, 26f);
            _topBarTitleStyle ??= new GUIStyle(UITheme.TitleStyle)
            {
                fontSize = 15,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_topBarTitleStyle, isDisplay: true);
            _topBarTitleStyle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(titleRect,
                UITheme.T("MERIDIAN HOUSE <size=12><color=#D4AF37>• CASE DOSSIER</color></size>",
                          "هتل مریدین <size=12><color=#D4AF37>• پرونده کارآگاهی</color></size>"), _topBarTitleStyle);

            // Clock Status
            var simMgr = SimulationManager.Instance;
            float remaining = simMgr != null && simMgr.Clock != null ? simMgr.Clock.RemainingSeconds : 1200f;
            int remMin = (int)(remaining / 60f);
            int remSec = (int)(remaining % 60f);

            Rect statusRect = new Rect(Screen.width - 340f, 14f, 210f, 22f);
            _topBarStatusStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            UITheme.EnsureFont(_topBarStatusStyle);
            _topBarStatusStyle.alignment = TextAnchor.MiddleRight;
            GUI.Label(statusRect,
                UITheme.T($"TIME LEFT  •  <color=#F5D973>{remMin:D2}:{remSec:D2}</color>",
                          $"زمان باقی‌مانده  •  <color=#F5D973>{remMin:D2}:{remSec:D2}</color>"), _topBarStatusStyle);

            // Return Button
            Rect closeBtnRect = new Rect(Screen.width - 115f, 9f, 100f, 32f);
            if (UITheme.DrawLuxeButton(closeBtnRect, UITheme.T("RETURN [ESC]", "بازگشت [ESC]"), isPrimary: true))
            {
                UIManager.Instance.SetState(UIState.InGameHUD);
            }
        }

        private void DrawNavigationColumn(Rect rect)
        {
            UITheme.DrawSolidRect(rect, UITheme.ObsidianSurface);
            UITheme.DrawBorder(rect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.4f), 1f);

            var knowledge = InvestigationKnowledgeService.Instance;
            int clueCount = knowledge != null ? knowledge.EvidenceCount : 0;
            int obsCount = knowledge != null ? knowledge.ObservationCount : 0;
            int hypoCount = knowledge != null ? knowledge.HypothesisCount : 0;
            int relCount = knowledge != null ? knowledge.RelationshipCount : 0;

            GUILayout.BeginArea(new Rect(rect.x + 8f, rect.y + 12f, rect.width - 16f, rect.height - 24f));

            GUILayout.Label(UITheme.T("SECTIONS", "بخش‌های پرونده"), UITheme.SubHeaderStyle);
            GUILayout.Space(6f);

            DrawSectionTab(UITheme.T($"Clues & Forensics ({clueCount})", $"سرنخ‌ها و مدارک ({clueCount})"), NotebookSection.EvidenceLibrary);
            DrawSectionTab(UITheme.T($"Case Timeline ({obsCount})", $"خط زمانی پرونده ({obsCount})"), NotebookSection.LoopTimeline);
            DrawSectionTab(UITheme.T($"Connections ({relCount})", $"ارتباط سرنخ‌ها ({relCount})"), NotebookSection.DeductionBoard);
            DrawSectionTab(UITheme.T($"Theories ({hypoCount})", $"فرضیه‌ها ({hypoCount})"), NotebookSection.HypothesisManager);
            DrawSectionTab(UITheme.T("Field Notes", "یادداشت‌های کارآگاه"), NotebookSection.FieldNotes);

            GUILayout.Space(14f);
            DrawSectionTab(UITheme.T("• Make Accusation", "• ثبت اتهام نهایی"), NotebookSection.AccusationBoard, isHighlight: true);

            GUILayout.EndArea();
        }

        private void DrawSectionTab(string label, NotebookSection section, bool isHighlight = false)
        {
            bool isActive = activeSection == section;
            Color textColor = isActive ? UITheme.MeridianMidnight : (isHighlight ? UITheme.StatusAmber : UITheme.TextIvory);
            Color bgColor = isActive ? (isHighlight ? UITheme.StatusAmber : UITheme.PolishedBrass) : UITheme.ObsidianSurfaceLight;

            Rect btnRect = GUILayoutUtility.GetRect(new GUIContent(label), GUIStyle.none, GUILayout.Height(38f));
            UITheme.DrawSolidRect(btnRect, bgColor);
            UITheme.DrawBorder(btnRect, isActive ? UITheme.BrassHighlight : new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.30f), 1f);
            if (isActive)
            {
                UITheme.DrawSolidRect(new Rect(btnRect.x, btnRect.y, 4f, btnRect.height), UITheme.BrassHighlight);
            }

            _sectionTabStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 12,
                padding = new RectOffset(14, 6, 0, 0)
            };
            UITheme.EnsureFont(_sectionTabStyle);
            _sectionTabStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _sectionTabStyle.fontStyle = (isActive || isHighlight) ? FontStyle.Bold : FontStyle.Normal;
            _sectionTabStyle.normal.textColor = textColor;
            GUI.Label(btnRect, label, _sectionTabStyle);

            if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
            {
                if (activeSection != section)
                {
                    activeSection = section;
                    TomorrowsCrime.Audio.AudioManager.Instance?.PlayPaperRustle();
                }
                if (UIManager.Instance != null) UIManager.Instance.IsTypingInField = false;
            }

            GUILayout.Space(3f);
        }

        private void DrawCenterWorkspace(Rect rect)
        {
            UITheme.DrawSolidRect(rect, UITheme.MeridianMidnight);
            UITheme.DrawBorder(rect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f), 1f);

            Rect contentRect = new Rect(rect.x + 14f, rect.y + 12f, rect.width - 28f, rect.height - 24f);

            switch (activeSection)
            {
                case NotebookSection.EvidenceLibrary:
                    DrawEvidenceLibrary(contentRect);
                    break;
                case NotebookSection.LoopTimeline:
                    DrawLoopTimeline(contentRect);
                    break;
                case NotebookSection.DeductionBoard:
                    DrawDeductionBoard(contentRect);
                    break;
                case NotebookSection.HypothesisManager:
                    DrawHypothesisManager(contentRect);
                    break;
                case NotebookSection.FieldNotes:
                    DrawFieldNotes(contentRect);
                    break;
                case NotebookSection.AccusationBoard:
                    DrawAccusationBoard(contentRect);
                    break;
            }
        }

        // ==========================================
        // SECTION 1: EVIDENCE LIBRARY
        // ==========================================
        private void DrawEvidenceLibrary(Rect rect)
        {
            GUILayout.BeginArea(rect);

            // Filter bar (responsive widths so chips never overflow narrow columns)
            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("FILTER:", "فیلتر:"), UITheme.SubHeaderStyle, GUILayout.Width(52f), GUILayout.Height(28f));
            string[] filters = { "All", "Forensics", "Documents", "Keys", "Weapons", "Tools", "Items" };
            float chipW = Mathf.Max(42f, (rect.width - 80f) / filters.Length - 3f);
            foreach (var f in filters)
            {
                bool isSel = _evidenceCategoryFilter == f;
                var style = isSel ? UITheme.CompactPrimaryButtonStyle : UITheme.CompactButtonStyle;
                string fLabel = LocalizationManager.IsPersian ? UITheme.Shape(LocalizationManager.TranslateCategory(f)) : f;
                if (GUILayout.Button(fLabel, style, GUILayout.Height(28f), GUILayout.Width(chipW)))
                {
                    _evidenceCategoryFilter = f;
                    TomorrowsCrime.Audio.AudioManager.Instance?.PlayPaperRustle();
                }
                GUILayout.Space(2f);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            var knowledge = InvestigationKnowledgeService.Instance;
            var evidenceList = knowledge != null ? knowledge.GetAllDiscoveredEvidence() : Array.Empty<DiscoveredEvidenceRecord>();

            var filtered = evidenceList
                .Where(e => MatchesEvidenceCategory(e.Definition.Category, _evidenceCategoryFilter))
                .ToList();

            if (filtered.Count == 0)
            {
                string interactTag = InputBindings.GetBracketTag(ControlAction.Interact);
                DrawEmptyState(
                    UITheme.T("NO CLUES CATALOGED", "هیچ سرنخی ثبت نشده است"),
                    UITheme.T($"Investigate hotel rooms in first-person mode. Press {interactTag} on objects to inspect and catalog clues.",
                              $"اتاق‌های هتل را بررسی کنید و برای ثبت مدارک روی اشیا کلید {interactTag} را بزنید."));
            }
            else
            {
                if (string.IsNullOrEmpty(_selectedEvidenceId) && filtered.Count > 0)
                {
                    _selectedEvidenceId = filtered[0].Definition.EvidenceId;
                }

                _evidenceScroll = GUILayout.BeginScrollView(_evidenceScroll);
                foreach (var record in filtered)
                {
                    bool isSelected = _selectedEvidenceId == record.Definition.EvidenceId;
                    var cardStyle = isSelected ? UITheme.CardSelectedStyle : UITheme.CardStyle;
                    var def = record.Definition;

                    GUILayout.BeginHorizontal(cardStyle);

                    // Left: Framed 3D Studio Evidence Photo Thumbnail
                    Rect thumbRect = GUILayoutUtility.GetRect(98f, 70f, GUILayout.Width(98f), GUILayout.Height(70f));
                    Texture2D thumb = UITheme.LoadEvidenceThumbnail(def.EvidenceId + " " + def.DisplayName, def.Category);
                    UITheme.DrawFramedPhoto(thumbRect, thumb, def.Category, isSelected);
                    if (GUI.Button(thumbRect, GUIContent.none, GUIStyle.none))
                    {
                        _selectedEvidenceId = def.EvidenceId;
                    }

                    GUILayout.Space(10f);

                    // Right: Readable Metadata & Action Row
                    GUILayout.BeginVertical();
                    GUILayout.BeginHorizontal();
                    string evNameDisplay = UITheme.Shape($"<b>{UITheme.FormatReadableText(def.DisplayName)}</b>");
                    GUILayout.Label(evNameDisplay, UITheme.SubHeaderStyle);
                    GUILayout.FlexibleSpace();
                    string catDisplay = LocalizationManager.IsPersian
                        ? UITheme.Shape(LocalizationManager.TranslateCategory(def.Category))
                        : def.Category.ToUpper();
                    GUILayout.Box(catDisplay, UITheme.BadgeStyle, GUILayout.Height(20f), GUILayout.MinWidth(68f));
                    GUILayout.EndHorizontal();

                    GUILayout.Space(3f);
                    GUILayout.Label(UITheme.Shape(UITheme.FormatReadableText(def.ShortDescription), 52), UITheme.BodyStyle);

                    GUILayout.Space(5f);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(UITheme.T($"Case Log • {record.GetFormattedTimestamp()}", $"ثبت‌شده • {record.GetFormattedTimestamp()}"), UITheme.BodyMutedStyle, GUILayout.Height(26f));
                    GUILayout.FlexibleSpace();

                    string inspBtn = isSelected ? UITheme.T("• Selected", "• انتخاب‌شده") : UITheme.T("Inspect", "بررسی");
                    if (GUILayout.Button(inspBtn, isSelected ? UITheme.CompactPrimaryButtonStyle : UITheme.CompactButtonStyle, GUILayout.Width(94f), GUILayout.Height(26f)))
                    {
                        _selectedEvidenceId = def.EvidenceId;
                        TomorrowsCrime.Audio.AudioManager.Instance?.PlayPaperRustle();
                    }
                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();

                    GUILayout.EndHorizontal();
                    GUILayout.Space(5f);
                }
                GUILayout.EndScrollView();
            }

            GUILayout.EndArea();
        }

        // ==========================================
        // SECTION 2: TIMELINE & LOOP COMPARISON
        // ==========================================
        private void DrawLoopTimeline(Rect rect)
        {
            GUILayout.BeginArea(rect);

            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("OBSERVATION TIMELINE", "گاه‌شمار مشاهدات"), UITheme.HeaderStyle);
            GUILayout.FlexibleSpace();

            string toggleLabel = _isComparisonMode
                ? UITheme.T("Chronological View", "نمای زمانی")
                : UITheme.T("Compare Loops Side-by-Side", "مقایسه نوبت‌ها");
            if (GUILayout.Button(toggleLabel, UITheme.PrimaryButtonStyle, GUILayout.Height(24f)))
            {
                _isComparisonMode = !_isComparisonMode;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            var knowledge = InvestigationKnowledgeService.Instance;
            var allObservations = knowledge != null ? knowledge.GetAllObservations() : Array.Empty<PlayerObservationEntry>();

            if (allObservations.Count == 0)
            {
                DrawEmptyState(
                    UITheme.T("NO WITNESSED EVENTS", "رویدادی مشاهده نشده است"),
                    UITheme.T("Actions you observe inside Meridian House (suspect movements, door interactions) are automatically recorded here.",
                              "رفتارها و مشاهدات شما در هتل مریدین به‌طور خودکار در اینجا ثبت می‌شوند."));
                GUILayout.EndArea();
                return;
            }

            if (_isComparisonMode)
            {
                DrawLoopComparisonView(knowledge);
            }
            else
            {
                DrawChronologicalTimeline(allObservations);
            }

            GUILayout.EndArea();
        }

        private void DrawChronologicalTimeline(IReadOnlyList<PlayerObservationEntry> observations)
        {
            var grouped = observations.GroupBy(o => o.LoopIndex).OrderBy(g => g.Key);
            _timelineScroll = GUILayout.BeginScrollView(_timelineScroll);

            foreach (var group in grouped)
            {
                GUILayout.BeginVertical(UITheme.CardStyle);
                GUILayout.Label(UITheme.T($"<b>LOOP {group.Key:D2}</b>", $"<b>نوبت {group.Key:D2}</b>"), UITheme.SubHeaderStyle);
                GUILayout.Space(4f);

                foreach (var obs in group.OrderBy(o => o.SimTime))
                {
                    GUILayout.BeginHorizontal(UITheme.CardSelectedStyle);
                    GUILayout.Label($"<b>{obs.GetFormattedTimestamp()}</b>", UITheme.BodyStyle, GUILayout.Width(50f));
                    string badge = obs.Method == ObservationMethod.DirectInspection
                        ? UITheme.T("INSPECTED", "بررسی‌شده")
                        : UITheme.T("WITNESSED", "مشاهده‌شده");
                    GUILayout.Box(badge, UITheme.BadgeStyle, GUILayout.Width(84f), GUILayout.Height(18f));
                    GUILayout.Space(6f);
                    GUILayout.Label(UITheme.Shape(LocalizationManager.IsPersian ? LocalizationManager.TranslateDynamicTerms(obs.Description) : obs.Description), UITheme.BodyStyle);
                    GUILayout.EndHorizontal();
                    GUILayout.Space(2f);
                }

                GUILayout.EndVertical();
                GUILayout.Space(6f);
            }

            GUILayout.EndScrollView();
        }

        private void DrawLoopComparisonView(InvestigationKnowledgeService knowledge)
        {
            GUILayout.BeginHorizontal(UITheme.CardStyle);
            GUILayout.Label(UITheme.T("Compare Loops:", "مقایسه نوبت‌ها:"), UITheme.BodyStyle, GUILayout.Width(108f));
            GUILayout.Label(UITheme.T("A:", "الف:"), UITheme.BodyMutedStyle, GUILayout.Width(24f));
            if (int.TryParse(GUILayout.TextField(_comparisonLoopA.ToString(), GUILayout.Width(35f)), out int la)) _comparisonLoopA = Mathf.Max(1, la);
            GUILayout.Space(8f);
            GUILayout.Label(UITheme.T("B:", "ب:"), UITheme.BodyMutedStyle, GUILayout.Width(24f));
            if (int.TryParse(GUILayout.TextField(_comparisonLoopB.ToString(), GUILayout.Width(35f)), out int lb)) _comparisonLoopB = Mathf.Max(1, lb);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            var comparison = knowledge.CompareLoops(_comparisonLoopA, _comparisonLoopB);

            if (comparison.Count == 0)
            {
                DrawEmptyState(
                    UITheme.T("NO COMPARABLE OBSERVATIONS", "مشاهده مشابهی وجود ندارد"),
                    UITheme.T($"No overlapping observations recorded between Loop {_comparisonLoopA} and Loop {_comparisonLoopB}.",
                              $"مشاهده مشترکی بین نوبت {_comparisonLoopA} و نوبت {_comparisonLoopB} ثبت نشده است."));
                return;
            }

            _timelineScroll = GUILayout.BeginScrollView(_timelineScroll);
            foreach (var item in comparison)
            {
                GUILayout.BeginVertical(UITheme.CardStyle);
                GUILayout.BeginHorizontal();
                GUILayout.Label(UITheme.Shape($"<b>{item.ObservationId}</b>: {item.ComparisonSummary}"), UITheme.SubHeaderStyle);
                GUILayout.FlexibleSpace();
                string tag = item.HasDivergence ? UITheme.T("DIVERGENT", "متفاوت") : UITheme.T("IDENTICAL", "یکسان");
                GUILayout.Box(tag, UITheme.BadgeStyle, GUILayout.Height(18f));
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                GUILayout.Space(4f);
            }
            GUILayout.EndScrollView();
        }

        // ==========================================
        // SECTION 3: DEDUCTION BOARD 2.0 (EXPANSIVE)
        // ==========================================
        private void DrawDeductionBoard(Rect rect)
        {
            GUILayout.BeginArea(rect);

            var knowledge = InvestigationKnowledgeService.Instance;
            var discovered = knowledge != null ? knowledge.GetAllDiscoveredEvidence() : Array.Empty<DiscoveredEvidenceRecord>();
            var relationships = knowledge != null ? knowledge.GetAllRelationships() : Array.Empty<EvidenceRelationship>();

            if (discovered.Count < 2)
            {
                DrawEmptyState(
                    UITheme.T("INSUFFICIENT CLUES FOR DEDUCTION", "سرنخ کافی برای ارتباط‌سازی نیست"),
                    UITheme.T("Discover at least two pieces of evidence to form deductive links on this board.",
                              "حداقل دو مدرک پیدا کنید تا بتوانید آن‌ها را به هم متصل نمایید."));
                GUILayout.EndArea();
                return;
            }

            // Connection Authoring Tool (Clean Dropdown / Cycle Tool)
            GUILayout.BeginVertical(UITheme.CardStyle);
            GUILayout.Label(UITheme.T("ESTABLISH DEDUCTIVE LINK", "ایجاد پیوند استنتاجی"), UITheme.SubHeaderStyle);
            GUILayout.Space(4f);

            // Clamp Indices
            _sourceClueIndex = Mathf.Clamp(_sourceClueIndex, 0, discovered.Count - 1);
            _targetClueIndex = Mathf.Clamp(_targetClueIndex, 0, discovered.Count - 1);
            if (_sourceClueIndex == _targetClueIndex)
            {
                _targetClueIndex = (_sourceClueIndex + 1) % discovered.Count;
            }

            var sourceClue = discovered[_sourceClueIndex].Definition;
            var targetClue = discovered[_targetClueIndex].Definition;

            GUILayout.BeginHorizontal();

            // Source Selector
            GUILayout.BeginVertical(GUILayout.Width(rect.width * 0.38f));
            GUILayout.Label(UITheme.T("Source Clue:", "سرنخ مبدأ:"), UITheme.BodyMutedStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("«", UITheme.ButtonStyle, GUILayout.Width(26f), GUILayout.Height(24f)))
            {
                _sourceClueIndex = (_sourceClueIndex - 1 + discovered.Count) % discovered.Count;
            }
            GUILayout.Box(UITheme.Shape(UITheme.FormatReadableText(sourceClue.DisplayName)), UITheme.CardSelectedStyle, GUILayout.Height(24f));
            if (GUILayout.Button("»", UITheme.ButtonStyle, GUILayout.Width(26f), GUILayout.Height(24f)))
            {
                _sourceClueIndex = (_sourceClueIndex + 1) % discovered.Count;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            // Relationship Type Selector
            GUILayout.BeginVertical(GUILayout.Width(rect.width * 0.20f));
            GUILayout.Label(UITheme.T("Relationship:", "نوع ارتباط:"), UITheme.BodyMutedStyle);
            if (GUILayout.Button(UITheme.Shape(LocalizationManager.IsPersian ? TranslateRelationshipType(_newRelType) : _newRelType.ToString().ToUpper()), UITheme.PrimaryButtonStyle, GUILayout.Height(24f)))
            {
                // Cycle through enum values
                var values = (EvidenceRelationshipType[])Enum.GetValues(typeof(EvidenceRelationshipType));
                int next = ((int)_newRelType + 1) % values.Length;
                _newRelType = values[next];
            }
            GUILayout.EndVertical();

            // Target Selector
            GUILayout.BeginVertical(GUILayout.Width(rect.width * 0.38f));
            GUILayout.Label(UITheme.T("Target Clue:", "سرنخ مقصد:"), UITheme.BodyMutedStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("«", UITheme.ButtonStyle, GUILayout.Width(26f), GUILayout.Height(24f)))
            {
                _targetClueIndex = (_targetClueIndex - 1 + discovered.Count) % discovered.Count;
            }
            GUILayout.Box(UITheme.Shape(UITheme.FormatReadableText(targetClue.DisplayName)), UITheme.CardSelectedStyle, GUILayout.Height(24f));
            if (GUILayout.Button("»", UITheme.ButtonStyle, GUILayout.Width(26f), GUILayout.Height(24f)))
            {
                _targetClueIndex = (_targetClueIndex + 1) % discovered.Count;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Deduction Note & Action Button
            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("Note:", "توضیح:"), UITheme.BodyMutedStyle, GUILayout.Width(52f));
            GUI.SetNextControlName("RelExplanationField");
            _newRelExplanation = GUILayout.TextField(_newRelExplanation);
            if (UIManager.Instance != null)
            {
                string focused = GUI.GetNameOfFocusedControl();
                UIManager.Instance.IsTypingInField = (focused == "RelExplanationField");
            }

            if (GUILayout.Button(UITheme.T("Link Clues", "اتصال سرنخ‌ها"), UITheme.PrimaryButtonStyle, GUILayout.Width(104f), GUILayout.Height(22f)))
            {
                if (sourceClue.EvidenceId != targetClue.EvidenceId)
                {
                    int loop = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                        ? SimulationManager.Instance.Clock.LoopCount : 1;
                    knowledge.AddRelationship(sourceClue.EvidenceId, targetClue.EvidenceId, _newRelType, _newRelExplanation, isPlayerCreated: true, createdInLoop: loop);
                    _newRelExplanation = "";
                    UIManager.Instance.IsTypingInField = false;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(8f);
            GUILayout.Label(UITheme.T("ACTIVE CONNECTIONS", "پیوندهای ثبت‌شده"), UITheme.SubHeaderStyle);

            _boardScroll = GUILayout.BeginScrollView(_boardScroll);
            if (relationships.Count == 0)
            {
                GUILayout.Label(UITheme.T(
                    "<i>No connections formed yet. Use the tool above to link clues.</i>",
                    "هنوز هیچ پیوندی ثبت نشده است. از بخش بالا برای اتصال سرنخ‌ها استفاده کنید."), UITheme.BodyMutedStyle);
            }
            else
            {
                foreach (var rel in relationships)
                {
                    var sDef = knowledge.GetEvidenceRecord(rel.SourceEvidenceId)?.Definition;
                    var tDef = knowledge.GetEvidenceRecord(rel.TargetEvidenceId)?.Definition;
                    string sName = UITheme.FormatReadableText(sDef != null ? sDef.DisplayName : rel.SourceEvidenceId);
                    string tName = UITheme.FormatReadableText(tDef != null ? tDef.DisplayName : rel.TargetEvidenceId);
                    string relLabel = LocalizationManager.IsPersian ? TranslateRelationshipType(rel.RelationshipType) : rel.RelationshipType.ToString();

                    GUILayout.BeginVertical(UITheme.CardStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(UITheme.Shape($"<b>{sName}</b> <color=#F5D973>--[{relLabel}]--> </color><b>{tName}</b>"), UITheme.BodyStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(UITheme.T("Remove", "حذف"), UITheme.ButtonStyle, GUILayout.Width(65f), GUILayout.Height(20f)))
                    {
                        knowledge.RemoveRelationship(rel.RelationshipId);
                        break;
                    }
                    GUILayout.EndHorizontal();

                    if (!string.IsNullOrEmpty(rel.Explanation))
                    {
                        GUILayout.Label(UITheme.T($"<i>Reason: {rel.Explanation}</i>", $"علت: {rel.Explanation}"), UITheme.BodyMutedStyle);
                    }
                    GUILayout.EndVertical();
                    GUILayout.Space(3f);
                }
            }
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        // ==========================================
        // SECTION 4: HYPOTHESIS MANAGER
        // ==========================================
        private void DrawHypothesisManager(Rect rect)
        {
            GUILayout.BeginArea(rect);

            var knowledge = InvestigationKnowledgeService.Instance;
            var hypotheses = knowledge != null ? knowledge.GetAllHypotheses() : Array.Empty<HypothesisEntry>();

            // Formulate Box
            GUILayout.BeginVertical(UITheme.CardStyle);
            GUILayout.Label(_isEditingHypothesis
                ? UITheme.T("EDIT THEORY", "ویرایش نظریه")
                : UITheme.T("RECORD WORKING HYPOTHESIS", "ثبت فرضیه کارآگاهی"), UITheme.SubHeaderStyle);
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("Title:", "عنوان:"), UITheme.BodyMutedStyle, GUILayout.Width(50f));
            GUI.SetNextControlName("HypoTitleField");
            _newHypoTitle = GUILayout.TextField(_newHypoTitle);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("Notes:", "شرح:"), UITheme.BodyMutedStyle, GUILayout.Width(50f));
            GUI.SetNextControlName("HypoExplanationField");
            _newHypoExplanation = GUILayout.TextField(_newHypoExplanation);

            if (UIManager.Instance != null)
            {
                string focused = GUI.GetNameOfFocusedControl();
                UIManager.Instance.IsTypingInField = (focused == "HypoTitleField" || focused == "HypoExplanationField");
            }

            string btnText = _isEditingHypothesis ? UITheme.T("Save", "ذخیره") : UITheme.T("Add", "افزودن");
            if (GUILayout.Button(btnText, UITheme.PrimaryButtonStyle, GUILayout.Width(80f)))
            {
                if (!string.IsNullOrWhiteSpace(_newHypoTitle))
                {
                    int loop = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                        ? SimulationManager.Instance.Clock.LoopCount : 1;
                    float simTime = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                        ? SimulationManager.Instance.Clock.ElapsedSeconds : 0f;

                    if (_isEditingHypothesis)
                    {
                        knowledge.UpdateHypothesis(_editingHypoId, _newHypoTitle, _newHypoExplanation, _selectedSupportingEvidence);
                        _isEditingHypothesis = false;
                        _editingHypoId = "";
                    }
                    else
                    {
                        knowledge.CreateHypothesis(_newHypoTitle, _newHypoExplanation, loop, simTime, _selectedSupportingEvidence);
                    }

                    _newHypoTitle = "";
                    _newHypoExplanation = "";
                    UIManager.Instance.IsTypingInField = false;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(8f);
            GUILayout.Label(UITheme.T("WORKING HYPOTHESES", "فرضیه‌های ثبت‌شده"), UITheme.SubHeaderStyle);

            _hypothesesScroll = GUILayout.BeginScrollView(_hypothesesScroll);
            if (hypotheses.Count == 0)
            {
                GUILayout.Label(UITheme.T(
                    "<i>No hypotheses recorded yet. Formulate a working theory above.</i>",
                    "هنوز فرضیه‌ای ثبت نشده است. نظریه خود را در بخش بالا بنویسید."), UITheme.BodyMutedStyle);
            }
            else
            {
                foreach (var h in hypotheses)
                {
                    GUILayout.BeginVertical(UITheme.CardStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(UITheme.Shape($"<b>{h.Title}</b>"), UITheme.SubHeaderStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(UITheme.T("Delete", "حذف"), UITheme.ButtonStyle, GUILayout.Width(60f), GUILayout.Height(20f)))
                    {
                        knowledge.DeleteHypothesis(h.HypothesisId);
                        break;
                    }
                    GUILayout.EndHorizontal();
                    GUILayout.Label(UITheme.Shape(h.Explanation), UITheme.BodyStyle);
                    GUILayout.EndVertical();
                    GUILayout.Space(4f);
                }
            }
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        private static string TranslateRelationshipType(EvidenceRelationshipType relType) => relType switch
        {
            EvidenceRelationshipType.Supports => "تأیید می‌کند",
            EvidenceRelationshipType.Contradicts => "نقض می‌کند",
            EvidenceRelationshipType.RelatedTo => "مرتبط با",
            EvidenceRelationshipType.OccurredBefore => "پیش از",
            EvidenceRelationshipType.OccurredAfter => "پس از",
            _ => relType.ToString()
        };

        // ==========================================
        // SECTION 5: FIELD NOTES
        // ==========================================
        private void DrawFieldNotes(Rect rect)
        {
            GUILayout.BeginArea(rect);

            var knowledge = InvestigationKnowledgeService.Instance;
            GUILayout.Label(UITheme.T("DETECTIVE FIELD NOTES (CROSS-LOOP PERSISTENT)", "یادداشت‌های میدانی کارآگاه (همیشه محفوظ)"), UITheme.SubHeaderStyle);
            GUILayout.Space(6f);

            if (knowledge != null)
            {
                GUI.SetNextControlName("FieldNotesTextArea");
                _notesScroll = GUILayout.BeginScrollView(_notesScroll);
                string updated = GUILayout.TextArea(knowledge.GeneralNotes ?? "", GUILayout.MinHeight(rect.height - 40f));
                if (updated != knowledge.GeneralNotes)
                {
                    knowledge.GeneralNotes = updated;
                }
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.IsTypingInField = (GUI.GetNameOfFocusedControl() == "FieldNotesTextArea");
                }
                GUILayout.EndScrollView();
            }

            GUILayout.EndArea();
        }

        // ==========================================
        // SECTION 6: VISUAL CLUEDO ACCUSATION BOARD
        // ==========================================
        private void DrawAccusationBoard(Rect rect)
        {
            GUILayout.BeginArea(rect);

            // Header
            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("SOLVE CASE • FORMAL CLUEDO ACCUSATION", "حل پرونده • تابلوی رسمی اتهام کلیدو"), UITheme.HeaderStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(UITheme.T("Select Culprit, Weapon, Crime Scene Room & Motive", "قاتل، سلاح، اتاق جرم و انگیزه را انتخاب کنید"), UITheme.BodyMutedStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            var accusationService = CaseAccusationService.Instance;
            var suspects = accusationService != null ? accusationService.GetKnownSuspects() : new List<string> { "Concierge Pierre", "Chef Marcel", "Lord Harrington", "Dr. Sterling" };
            var weapons = accusationService != null ? accusationService.GetKnownWeapons() : new List<string> { "Heavy Meat Cleaver", "Heavy Brass Candlestick", "Amber Alkaloid Poison Vial", "Steel Pipe Wrench" };
            var rawRooms = accusationService != null ? accusationService.GetKnownCrimeScenes() : new List<string> { "Room 102 VIP Suite", "Room 101 Guest Suite", "Executive Staff Office", "Maintenance Utility Room" };
            // Clean display list avoiding confusing duplicate "Room 102 Suite" + "Room 102 VIP Suite"
            var rooms = rawRooms.Where(r => !string.Equals(r, "Room 102 Suite", StringComparison.OrdinalIgnoreCase)).ToList();
            if (rooms.Count == 0) rooms = rawRooms;
            var motives = accusationService != null ? accusationService.GetKnownMotives() : new List<string> { "Blackmail Silence", "Financial Embezzlement", "Family Inheritance", "Stolen Industrial Patents" };

            // Top Live Visual Case Summary Strip (4 side-by-side framed photos!)
            float summaryH = 74f;
            Rect summaryRect = GUILayoutUtility.GetRect(rect.width, summaryH, GUILayout.Height(summaryH));
            UITheme.DrawSolidRect(summaryRect, UITheme.ObsidianSurface);
            UITheme.DrawBorder(summaryRect, UITheme.PolishedBrass, 1.5f);

            float slotW = (summaryRect.width - 20f) * 0.25f;
            DrawSummarySlot(new Rect(summaryRect.x + 6f, summaryRect.y + 6f, slotW - 6f, summaryH - 12f),
                UITheme.T("1. CULPRIT", "1. قاتل"), FormatAccusationDisplay(0, _accusedSuspect), UITheme.LoadCharacterPortrait(_accusedSuspect));
            DrawSummarySlot(new Rect(summaryRect.x + 6f + slotW, summaryRect.y + 6f, slotW - 6f, summaryH - 12f),
                UITheme.T("2. WEAPON", "2. سلاح قتل"), FormatAccusationDisplay(1, _chosenWeapon), UITheme.LoadEvidenceThumbnail(_chosenWeapon, "Weapons"));
            DrawSummarySlot(new Rect(summaryRect.x + 6f + slotW * 2f, summaryRect.y + 6f, slotW - 6f, summaryH - 12f),
                UITheme.T("3. CRIME SCENE", "3. اتاق جرم"), FormatAccusationDisplay(2, _chosenRoom), UITheme.LoadRoomThumbnail(_chosenRoom));
            DrawSummarySlot(new Rect(summaryRect.x + 6f + slotW * 3f, summaryRect.y + 6f, slotW - 6f, summaryH - 12f),
                UITheme.T("4. MOTIVE", "4. انگیزه"), FormatAccusationDisplay(3, _chosenMotive), UITheme.LoadMotiveThumbnail(_chosenMotive));

            GUILayout.Space(8f);

            // 2x2 Visual Thumbnail Case Board Grid
            float boxWidth = (rect.width - 12f) * 0.5f;
            float boxHeight = Mathf.Max(155f, (rect.height - summaryH - 96f) * 0.5f);

            GUILayout.BeginHorizontal();
            DrawVisualPillarCard(0, UITheme.T("1. ACCUSED PERPETRATOR", "1. مظنون اصلی (قاتل)"), _accusedSuspect, suspects,
                opt => UITheme.LoadCharacterPortrait(opt), s => _accusedSuspect = s, boxWidth, boxHeight, cols: 3, thumbHeight: 68f);
            GUILayout.Space(12f);
            DrawVisualPillarCard(1, UITheme.T("2. MURDER WEAPON", "2. سلاح قتل"), _chosenWeapon, weapons,
                opt => UITheme.LoadEvidenceThumbnail(opt, "Weapons"), w => _chosenWeapon = w, boxWidth, boxHeight, cols: 2, thumbHeight: 68f);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);

            GUILayout.BeginHorizontal();
            DrawVisualPillarCard(2, UITheme.T("3. CRIME SCENE ROOM", "3. محل و اتاق جرم"), _chosenRoom, rooms,
                opt => UITheme.LoadRoomThumbnail(opt), r => _chosenRoom = r, boxWidth, boxHeight, cols: 3, thumbHeight: 64f);
            GUILayout.Space(12f);
            DrawVisualPillarCard(3, UITheme.T("4. UNDERLYING MOTIVE", "4. انگیزه جنایت"), _chosenMotive, motives,
                opt => UITheme.LoadMotiveThumbnail(opt), m => _chosenMotive = m, boxWidth, boxHeight, cols: 3, thumbHeight: 64f);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Final Submit Button (inside layout flow so it never overlaps grid on short screens)
            Rect submitRect = GUILayoutUtility.GetRect(rect.width, 36f, GUILayout.Height(36f));
            if (UITheme.DrawLuxeButton(submitRect,
                UITheme.T("• SUBMIT FORMAL ACCUSATION & CONFRONT CULPRIT", "• ثبت اتهام رسمی و دستگیری قاتل"), isPrimary: true))
            {
                if (CaseAccusationService.Instance != null)
                {
                    var result = CaseAccusationService.Instance.FormulateAccusation(_accusedSuspect, _chosenWeapon, _chosenRoom, _chosenMotive);
                    UIManager.Instance?.ShowCaseResolutionModal(result);
                }
            }

            GUILayout.EndArea();
        }

        private void DrawSummarySlot(Rect rect, string label, string value, Texture2D tex)
        {
            UITheme.DrawSolidRect(rect, UITheme.ObsidianSurfaceLight);
            UITheme.DrawBorder(rect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.35f), 1f);

            float photoW = rect.height - 8f;
            Rect photoRect = new Rect(rect.x + 4f, rect.y + 4f, photoW, photoW);
            UITheme.DrawFramedPhoto(photoRect, tex, label, isSelected: true);

            _summaryLabelStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true,
                richText = true,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_summaryLabelStyle);
            _summaryLabelStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            Rect txtRect = new Rect(photoRect.xMax + 8f, rect.y + 4f, rect.width - photoW - 14f, rect.height - 8f);
            string goldHex = ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight);
            GUI.Label(txtRect, $"<size=9><color=#{goldHex}><b>{label}</b></color></size>\n<b>{value}</b>", _summaryLabelStyle);
        }

        private static string FormatAccusationDisplay(int slot, string rawOption)
        {
            if (string.IsNullOrEmpty(rawOption)) return string.Empty;
            if (!LocalizationManager.IsPersian) return ShortenChipLabel(rawOption);
            string translated = slot switch
            {
                0 => LocalizationManager.TranslateProperName(rawOption),
                1 => LocalizationManager.TranslateWeaponName(rawOption),
                2 => LocalizationManager.TranslateRoomName(rawOption),
                3 => LocalizationManager.TranslateMotiveName(rawOption),
                _ => rawOption
            };
            return UITheme.Shape(ShortenChipLabel(translated));
        }

        private void DrawVisualPillarCard(int scrollSlot, string title, string currentSelection, List<string> options,
            Func<string, Texture2D> thumbLoader, Action<string> onSelect, float width, float height, int cols, float thumbHeight)
        {
            GUILayout.BeginVertical(UITheme.CardStyle, GUILayout.Width(width), GUILayout.Height(height));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>{title}</b>", UITheme.SubHeaderStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"<color=#{ColorUtility.ToHtmlStringRGB(UITheme.BrassHighlight)}><b>{FormatAccusationDisplay(scrollSlot, currentSelection)}</b></color>", UITheme.BodyMutedStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            _visualCardLabelStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            UITheme.EnsureFont(_visualCardLabelStyle);

            _pillarScrolls[scrollSlot] = GUILayout.BeginScrollView(_pillarScrolls[scrollSlot]);
            float cardW = Mathf.Max(82f, (width - 42f - (cols - 1) * 6f) / cols);

            for (int i = 0; i < options.Count; i += cols)
            {
                GUILayout.BeginHorizontal();
                for (int j = 0; j < cols && (i + j) < options.Count; j++)
                {
                    string opt = options[i + j];
                    bool isSel = string.Equals(currentSelection, opt, StringComparison.OrdinalIgnoreCase);

                    Rect tileRect = GUILayoutUtility.GetRect(cardW, thumbHeight + 28f, GUILayout.Width(cardW), GUILayout.Height(thumbHeight + 28f));
                    Color bg = isSel ? new Color(0.24f, 0.20f, 0.08f, 0.98f) : new Color(0.09f, 0.11f, 0.16f, 0.95f);
                    UITheme.DrawSolidRect(tileRect, bg);

                    Rect imgRect = new Rect(tileRect.x + 3f, tileRect.y + 3f, tileRect.width - 6f, thumbHeight - 4f);
                    Texture2D tex = thumbLoader(opt);
                    UITheme.DrawFramedPhoto(imgRect, tex, opt, isSel);

                    Rect lblRect = new Rect(tileRect.x + 3f, imgRect.yMax + 2f, tileRect.width - 6f, 25f);
                    _visualCardLabelStyle.normal.textColor = isSel ? UITheme.BrassHighlight : UITheme.TextIvory;
                    GUI.Label(lblRect, FormatAccusationDisplay(scrollSlot, opt), _visualCardLabelStyle);

                    UITheme.DrawBorder(tileRect, isSel ? UITheme.BrassHighlight : new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.30f), isSel ? 2f : 1f);

                    if (GUI.Button(tileRect, GUIContent.none, GUIStyle.none))
                    {
                        onSelect(opt);
                        TomorrowsCrime.Audio.AudioManager.Instance?.PlayPaperRustle();
                    }

                    if (j < cols - 1) GUILayout.Space(6f);
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(5f);
            }
            GUILayout.EndScrollView();

            GUILayout.EndVertical();
        }

        private static string ShortenChipLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int paren = label.IndexOf('(');
            if (paren > 0) return label.Substring(0, paren).Trim();
            return label;
        }

        // ==========================================
        // RIGHT DETAIL PANEL (Visual Dossier Inspector)
        // ==========================================
        private void DrawRightDetailPanel(Rect rect)
        {
            UITheme.DrawSolidRect(rect, UITheme.ObsidianSurface);
            UITheme.DrawBorder(rect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f), 1f);

            GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 12f, rect.width - 24f, rect.height - 24f));
            GUILayout.Label(UITheme.T("CLUE DOSSIER", "جزئیات سرنخ"), UITheme.SubHeaderStyle);
            GUILayout.Space(6f);

            var knowledge = InvestigationKnowledgeService.Instance;
            DiscoveredEvidenceRecord selectedRecord = null;
            if (!string.IsNullOrEmpty(_selectedEvidenceId) && knowledge != null)
            {
                selectedRecord = knowledge.GetEvidenceRecord(_selectedEvidenceId);
            }

            if (selectedRecord != null)
            {
                var def = selectedRecord.Definition;

                // Large Hero Studio Photo of the Selected Evidence
                Rect heroRect = GUILayoutUtility.GetRect(rect.width - 26f, 146f, GUILayout.Height(146f));
                Texture2D heroTex = UITheme.LoadEvidenceThumbnail(def.EvidenceId + " " + def.DisplayName, def.Category);
                UITheme.DrawFramedPhoto(heroRect, heroTex, def.DisplayName, isSelected: true);
                GUILayout.Space(8f);

                GUILayout.BeginVertical(UITheme.CardSelectedStyle);
                GUILayout.Label(UITheme.Shape($"<b>{UITheme.FormatReadableText(def.DisplayName)}</b>"), UITheme.SubHeaderStyle);
                GUILayout.Space(2f);
                string catTag = LocalizationManager.IsPersian
                    ? UITheme.Shape(LocalizationManager.TranslateCategory(def.Category))
                    : def.Category.ToUpper();
                GUILayout.Box(catTag, UITheme.BadgeStyle, GUILayout.Height(20f));
                GUILayout.Space(3f);
                GUILayout.Label(UITheme.T($"Logged • {selectedRecord.GetFormattedTimestamp()}", $"ثبت‌شده • {selectedRecord.GetFormattedTimestamp()}"), UITheme.BodyMutedStyle);
                GUILayout.EndVertical();

                GUILayout.Space(6f);
                GUILayout.Label(UITheme.T("FORENSIC OBSERVATION:", "گزارش پزشکی قانونی:"), UITheme.SubHeaderStyle);
                _rightDetailScroll = GUILayout.BeginScrollView(_rightDetailScroll);
                GUILayout.Label(UITheme.Shape(UITheme.FormatReadableText(def.DetailedInspectionText), 34), UITheme.BodyStyle);
                GUILayout.EndScrollView();

                GUILayout.Space(6f);
                if (GUILayout.Button(UITheme.T("Examine Full Case Card", "مشاهده کارت کامل مدرک"), UITheme.PrimaryButtonStyle, GUILayout.Height(34f)))
                {
                    UIManager.Instance.ShowEvidenceModal(def);
                }
            }
            else
            {
                GUILayout.BeginVertical(UITheme.CardStyle);
                GUILayout.Label(UITheme.T(
                    "Select a clue on the left to inspect its photographic record and forensic analysis.",
                    "برای مشاهده عکس و گزارش کامل، یکی از سرنخ‌ها را انتخاب کنید.", 32), UITheme.BodyMutedStyle);
                GUILayout.EndVertical();
            }

            GUILayout.EndArea();
        }

        private static bool MatchesEvidenceCategory(string category, string filter)
        {
            if (string.Equals(filter, "All", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.IsNullOrWhiteSpace(category)) return false;

            string cat = category.Trim();
            if (string.Equals(filter, "Documents", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(cat, "Document", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Documents", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(filter, "Keys", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(cat, "Key", StringComparison.OrdinalIgnoreCase)
                    || cat.IndexOf("Key", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            if (string.Equals(filter, "Weapons", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(cat, "Weapon", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Weapons", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(filter, "Tools", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(cat, "Tool", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Tools", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Utensil", StringComparison.OrdinalIgnoreCase);
            }
            if (string.Equals(filter, "Items", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(cat, "Items", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Valuable", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Container", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Locations", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "Physical Clue", StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(cat, filter, StringComparison.OrdinalIgnoreCase);
        }

        private void DrawEmptyState(string title, string description)
        {
            GUILayout.BeginVertical(UITheme.CardStyle);
            GUILayout.Space(14f);
            GUILayout.Label($"<b>{title}</b>", UITheme.SubHeaderStyle);
            GUILayout.Space(4f);
            GUILayout.Label(description, UITheme.BodyMutedStyle);
            GUILayout.Space(14f);
            GUILayout.EndVertical();
        }
    }
}
