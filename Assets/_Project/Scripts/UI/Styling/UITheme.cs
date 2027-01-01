using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Localization;

namespace TomorrowsCrime.UI.Styling
{
    /// <summary>
    /// Central visual language and design token repository for Tomorrow's Crime.
    /// Rebuilt for Step 7: Modern Cluedo Art Direction (Meridian House Aesthetic).
    /// Provides luxury jewel-tone colors, Art Deco ornamentation, procedural borders,
    /// serif typography, and tactile case-dossier styling across all UI screens.
    /// </summary>
    public static class UITheme
    {
        // --- 1. CORE JEWEL-TONE & LUXURY COLOR PALETTE ---
        // Brand & Backdrop
        public static readonly Color MeridianMidnight = new Color(0.05f, 0.10f, 0.16f, 0.98f);  // #0D1B2A - Deep midnight navy
        public static readonly Color ObsidianSurface = new Color(0.08f, 0.09f, 0.12f, 0.96f);    // #15181E - Deep slate obsidian
        public static readonly Color ObsidianSurfaceLight = new Color(0.12f, 0.14f, 0.18f, 0.96f);// #1F242E - Elevated panel surface
        public static readonly Color AgedParchment = new Color(0.95f, 0.92f, 0.86f, 1.0f);       // #F3EBDD - Case file paper
        public static readonly Color AgedParchmentLight = new Color(0.98f, 0.96f, 0.92f, 1.0f);  // #FAF5EB - Crisp letterhead

        // Metals & Accents
        public static readonly Color PolishedBrass = new Color(0.83f, 0.69f, 0.22f, 1.0f);       // #D4AF37 - Rich antique gold/brass
        public static readonly Color BrassHighlight = new Color(0.96f, 0.85f, 0.45f, 1.0f);      // #F5D973 - Bright polished gold shimmer
        public static readonly Color BrassDark = new Color(0.62f, 0.49f, 0.14f, 1.0f);           // #9E7D24 - Burnished deep brass shadow
        public static readonly Color PeacockTeal = new Color(0.11f, 0.31f, 0.36f, 1.0f);         // #1D4E5B - Peacock ribbon accent
        public static readonly Color BordeauxCrimson = new Color(0.42f, 0.11f, 0.18f, 1.0f);      // #6B1D2F - Velvet wine/burgundy
        public static readonly Color EmeraldGreen = new Color(0.11f, 0.26f, 0.20f, 1.0f);         // #1B4332 - Syndicate emerald

        // Typography Colors
        public static readonly Color TextIvory = new Color(0.98f, 0.97f, 0.95f, 1.0f);           // #FDFBF7 - High contrast on dark
        public static readonly Color TextGold = new Color(0.91f, 0.78f, 0.38f, 1.0f);            // #E8C761 - Headers and seals
        public static readonly Color TextMuted = new Color(0.65f, 0.68f, 0.72f, 1.0f);           // #A6AEB8 - Subdued captions
        public static readonly Color TextDarkInk = new Color(0.10f, 0.10f, 0.12f, 1.0f);         // #1A1A1E - Ink on parchment paper
        public static readonly Color TextDarkInkMuted = new Color(0.35f, 0.33f, 0.30f, 1.0f);     // #59544D - Subdued text on paper

        // Simulation Urgency & Status
        public static readonly Color StatusAmber = new Color(0.90f, 0.66f, 0.24f, 1.0f);          // #E5A93C - Normal / > 60s
        public static readonly Color StatusOrange = new Color(0.90f, 0.32f, 0.0f, 1.0f);           // #E65100 - Warning / 15-60s
        public static readonly Color StatusDanger = new Color(0.78f, 0.16f, 0.16f, 1.0f);          // #C62828 - Danger / < 15s
        public static readonly Color StatusSuccess = new Color(0.18f, 0.49f, 0.20f, 1.0f);         // #2E7D32 - Unlocked / verified

        // --- BACKWARD COMPATIBLE ALIASES ---
        public static Color CharcoalBackground => MeridianMidnight;
        public static Color SlateSurface => ObsidianSurface;
        public static Color SlateSurfaceLight => ObsidianSurfaceLight;
        public static Color PaperSurface => AgedParchment;
        public static Color MutedBrass => PolishedBrass;
        public static Color BrassHover => BrassHighlight;
        public static Color DesaturatedTeal => PeacockTeal;
        public static Color TieBurgundy => BordeauxCrimson;
        public static Color RestrainedAmber => StatusAmber;
        public static Color MutedRed => StatusDanger;
        public static Color TextPrimary => TextIvory;
        public static Color TextSecondary => TextMuted;
        public static Color TextDarkOnPaper => TextDarkInk;
        public static Color BorderSubtle => new Color(0.83f, 0.69f, 0.22f, 0.35f);
        public static Color SelectionHighlight => new Color(0.83f, 0.69f, 0.22f, 0.25f);

        // --- 2. TEXTURE CACHE & SPRITE ASSETS ---
        private static readonly Dictionary<Color, Texture2D> _colorTextures = new();
        private static Texture2D _pocketWatchTex;
        private static Texture2D _parchmentCardTex;
        private static Texture2D _waxSealTex;
        private static Texture2D _dossierFolderTex;

        public static Texture2D PocketWatchTexture => _pocketWatchTex ??= LoadTexture("UI/Sprites/UI_PocketWatch_Dial.png");
        public static Texture2D ParchmentCardTexture => _parchmentCardTex ??= LoadTexture("UI/Sprites/UI_Parchment_Card.png");
        public static Texture2D WaxSealTexture => _waxSealTex ??= LoadTexture("UI/Sprites/UI_WaxSeal_Gold.png");
        public static Texture2D DossierFolderTexture => _dossierFolderTex ??= (LoadTexture("UI/Sprites/UI_Dossier_Folder.png") ?? ParchmentCardTexture);

        private static Texture2D LoadTexture(string relativePath)
        {
            // 1. Prefer Resources so textures load properly in standalone builds
            string resourceKey = System.IO.Path.ChangeExtension(relativePath, null);
            var resTex = Resources.Load<Texture2D>(resourceKey);
            if (resTex != null) return resTex;

#if UNITY_EDITOR
            // 2. Editor AssetDatabase respects import settings & Linear/sRGB ColorSpace
            string assetPath = "Assets/_Project/" + relativePath;
            var editorTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (editorTex != null) return editorTex;
#endif

            // 3. Last-resort disk fallback (sRGB)
            string fullPath = System.IO.Path.Combine(Application.dataPath, "_Project", relativePath);
            if (System.IO.File.Exists(fullPath))
            {
                byte[] bytes = System.IO.File.ReadAllBytes(fullPath);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear: false);
                if (tex.LoadImage(bytes)) return tex;
            }
            return null;
        }

        public static Texture2D GetSolidTexture(Color color)
        {
            if (_colorTextures.TryGetValue(color, out var tex) && tex != null)
            {
                return tex;
            }

            tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            _colorTextures[color] = tex;
            return tex;
        }

        public static void DrawSolidRect(Rect rect, Color color)
        {
            var prevColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prevColor;
        }

        public static void DrawShadow(Rect rect, float offset = 4f, float alpha = 0.45f)
        {
            DrawSolidRect(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), new Color(0f, 0f, 0f, alpha));
        }

        public static void DrawBorder(Rect rect, Color borderColor, float thickness = 1f)
        {
            DrawSolidRect(new Rect(rect.x, rect.y, rect.width, thickness), borderColor);
            DrawSolidRect(new Rect(rect.x, rect.y + rect.height - thickness, rect.width, thickness), borderColor);
            DrawSolidRect(new Rect(rect.x, rect.y, thickness, rect.height), borderColor);
            DrawSolidRect(new Rect(rect.x + rect.width - thickness, rect.y, thickness, rect.height), borderColor);
        }

        // --- 3. ART DECO ORNAMENTATION & BESPOKE RENDERING ---
        public static void DrawOrnateFrame(Rect rect, Color borderColor, Color accentColor, float thickness = 2f)
        {
            // Outer Border
            DrawBorder(rect, borderColor, thickness);

            // Inner Accent Border (offset 4px)
            if (rect.width > 20f && rect.height > 20f)
            {
                Rect innerRect = new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f);
                DrawBorder(innerRect, new Color(accentColor.r, accentColor.g, accentColor.b, 0.45f), 1f);
            }

            // Stepped Art Deco Corners
            float cornerSize = Mathf.Min(16f, Mathf.Min(rect.width * 0.2f, rect.height * 0.2f));
            DrawSolidRect(new Rect(rect.x, rect.y, cornerSize, 3f), accentColor);
            DrawSolidRect(new Rect(rect.x, rect.y, 3f, cornerSize), accentColor);

            DrawSolidRect(new Rect(rect.xMax - cornerSize, rect.y, cornerSize, 3f), accentColor);
            DrawSolidRect(new Rect(rect.xMax - 3f, rect.y, 3f, cornerSize), accentColor);

            DrawSolidRect(new Rect(rect.x, rect.yMax - 3f, cornerSize, 3f), accentColor);
            DrawSolidRect(new Rect(rect.x, rect.yMax - cornerSize, 3f, cornerSize), accentColor);

            DrawSolidRect(new Rect(rect.xMax - cornerSize, rect.yMax - 3f, cornerSize, 3f), accentColor);
            DrawSolidRect(new Rect(rect.xMax - 3f, rect.yMax - cornerSize, 3f, cornerSize), accentColor);
        }

        public static void DrawParchmentCard(Rect rect)
        {
            if (ParchmentCardTexture != null)
            {
                GUI.DrawTexture(rect, ParchmentCardTexture, ScaleMode.StretchToFill);
            }
            else
            {
                DrawSolidRect(rect, AgedParchment);
                DrawOrnateFrame(rect, PolishedBrass, BrassDark, 2f);
            }
        }

        public static void DrawWaxSeal(Rect rect)
        {
            if (WaxSealTexture != null)
            {
                DrawShadow(rect, 3f, 0.45f);
                GUI.DrawTexture(rect, WaxSealTexture, ScaleMode.ScaleToFit);
                DrawBorder(rect, new Color(PolishedBrass.r, PolishedBrass.g, PolishedBrass.b, 0.55f), 1.25f);
            }
            else
            {
                DrawSolidRect(rect, PolishedBrass);
            }
        }

        public static void DrawGoldHeader(Rect rect, string title, string subtitle = null)
        {
            // Decorative gold header plaque
            ApplySkinFonts();
            DrawSolidRect(rect, ObsidianSurface);
            DrawBorder(rect, PolishedBrass, 1.5f);

            // Corner accents
            DrawSolidRect(new Rect(rect.x, rect.y, 10f, 2f), BrassHighlight);
            DrawSolidRect(new Rect(rect.xMax - 10f, rect.y, 10f, 2f), BrassHighlight);

            Rect titleRect = new Rect(rect.x + 16f, rect.y + 6f, rect.width - 32f, rect.height - 12f);
            string shapedTitle = Shape(title);
            if (string.IsNullOrEmpty(subtitle))
            {
                GUI.Label(titleRect, shapedTitle, TitleStyle);
            }
            else
            {
                GUI.Label(new Rect(rect.x + 16f, rect.y + 4f, rect.width - 32f, 24f), shapedTitle, TitleStyle);
                GUI.Label(new Rect(rect.x + 16f, rect.y + 26f, rect.width - 32f, 18f), Shape(subtitle), SubHeaderStyle);
            }
        }

        public static void DrawArtDecoDivider(Rect rect, Color color)
        {
            float midX = rect.x + rect.width * 0.5f;
            float midY = rect.y + rect.height * 0.5f;
            float gap = 10f;
            if (rect.width > gap * 2f + 4f)
            {
                DrawSolidRect(new Rect(rect.x, midY, rect.width * 0.5f - gap, 1.25f), color);
                DrawSolidRect(new Rect(midX + gap, midY, rect.width * 0.5f - gap, 1.25f), color);
            }
            DrawSolidRect(new Rect(midX - 3f, midY - 2.5f, 6f, 6f), BrassHighlight);
        }

        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float f = 1f - t;
            return 1f - f * f * f;
        }

        public static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float f = t - 1f;
            return 1f + c3 * f * f * f + c1 * f * f;
        }

        public static bool DrawLuxeButton(Rect rect, string text, bool isPrimary = false)
        {
            bool isHovered = rect.Contains(Event.current.mousePosition);
            Color bgColor = isPrimary
                ? (isHovered ? BrassHighlight : PolishedBrass)
                : (isHovered ? new Color(0.14f, 0.19f, 0.26f, 0.96f) : new Color(0.06f, 0.09f, 0.13f, 0.92f));

            Color textColor = isPrimary ? MeridianMidnight : (isHovered ? BrassHighlight : TextIvory);
            Color borderColor = isPrimary ? BrassHighlight : (isHovered ? BrassHighlight : new Color(PolishedBrass.r, PolishedBrass.g, PolishedBrass.b, 0.42f));

            if (isHovered)
            {
                DrawShadow(rect, 3f, 0.35f);
            }
            DrawSolidRect(rect, bgColor);
            // Subtle top inner bevel highlight
            DrawSolidRect(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, 1f),
                isPrimary ? new Color(1f, 0.97f, 0.85f, 0.45f) : new Color(1f, 1f, 1f, isHovered ? 0.14f : 0.06f));
            DrawOrnateFrame(rect, borderColor, isHovered ? BrassHighlight : PolishedBrass, isPrimary ? 1.8f : 1f);

            // Tactile gold accent rail on hover for secondary buttons
            if (!isPrimary && isHovered)
            {
                DrawSolidRect(new Rect(rect.x + 2f, rect.y + 4f, 3.5f, rect.height - 8f), BrassHighlight);
            }

            _luxeButtonLabelStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _boldStyles.Add(_luxeButtonLabelStyle);
            EnsureFontForText(_luxeButtonLabelStyle, text);
            _luxeButtonLabelStyle.fontSize = isPrimary ? 14 : 13;
            _luxeButtonLabelStyle.normal.textColor = textColor;

            GUI.Label(rect, Shape(text), _luxeButtonLabelStyle);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        // --- 4. FIRST-PERSON HUD VISUALS ---
        public static void DrawPocketWatchClock(Rect rect, float elapsed, float remaining, int loopIndex, float progress)
        {
            // Outer Plaque
            DrawSolidRect(rect, ObsidianSurface);
            DrawOrnateFrame(rect, PolishedBrass, BrassDark, 2f);

            // Left: Ornate Pocket Watch Dial
            float dialSize = rect.height - 10f;
            Rect dialRect = new Rect(rect.x + 8f, rect.y + 5f, dialSize, dialSize);
            if (PocketWatchTexture != null)
            {
                GUI.DrawTexture(dialRect, PocketWatchTexture, ScaleMode.ScaleToFit);
            }
            else
            {
                DrawSolidRect(dialRect, PolishedBrass);
            }

            // Center: Loop Counter Badge & Time Remaining Readout
            float textX = dialRect.xMax + 14f;
            float textWidth = rect.width - dialSize - 32f;

            Color timeColor = PolishedBrass;
            string urgencyLabel = "NORMAL OPERATION";
            if (remaining <= 15f)
            {
                timeColor = (Mathf.Sin(Time.time * 8f) > 0f) ? StatusDanger : TextIvory;
                urgencyLabel = "TEMPORAL COLLAPSE IMMINENT";
            }
            else if (remaining <= 60f)
            {
                timeColor = StatusOrange;
                urgencyLabel = "LOOP EXPIRING";
            }

            int remMin = (int)(remaining / 60f);
            int remSec = (int)(remaining % 60f);
            string timeStr = $"{remMin:D2}:{remSec:D2}";

            _clockTimeStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            EnsureFont(_clockTimeStyle);
            _clockTimeStyle.normal.textColor = timeColor;
            GUI.Label(new Rect(textX, rect.y + 6f, textWidth, 26f), timeStr, _clockTimeStyle);

            _clockMetaStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = TextMuted }
            };
            EnsureFont(_clockMetaStyle);
            GUI.Label(new Rect(textX, rect.y + 30f, textWidth, 16f), $"LOOP {loopIndex} • <color=#{ColorUtility.ToHtmlStringRGB(timeColor)}>{urgencyLabel}</color>", _clockMetaStyle);

            // Bottom Progress Bar
            float barHeight = 4f;
            Rect barBg = new Rect(rect.x + 4f, rect.yMax - barHeight - 4f, rect.width - 8f, barHeight);
            DrawSolidRect(barBg, MeridianMidnight);
            Rect barFill = new Rect(rect.x + 4f, rect.yMax - barHeight - 4f, (rect.width - 8f) * progress, barHeight);
            DrawSolidRect(barFill, timeColor);
        }

        public static void DrawDiamondReticle(Vector2 center, bool isTargeting, string prompt = null)
        {
            float size = isTargeting ? 18f : 8f;
            Color reticleColor = isTargeting ? BrassHighlight : PolishedBrass;

            // Diamond Center Reticle
            Rect diamondRect = new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            DrawBorder(diamondRect, reticleColor, 1.5f);

            if (isTargeting)
            {
                // Art Deco Corner Brackets
                float bOffset = 16f;
                DrawSolidRect(new Rect(center.x - bOffset, center.y - bOffset, 6f, 2f), BrassHighlight);
                DrawSolidRect(new Rect(center.x - bOffset, center.y - bOffset, 2f, 6f), BrassHighlight);

                DrawSolidRect(new Rect(center.x + bOffset - 6f, center.y - bOffset, 6f, 2f), BrassHighlight);
                DrawSolidRect(new Rect(center.x + bOffset - 2f, center.y - bOffset, 2f, 6f), BrassHighlight);

                DrawSolidRect(new Rect(center.x - bOffset, center.y + bOffset - 2f, 6f, 2f), BrassHighlight);
                DrawSolidRect(new Rect(center.x - bOffset, center.y + bOffset - 6f, 2f, 6f), BrassHighlight);

                DrawSolidRect(new Rect(center.x + bOffset - 6f, center.y + bOffset - 2f, 6f, 2f), BrassHighlight);
                DrawSolidRect(new Rect(center.x + bOffset - 2f, center.y + bOffset - 6f, 2f, 6f), BrassHighlight);

                // Prompt Plaque below (dynamically sized to fit full prompt text without clipping)
                if (!string.IsNullOrEmpty(prompt))
                {
                    string displayPrompt = LocalizationManager.IsPersian
                        ? LocalizationManager.TranslateText(prompt)
                        : prompt.ToUpper();
                    float pWidth = Mathf.Clamp(displayPrompt.Length * 9.2f + 44f, 220f, 460f);
                    float pHeight = 32f;
                    Rect promptRect = new Rect(center.x - pWidth * 0.5f, center.y + 24f, pWidth, pHeight);
                    DrawShadow(promptRect, 3f, 0.50f);
                    DrawSolidRect(promptRect, new Color(ObsidianSurface.r, ObsidianSurface.g, ObsidianSurface.b, 0.94f));
                    DrawBorder(promptRect, PolishedBrass, 1.5f);

                    _reticlePromptStyle ??= new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 12,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleCenter,
                        normal = { textColor = TextIvory }
                    };
                    EnsureFontForText(_reticlePromptStyle, displayPrompt);
                    GUI.Label(promptRect, Shape(displayPrompt), _reticlePromptStyle);
                }
            }
        }

        // --- 5. STYLES DEFINITIONS ---
        private static GUIStyle _luxeButtonLabelStyle;
        private static GUIStyle _clockTimeStyle;
        private static GUIStyle _clockMetaStyle;
        private static GUIStyle _reticlePromptStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _headerStyle;
        private static GUIStyle _subHeaderStyle;
        private static GUIStyle _bodyStyle;
        private static GUIStyle _bodyMutedStyle;
        private static GUIStyle _paperBodyStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _primaryButtonStyle;
        private static GUIStyle _tabButtonStyle;
        private static GUIStyle _activeTabButtonStyle;
        private static GUIStyle _cardStyle;
        private static GUIStyle _cardSelectedStyle;
        private static GUIStyle _badgeStyle;
        private static GUIStyle _compactButtonStyle;
        private static GUIStyle _compactPrimaryButtonStyle;
        private static GUIStyle _photoFallbackStyle;
        private static readonly Dictionary<string, Texture2D> _visualAssetCache = new();
        private static readonly HashSet<GUIStyle> _boldStyles = new();
        private static readonly HashSet<GUIStyle> _displayStyles = new();

        private static Font _persianRegularFont;
        private static Font _persianBoldFont;
        private static Font _englishDisplayFont;
        private static Font _englishBodyFont;
        private static Font _englishBoldFont;
        private static bool _hasDedicatedPersianBold;
        private static bool _hasDedicatedEnglishDisplay;
        private static bool _hasDedicatedEnglishBold;
        private static bool _fontsResolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _colorTextures.Clear();
            _visualAssetCache.Clear();
            _boldStyles.Clear();
            _displayStyles.Clear();
            _pocketWatchTex = null;
            _parchmentCardTex = null;
            _waxSealTex = null;
            _dossierFolderTex = null;
            _persianRegularFont = null;
            _persianBoldFont = null;
            _englishDisplayFont = null;
            _englishBodyFont = null;
            _englishBoldFont = null;
            _hasDedicatedPersianBold = false;
            _hasDedicatedEnglishDisplay = false;
            _hasDedicatedEnglishBold = false;
            _fontsResolved = false;
        }

        private static Font LoadBundledFont(string resourcePath)
        {
            Font loaded = Resources.Load<Font>(resourcePath);
#if UNITY_EDITOR
            if (loaded == null)
            {
                loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Resources/" + resourcePath + ".ttf");
            }
#endif
            return loaded;
        }

        private static Font TryCreateOSFont(string[] familyNames, int size)
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(familyNames, size);
            }
            catch
            {
                return null;
            }
        }

        private static void ResolveFonts()
        {
            if (_fontsResolved) return;
            _fontsResolved = true;

            // Persian: official SIL OFL Vazirmatn v33.003 static TTFs (full base + Presentation Forms A/B + digits)
            _persianRegularFont = LoadBundledFont("Fonts/Vazirmatn-Regular");
            _persianBoldFont = LoadBundledFont("Fonts/Vazirmatn-Bold");
            _hasDedicatedPersianBold = _persianBoldFont != null;
            if (_persianRegularFont == null)
            {
                _persianRegularFont = TryCreateOSFont(new[] { "Vazirmatn", "Tahoma", "Segoe UI", "Arial" }, 14);
            }
            if (_persianBoldFont == null)
            {
                _persianBoldFont = _persianRegularFont;
            }

            // English: 1928 Art Deco pairing — Cinzel Bold (display titles) + Lora Medium/Bold (literary body & UI)
            _englishDisplayFont = LoadBundledFont("Fonts/Cinzel-Bold");
            _hasDedicatedEnglishDisplay = _englishDisplayFont != null;
            _englishBodyFont = LoadBundledFont("Fonts/Lora-Medium");
            _englishBoldFont = LoadBundledFont("Fonts/Lora-Bold");
            _hasDedicatedEnglishBold = _englishBoldFont != null;

            if (_englishBodyFont == null)
            {
                _englishBodyFont = TryCreateOSFont(new[] { "Georgia", "Cambria", "Segoe UI", "Arial" }, 14);
            }
            if (_englishDisplayFont == null)
            {
                _englishDisplayFont = TryCreateOSFont(new[] { "Georgia", "Cambria", "Palatino Linotype", "Times New Roman" }, 18) ?? _englishBodyFont;
            }
            if (_englishBoldFont == null)
            {
                _englishBoldFont = _englishBodyFont;
            }
        }

        public static Font PersianRegularFont { get { ResolveFonts(); return _persianRegularFont; } }
        public static Font PersianBoldFont { get { ResolveFonts(); return _persianBoldFont; } }
        public static Font EnglishDisplayFont { get { ResolveFonts(); return _englishDisplayFont; } }
        public static Font EnglishBodyFont { get { ResolveFonts(); return _englishBodyFont; } }
        public static Font EnglishBoldFont { get { ResolveFonts(); return _englishBoldFont; } }

        public static Font ActiveDisplayFont => LocalizationManager.IsPersian ? PersianBoldFont : EnglishDisplayFont;
        public static Font ActiveBoldFont => LocalizationManager.IsPersian ? PersianBoldFont : EnglishBoldFont;

        /// <summary>
        /// Active body font for the current game language (Vazirmatn in Persian, Lora in English).
        /// </summary>
        public static Font ActiveFont => LocalizationManager.IsPersian ? PersianRegularFont : EnglishBodyFont;

        public static string T(string english, string persian, int wrapChars = 0)
        {
            return LocalizationManager.Display(english, persian, wrapChars);
        }

        public static string Shape(string text, int wrapChars = 0)
        {
            return LocalizationManager.ShapeIfNeeded(text, wrapChars);
        }

        /// <summary>
        /// Syncs Unity's global IMGUI skin defaults (including TextField/TextArea) to the active language font.
        /// </summary>
        public static void ApplySkinFonts()
        {
            Font body = ActiveFont;
            if (body == null) return;
            GUISkin skin = null;
            try { skin = GUI.skin; } catch { return; }
            if (skin == null) return;

            if (skin.label != null && skin.label.font != body) skin.label.font = body;
            if (skin.button != null && skin.button.font != body) skin.button.font = body;
            if (skin.box != null && skin.box.font != body) skin.box.font = body;
            if (skin.textField != null && skin.textField.font != body) skin.textField.font = body;
            if (skin.textArea != null && skin.textArea.font != body) skin.textArea.font = body;
        }

        private static void ApplyFontToStyle(GUIStyle style, bool usePersian, bool isDisplay, bool isBold)
        {
            ResolveFonts();
            Font target;
            bool isNativeBoldAsset;

            if (usePersian)
            {
                bool wantBold = isDisplay || isBold;
                target = wantBold ? _persianBoldFont : _persianRegularFont;
                isNativeBoldAsset = wantBold && _hasDedicatedPersianBold;
            }
            else if (isDisplay)
            {
                target = _englishDisplayFont;
                isNativeBoldAsset = _hasDedicatedEnglishDisplay;
            }
            else if (isBold)
            {
                target = _englishBoldFont;
                isNativeBoldAsset = _hasDedicatedEnglishBold;
            }
            else
            {
                target = _englishBodyFont;
                isNativeBoldAsset = false;
            }

            if (target != null && style.font != target)
            {
                style.font = target;
            }

            // Avoid FreeType synthetic double-bold smearing when a dedicated Bold TTF asset is assigned
            if (isNativeBoldAsset)
            {
                if ((style.fontStyle & FontStyle.Bold) != 0)
                {
                    style.fontStyle &= ~FontStyle.Bold;
                }
            }
            else if (isBold || isDisplay)
            {
                if ((style.fontStyle & FontStyle.Bold) == 0)
                {
                    style.fontStyle |= FontStyle.Bold;
                }
            }
        }

        public static GUIStyle EnsureFont(GUIStyle style, bool isDisplay = false)
        {
            if (style == null) return null;
            if (isDisplay) _displayStyles.Add(style);
            if ((style.fontStyle & FontStyle.Bold) != 0) _boldStyles.Add(style);

            ApplyFontToStyle(
                style,
                usePersian: LocalizationManager.IsPersian,
                isDisplay: _displayStyles.Contains(style),
                isBold: _boldStyles.Contains(style));
            return style;
        }

        /// <summary>
        /// Selects Vazirmatn whenever the active language is Persian OR the text itself contains RTL glyphs
        /// (ensuring language toggle buttons like "فارسی" always render cleanly even in English mode).
        /// </summary>
        public static GUIStyle EnsureFontForText(GUIStyle style, string text, bool isDisplay = false)
        {
            if (style == null) return null;
            if (isDisplay) _displayStyles.Add(style);
            if ((style.fontStyle & FontStyle.Bold) != 0) _boldStyles.Add(style);

            bool usePersian = LocalizationManager.IsPersian || PersianTextShaper.ContainsRtl(text);
            ApplyFontToStyle(
                style,
                usePersian: usePersian,
                isDisplay: _displayStyles.Contains(style),
                isBold: _boldStyles.Contains(style));
            return style;
        }

        public static GUIStyle TitleStyle
        {
            get
            {
                _titleStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 24,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = PolishedBrass },
                    alignment = TextAnchor.MiddleLeft
                };
                _titleStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                return EnsureFont(_titleStyle, isDisplay: true);
            }
        }

        public static GUIStyle HeaderStyle
        {
            get
            {
                _headerStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = TextIvory },
                    alignment = TextAnchor.MiddleLeft
                };
                _headerStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                return EnsureFont(_headerStyle);
            }
        }

        public static GUIStyle SubHeaderStyle
        {
            get
            {
                _subHeaderStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = PolishedBrass },
                    alignment = TextAnchor.MiddleLeft
                };
                _subHeaderStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                return EnsureFont(_subHeaderStyle);
            }
        }

        public static GUIStyle BodyStyle
        {
            get
            {
                _bodyStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    normal = { textColor = TextIvory },
                    wordWrap = true,
                    richText = true
                };
                _bodyStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                return EnsureFont(_bodyStyle);
            }
        }

        public static GUIStyle BodyMutedStyle
        {
            get
            {
                _bodyMutedStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    normal = { textColor = TextMuted },
                    wordWrap = true,
                    richText = true
                };
                _bodyMutedStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                return EnsureFont(_bodyMutedStyle);
            }
        }

        public static GUIStyle PaperBodyStyle
        {
            get
            {
                _paperBodyStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    normal = { textColor = TextDarkInk },
                    wordWrap = true,
                    richText = true
                };
                _paperBodyStyle.alignment = LocalizationManager.IsPersian ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                return EnsureFont(_paperBodyStyle);
            }
        }

        public static GUIStyle ButtonStyle => EnsureFont(_buttonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = TextIvory, background = GetSolidTexture(ObsidianSurfaceLight) },
            hover = { textColor = BrassHighlight, background = GetSolidTexture(new Color(0.18f, 0.22f, 0.30f, 0.98f)) },
            active = { textColor = PolishedBrass, background = GetSolidTexture(MeridianMidnight) },
            border = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(10, 10, 3, 3)
        });

        public static GUIStyle PrimaryButtonStyle => EnsureFont(_primaryButtonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = MeridianMidnight, background = GetSolidTexture(PolishedBrass) },
            hover = { textColor = MeridianMidnight, background = GetSolidTexture(BrassHighlight) },
            active = { textColor = TextIvory, background = GetSolidTexture(StatusAmber) },
            border = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(12, 12, 3, 3)
        });

        public static GUIStyle CompactButtonStyle => EnsureFont(_compactButtonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = TextIvory, background = GetSolidTexture(ObsidianSurfaceLight) },
            hover = { textColor = BrassHighlight, background = GetSolidTexture(new Color(0.20f, 0.24f, 0.32f, 0.98f)) },
            active = { textColor = PolishedBrass, background = GetSolidTexture(MeridianMidnight) },
            border = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(8, 8, 2, 2)
        });

        public static GUIStyle CompactPrimaryButtonStyle => EnsureFont(_compactPrimaryButtonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = MeridianMidnight, background = GetSolidTexture(PolishedBrass) },
            hover = { textColor = MeridianMidnight, background = GetSolidTexture(BrassHighlight) },
            active = { textColor = TextIvory, background = GetSolidTexture(StatusAmber) },
            border = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(8, 8, 2, 2)
        });

        public static GUIStyle TabButtonStyle => EnsureFont(_tabButtonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            fontStyle = FontStyle.Normal,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = TextMuted, background = GetSolidTexture(ObsidianSurface) },
            hover = { textColor = TextIvory, background = GetSolidTexture(ObsidianSurfaceLight) },
            active = { textColor = PolishedBrass, background = GetSolidTexture(MeridianMidnight) },
            padding = new RectOffset(16, 12, 10, 10)
        });

        public static GUIStyle ActiveTabButtonStyle => EnsureFont(_activeTabButtonStyle ??= new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = PolishedBrass, background = GetSolidTexture(MeridianMidnight) },
            hover = { textColor = BrassHighlight, background = GetSolidTexture(MeridianMidnight) },
            active = { textColor = PolishedBrass, background = GetSolidTexture(MeridianMidnight) },
            padding = new RectOffset(16, 12, 10, 10)
        });

        public static GUIStyle CardStyle => EnsureFont(_cardStyle ??= new GUIStyle(GUI.skin.box)
        {
            normal = { textColor = TextIvory, background = GetSolidTexture(ObsidianSurface) },
            padding = new RectOffset(12, 12, 10, 10),
            margin = new RectOffset(0, 0, 4, 4)
        });

        public static GUIStyle CardSelectedStyle => EnsureFont(_cardSelectedStyle ??= new GUIStyle(GUI.skin.box)
        {
            normal = { textColor = TextIvory, background = GetSolidTexture(ObsidianSurfaceLight) },
            padding = new RectOffset(12, 12, 10, 10),
            margin = new RectOffset(0, 0, 4, 4)
        });

        public static GUIStyle BadgeStyle => EnsureFont(_badgeStyle ??= new GUIStyle(GUI.skin.box)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = MeridianMidnight, background = GetSolidTexture(PolishedBrass) },
            padding = new RectOffset(8, 8, 2, 2)
        });

        // --- 6. VISUAL DOSSIER ASSET CATALOG & HUMANIZER ---
        private static Texture2D LoadCachedVisual(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_visualAssetCache.TryGetValue(resourcePath, out var cached)) return cached;

            var tex = Resources.Load<Texture2D>(resourcePath);
#if UNITY_EDITOR
            if (tex == null)
            {
                tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Resources/" + resourcePath + ".png");
            }
#endif
            _visualAssetCache[resourcePath] = tex;
            return tex;
        }

        public static Texture2D LoadCharacterPortrait(string idOrDisplayName)
        {
            if (string.IsNullOrWhiteSpace(idOrDisplayName)) return null;
            string s = idOrDisplayName.Trim().ToLowerInvariant();
            string key;
            if (s.StartsWith("npc_")) key = s;
            else if (s.Contains("pierre")) key = "npc_concierge_pierre";
            else if (s.Contains("celeste") || s.Contains("moreau")) key = "npc_receptionist_celeste";
            else if (s.Contains("marcel") || s.Contains("chef")) key = "npc_chef_marcel";
            else if (s.Contains("clara")) key = "npc_maid_clara";
            else if (s.Contains("otto") || s.Contains("krause") || s.Contains("engineer")) key = "npc_engineer_otto";
            else if (s.Contains("adler") || s.Contains("julian") || s.Contains("manager")) key = "npc_manager_adler";
            else if (s.Contains("harrington") || s.Contains("lord")) key = "npc_lord_harrington";
            else if (s.Contains("valerie") || s.Contains("madame")) key = "npc_madame_valerie";
            else if (s.Contains("sterling") || s.Contains("doctor") || s.Contains("dr.")) key = "npc_dr_sterling";
            else if (s.Contains("monroe") || s.Contains("vivian") || s.Contains("journalist")) key = "npc_journalist_monroe";
            else if (s.Contains("vance") && s.Contains("inspector")) key = "npc_police_vance";
            else if (s.Contains("miller")) key = "npc_police_miller";
            else if (s.Contains("hayes")) key = "npc_police_hayes";
            else if (s.Contains("arthur") || s.Contains("finch")) key = "npc_assistant_arthur";
            else key = s;

            return LoadCachedVisual("UI/Portraits/" + key);
        }

        public static Texture2D LoadEvidenceThumbnail(string idOrName, string category = null)
        {
            string s = ((idOrName ?? "") + " " + (category ?? "")).ToLowerInvariant();
            string key;
            if (s.Contains("cleaver") || s.Contains("knife") || s.Contains("blade")) key = "ev_weapon_cleaver";
            else if (s.Contains("candlestick") || s.Contains("brass candle")) key = "ev_weapon_candlestick";
            else if (s.Contains("poison") || s.Contains("vial") || s.Contains("cyanide") || s.Contains("tincture")) key = "ev_weapon_poison";
            else if (s.Contains("wrench") || s.Contains("pipe")) key = "ev_weapon_wrench";
            else if (s.Contains("key")) key = "ev_item_key";
            else if (s.Contains("forensic") || s.Contains("autopsy") || s.Contains("body") || s.Contains("wound") || s.Contains("time & access")) key = "ev_item_forensics";
            else if (s.Contains("dispatch") || s.Contains("letter") || s.Contains("note") || s.Contains("document") || s.Contains("blackmail") || s.Contains("ledger") || s.Contains("will") || s.Contains("register")) key = "ev_item_document";
            else key = "ev_item_generic";

            return LoadCachedVisual("UI/Evidence/" + key);
        }

        public static Texture2D LoadRoomThumbnail(string roomNameOrId)
        {
            string s = (roomNameOrId ?? "").ToLowerInvariant();
            string key;
            if (s.Contains("102")) key = "room_102";
            else if (s.Contains("101")) key = "room_101";
            else if (s.Contains("103")) key = "room_103";
            else if (s.Contains("office") || s.Contains("executive")) key = "room_office";
            else if (s.Contains("utility") || s.Contains("boiler") || s.Contains("maintenance")) key = "room_utility";
            else if (s.Contains("dining")) key = "room_dining";
            else if (s.Contains("kitchen") || s.Contains("scullery")) key = "room_kitchen";
            else key = "room_102";

            return LoadCachedVisual("UI/Rooms/" + key);
        }

        public static Texture2D LoadMotiveThumbnail(string motiveName)
        {
            string s = (motiveName ?? "").ToLowerInvariant();
            string key;
            if (s.Contains("blackmail")) key = "motive_blackmail";
            else if (s.Contains("embezzle") || s.Contains("financial")) key = "motive_embezzlement";
            else if (s.Contains("inherit") || s.Contains("family")) key = "motive_inheritance";
            else if (s.Contains("patent") || s.Contains("industrial")) key = "motive_patents";
            else if (s.Contains("jewel") || s.Contains("contraband")) key = "motive_jewels";
            else key = "motive_blackmail";

            return LoadCachedVisual("UI/Motives/" + key);
        }

        public static void DrawFramedPhoto(Rect rect, Texture2D tex, string fallbackCaption = "", bool isSelected = false)
        {
            DrawShadow(rect, 3f, 0.42f);
            DrawSolidRect(rect, new Color(0.05f, 0.07f, 0.10f, 1f));
            if (tex != null)
            {
                GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), tex, ScaleMode.ScaleAndCrop);
            }
            else if (!string.IsNullOrEmpty(fallbackCaption))
            {
                _photoFallbackStyle ??= new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true,
                    normal = { textColor = TextGold }
                };
                string captionDisplay = LocalizationManager.IsPersian ? fallbackCaption : fallbackCaption.ToUpper();
                EnsureFontForText(_photoFallbackStyle, captionDisplay);
                GUI.Label(rect, captionDisplay, _photoFallbackStyle);
            }
            DrawBorder(rect, isSelected ? BrassHighlight : new Color(PolishedBrass.r, PolishedBrass.g, PolishedBrass.b, 0.65f), isSelected ? 2.5f : 1.25f);
        }

        /// <summary>
        /// Replaces internal procedural IDs (e.g., room_guest_101, obj_key_room_101, BluntForceCandlestick)
        /// with polished, human-readable Meridian House names for display in UI screens.
        /// </summary>
        public static string FormatReadableText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = raw;
            s = s.Replace("room_guest_101", "Room 101 (Guest Suite)");
            s = s.Replace("room_guest_102", "Room 102 (VIP Suite)");
            s = s.Replace("room_guest_103", "Room 103 (Dr. Sterling Suite)");
            s = s.Replace("room_staff_office", "Executive Staff Office");
            s = s.Replace("room_utility", "Maintenance & Boiler Room");
            s = s.Replace("room_dining", "Grand Dining Hall");
            s = s.Replace("room_kitchen", "Hotel Kitchen & Scullery");
            s = s.Replace("room_lobby", "Grand Lobby");
            s = s.Replace("room_reception", "Front Reception Desk");
            s = s.Replace("room_library", "Grand Library");
            s = s.Replace("room_housekeeping", "Housekeeping Storage");
            s = s.Replace("obj_key_room_101", "Room 101 Brass Keycard");
            s = s.Replace("obj_key_room_102", "Room 102 VIP Keycard");
            s = s.Replace("obj_key_room_103", "Room 103 Suite Keycard");
            s = s.Replace("obj_key_staff_office", "Executive Office Keycard");
            s = s.Replace("obj_key_utility", "Boiler Room Keycard");
            s = s.Replace("BluntForceCandlestick", "Blunt Force — Brass Candlestick");
            s = s.Replace("BluntForceWrench", "Blunt Force — Steel Pipe Wrench");
            s = s.Replace("PoisonTincture", "Cyanide Poison Tincture");
            s = s.Replace("SharpCleaver", "Sharp Blade — Meat Cleaver");
            if (LocalizationManager.IsPersian)
            {
                s = LocalizationManager.TranslateDynamicTerms(s);
            }
            return s;
        }
    }
}
