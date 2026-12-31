using UnityEngine;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Settings;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Modals
{
    /// <summary>
    /// Dedicated inspection view for examined clues and physical evidence.
    /// Rebuilt for Step 7: Modern Cluedo Art Direction (Meridian House Aesthetic).
    /// Displays archival case card, gold foil borders, category stamp, full examination narrative,
    /// discovery context, and direct links to the master dossier.
    /// </summary>
    public class EvidenceInspectionModalView : MonoBehaviour
    {
        private GUIStyle _titleStyle;
        private GUIStyle _catStyle;
        private GUIStyle _summaryStyle;
        private GUIStyle _detailStyle;
        private GUIStyle _eventStyle;
        private Vector2 _detailScroll;
        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.EvidenceDetailModal) return;

            var evidence = uiMgr.CurrentInspectedEvidence;
            if (evidence == null) return;

            // Keyboard ergonomics matching live button prompt ([ESC / Interact] closes modal)
            Event ev = Event.current;
            if (ev != null && ev.type == EventType.KeyDown &&
                (ev.keyCode == KeyCode.Escape || ev.keyCode == InputBindings.GetBinding(ControlAction.Interact)))
            {
                ev.Use();
                uiMgr.SetState(UIState.InGameHUD);
                return;
            }

            // Virtual-height scaling so card remains crisp & unclipped on short Game views
            float scale = Screen.height < 580f ? Screen.height / 600f : 1f;
            float vw = Screen.width / scale;
            float vh = Screen.height / scale;
            Matrix4x4 prevMatrix = GUI.matrix;
            if (scale < 1f) GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            // Semi-transparent dramatic vignette backdrop
            UITheme.DrawSolidRect(new Rect(0, 0, vw, vh), new Color(0.04f, 0.06f, 0.09f, 0.85f));

            // Main Archival Modal Dimensions
            float modalWidth = Mathf.Min(780f, vw - 50f);
            float modalHeight = Mathf.Min(540f, vh - 40f);
            float x = (vw - modalWidth) * 0.5f;
            float y = (vh - modalHeight) * 0.5f;
            Rect modalRect = new Rect(x, y, modalWidth, modalHeight);

            // Aged Parchment Surface with Gold Foil Framing
            UITheme.DrawParchmentCard(modalRect);
            UITheme.DrawOrnateFrame(modalRect, UITheme.PolishedBrass, UITheme.BrassHighlight, 2.5f);

            // Top Header Plaque (Obsidian & Gold)
            Rect headerBar = new Rect(x + 10f, y + 10f, modalWidth - 20f, 54f);
            UITheme.DrawSolidRect(headerBar, UITheme.ObsidianSurface);
            UITheme.DrawOrnateFrame(headerBar, UITheme.PolishedBrass, UITheme.BrassDark, 1.5f);

            // Wax Seal Icon on Left of Header
            Rect sealRect = new Rect(headerBar.x + 8f, headerBar.y + 7f, 40f, 40f);
            UITheme.DrawWaxSeal(sealRect);

            bool isFa = LocalizationManager.IsPersian;

            // Evidence Title
            Rect titleRect = new Rect(headerBar.x + 56f, headerBar.y + 12f, headerBar.width - 240f, 30f);
            _titleStyle ??= new GUIStyle(UITheme.HeaderStyle)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_titleStyle);
            _titleStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            string evTitle = UITheme.FormatReadableText(evidence.DisplayName);
            GUI.Label(titleRect, isFa ? UITheme.Shape(evTitle) : evTitle.ToUpper(), _titleStyle);

            // Category Stamp Badge on Right of Header
            float catWidth = 170f;
            Rect catBadge = new Rect(headerBar.xMax - catWidth - 12f, headerBar.y + 14f, catWidth, 26f);
            UITheme.DrawSolidRect(catBadge, UITheme.MeridianMidnight);
            UITheme.DrawBorder(catBadge, UITheme.PeacockTeal, 1.5f);
            _catStyle ??= new GUIStyle(UITheme.BadgeStyle)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_catStyle);
            GUI.Label(catBadge, isFa ? UITheme.Shape(LocalizationManager.TranslateCategory(evidence.Category)) : evidence.Category.ToUpper(), _catStyle);

            // Document Content Area (Visual Photograph Left + Forensic Body Right)
            float contentY = y + 80f;
            float photoW = 228f;
            float photoH = 166f;
            Rect photoRect = new Rect(x + 30f, contentY, photoW, photoH);
            Texture2D evTex = UITheme.LoadEvidenceThumbnail(evidence.EvidenceId + " " + evidence.DisplayName, evidence.Category);
            UITheme.DrawFramedPhoto(photoRect, evTex, evidence.Category, isSelected: true);

            // Short Description Quote Banner to the right of the photo
            float rightX = photoRect.xMax + 18f;
            float rightW = (x + modalWidth - 30f) - rightX;
            Rect summaryRect = new Rect(rightX, contentY, rightW, 56f);
            UITheme.DrawSolidRect(summaryRect, new Color(0.90f, 0.86f, 0.78f, 0.72f));
            UITheme.DrawBorder(summaryRect, new Color(0.68f, 0.56f, 0.36f, 0.65f), 1.25f);

            _summaryStyle ??= new GUIStyle(UITheme.PaperBodyStyle)
            {
                fontSize = 13,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 4, 4),
                normal = { textColor = UITheme.TextDarkInk }
            };
            UITheme.EnsureFont(_summaryStyle);
            _summaryStyle.alignment = isFa ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            string summaryClean = UITheme.FormatReadableText(evidence.ShortDescription);
            GUI.Label(summaryRect, isFa ? UITheme.Shape($"«{summaryClean}»", 50) : $"\"{summaryClean}\"", _summaryStyle);

            UITheme.DrawArtDecoDivider(new Rect(rightX, summaryRect.yMax + 8f, rightW, 12f), UITheme.PolishedBrass);

            // Scrollable Full Examination Narrative
            float footerY = y + modalHeight - 74f;
            float detailY = summaryRect.yMax + 24f;
            Rect detailArea = new Rect(rightX, detailY, rightW, footerY - detailY - 24f);
            _detailStyle ??= new GUIStyle(UITheme.PaperBodyStyle)
            {
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = UITheme.TextDarkInk }
            };
            UITheme.EnsureFont(_detailStyle);
            _detailStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            GUILayout.BeginArea(detailArea);
            _detailScroll = GUILayout.BeginScrollView(_detailScroll);
            string detailClean = UITheme.FormatReadableText(evidence.DetailedInspectionText);
            GUILayout.Label(isFa ? UITheme.Shape(detailClean, 54) : detailClean, _detailStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            // Context & Causal Link Caption beneath the photograph
            if (!string.IsNullOrEmpty(evidence.RelatedEventId))
            {
                Rect eventRect = new Rect(x + 30f, photoRect.yMax + 12f, photoW, 44f);
                _eventStyle ??= new GUIStyle(UITheme.PaperBodyStyle)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true,
                    normal = { textColor = UITheme.PeacockTeal }
                };
                UITheme.EnsureFont(_eventStyle);
                _eventStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                GUI.Label(eventRect,
                    UITheme.T($"CASE FILE RECORD\nREF: {evidence.RelatedEventId.ToUpper()}", $"شماره ثبت پرونده\nکد: {evidence.RelatedEventId.ToUpper()}"),
                    _eventStyle);
            }

            // Action Buttons
            string dossierTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);
            string interactLbl = InputBindings.GetKeyLabel(ControlAction.Interact);
            float btnWidth = (modalWidth - 92f) * 0.5f;
            Rect btnNotebook = new Rect(x + 36f, footerY, btnWidth, 42f);
            if (UITheme.DrawLuxeButton(btnNotebook, UITheme.T($"OPEN IN CASE DOSSIER  {dossierTag}", $"مشاهده در پرونده کارآگاهی  {dossierTag}"), isPrimary: true))
            {
                uiMgr.SetState(UIState.InvestigationNotebook);
            }

            Rect btnClose = new Rect(x + 46f + btnWidth, footerY, btnWidth, 42f);
            if (UITheme.DrawLuxeButton(btnClose, UITheme.T($"RESUME INVESTIGATION  [ESC / {interactLbl}]", $"ادامه تحقیقات  [ESC / {interactLbl}]"), isPrimary: false))
            {
                uiMgr.SetState(UIState.InGameHUD);
            }

            GUI.matrix = prevMatrix;
        }
    }
}
