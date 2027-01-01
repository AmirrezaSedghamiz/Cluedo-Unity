using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TomorrowsCrime.Localization
{
    /// <summary>
    /// Zero-dependency Persian/Arabic contextual letter shaper + Bidirectional (RTL/LTR) layout engine
    /// built specifically for Unity IMGUI (which renders glyphs strictly left-to-right without HarfBuzz).
    ///
    /// Features:
    /// - Full 32-letter Persian contextual shaping (Isolated, Final, Initial, Medial) using
    ///   Unicode Presentation Forms-A (پ چ ژ گ ی) & Forms-B, plus Lam-Alef ligatures (لا لأ لإ لآ).
    /// - Full ZWNJ (نیم‌فاصله \u200C) support so words like "می‌خواهم" and "سرنخ‌ها" shape cleanly.
    /// - Preserves Unity Rich Text tags (<color=#...>, <b>, <i>, <size=...>) intact without reversing them.
    /// - Preserves embedded LTR tokens (numbers, times 03:10, room codes 101, keybinds [TAB]/[ESC]/[E],
    ///   English proper names/seed codes) in natural left-to-right order inside RTL Persian sentences.
    /// - Logical-order RTL word-wrapping so multi-line Persian paragraphs wrap from top to bottom cleanly.
    /// </summary>
    public static class PersianTextShaper
    {
        private readonly struct GlyphForms
        {
            public readonly char Isolated;
            public readonly char Final;
            public readonly char Initial; // '\0' if right-joining only
            public readonly char Medial;  // '\0' if right-joining only
            public readonly bool JoinsLeft;

            public GlyphForms(char iso, char fin, char ini = '\0', char med = '\0')
            {
                Isolated = iso;
                Final = fin;
                Initial = ini;
                Medial = med;
                JoinsLeft = ini != '\0';
            }
        }

        private static readonly Dictionary<char, GlyphForms> LetterMap = new Dictionary<char, GlyphForms>
        {
            // Isolated-only
            ['\u0621'] = new GlyphForms('\uFE80', '\uFE80'), // ء

            // Right-joining only (connects to preceding letter, never to following)
            ['\u0622'] = new GlyphForms('\uFE81', '\uFE82'), // آ
            ['\u0623'] = new GlyphForms('\uFE83', '\uFE84'), // أ
            ['\u0624'] = new GlyphForms('\uFE85', '\uFE86'), // ؤ
            ['\u0625'] = new GlyphForms('\uFE87', '\uFE88'), // إ
            ['\u0627'] = new GlyphForms('\uFE8D', '\uFE8E'), // ا
            ['\u0629'] = new GlyphForms('\uFE93', '\uFE94'), // ة
            ['\u062F'] = new GlyphForms('\uFEA9', '\uFEAA'), // د
            ['\u0630'] = new GlyphForms('\uFEAB', '\uFEAC'), // ذ
            ['\u0631'] = new GlyphForms('\uFEAD', '\uFEAE'), // ر
            ['\u0632'] = new GlyphForms('\uFEAF', '\uFEB0'), // ز
            ['\u0698'] = new GlyphForms('\uFB8A', '\uFB8B'), // ژ
            ['\u0648'] = new GlyphForms('\uFEED', '\uFEEE'), // و

            // Dual-joining Persian & Arabic letters
            ['\u0626'] = new GlyphForms('\uFE89', '\uFE8A', '\uFE8B', '\uFE8C'), // ئ
            ['\u0628'] = new GlyphForms('\uFE8F', '\uFE90', '\uFE91', '\uFE92'), // ب
            ['\u067E'] = new GlyphForms('\uFB56', '\uFB57', '\uFB58', '\uFB59'), // پ
            ['\u062A'] = new GlyphForms('\uFE95', '\uFE96', '\uFE97', '\uFE98'), // ت
            ['\u062B'] = new GlyphForms('\uFE99', '\uFE9A', '\uFE9B', '\uFE9C'), // ث
            ['\u062C'] = new GlyphForms('\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0'), // ج
            ['\u0686'] = new GlyphForms('\uFB7A', '\uFB7B', '\uFB7C', '\uFB7D'), // چ
            ['\u062D'] = new GlyphForms('\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4'), // ح
            ['\u062E'] = new GlyphForms('\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8'), // خ
            ['\u0633'] = new GlyphForms('\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4'), // س
            ['\u0634'] = new GlyphForms('\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8'), // ش
            ['\u0635'] = new GlyphForms('\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC'), // ص
            ['\u0636'] = new GlyphForms('\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0'), // ض
            ['\u0637'] = new GlyphForms('\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4'), // ط
            ['\u0638'] = new GlyphForms('\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8'), // ظ
            ['\u0639'] = new GlyphForms('\uFEC9', '\uFECA', '\uFECB', '\uFECC'), // ع
            ['\u063A'] = new GlyphForms('\uFECD', '\uFECE', '\uFECF', '\uFED0'), // غ
            ['\u0641'] = new GlyphForms('\uFED1', '\uFED2', '\uFED3', '\uFED4'), // ف
            ['\u0642'] = new GlyphForms('\uFED5', '\uFED6', '\uFED7', '\uFED8'), // ق
            ['\u06A9'] = new GlyphForms('\uFED9', '\uFEDA', '\uFEDB', '\uFEDC'), // ک (Persian Kaf)
            ['\u0643'] = new GlyphForms('\uFED9', '\uFEDA', '\uFEDB', '\uFEDC'), // ك (Arabic Kaf)
            ['\u06AF'] = new GlyphForms('\uFB92', '\uFB93', '\uFB94', '\uFB95'), // گ (Persian Gaf)
            ['\u0644'] = new GlyphForms('\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0'), // ل
            ['\u0645'] = new GlyphForms('\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4'), // م
            ['\u0646'] = new GlyphForms('\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8'), // ن
            ['\u0647'] = new GlyphForms('\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC'), // ه
            ['\u06CC'] = new GlyphForms('\uFBFC', '\uFBFD', '\uFBFE', '\uFBFF'), // ی (Persian Yeh - dotless final)
            ['\u064A'] = new GlyphForms('\uFBFC', '\uFBFD', '\uFBFE', '\uFBFF'), // ي -> Persian Yeh
            ['\u0649'] = new GlyphForms('\uFEEF', '\uFEF0'),                     // ى
            ['\u0640'] = new GlyphForms('\u0640', '\u0640', '\u0640', '\u0640')  // ـ Tatweel
        };

        private static readonly Dictionary<string, string> _shapeCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> _shapedOutputs = new HashSet<string>(StringComparer.Ordinal);
        private const int MaxCacheEntries = 2048;

        public static bool ContainsRtl(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if ((c >= '\u0600' && c <= '\u06FF' && !(c >= '\u0660' && c <= '\u0669') && !(c >= '\u06F0' && c <= '\u06F9')) ||
                    (c >= '\u0750' && c <= '\u077F') ||
                    (c >= '\uFB50' && c <= '\uFDFF') ||
                    (c >= '\uFE70' && c <= '\uFEFF'))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Shapes and visually orders a Persian/Bilingual string for Unity IMGUI display.
        /// Pass wrapChars > 0 for multi-line paragraphs so logical lines wrap from top to bottom
        /// (preventing Unity IMGUI's built-in wordWrap from reversing line order on RTL text).
        /// </summary>
        public static string Shape(string input, int wrapChars = 0)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            if (!ContainsRtl(input)) return input;
            if (_shapedOutputs.Contains(input) || IsAlreadyShaped(input)) return input;

            string cacheKey = wrapChars > 0 ? (wrapChars.ToString() + "|" + input) : input;
            if (_shapeCache.TryGetValue(cacheKey, out string cached))
            {
                return cached;
            }

            string result = ShapeUncached(input, wrapChars);

            if (_shapeCache.Count >= MaxCacheEntries)
            {
                _shapeCache.Clear();
                _shapedOutputs.Clear();
            }
            _shapeCache[cacheKey] = result;
            _shapedOutputs.Add(result);
            return result;
        }

        public static void ClearCache()
        {
            _shapeCache.Clear();
            _shapedOutputs.Clear();
        }

        private static bool IsAlreadyShaped(string s)
        {
            bool hasPresentationForm = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if ((c >= '\uFB50' && c <= '\uFDFF') || (c >= '\uFE70' && c <= '\uFEFF'))
                {
                    hasPresentationForm = true;
                }
                else if (c != '\u0640' && LetterMap.ContainsKey(c))
                {
                    return false;
                }
            }
            return hasPresentationForm;
        }

        private static string ShapeUncached(string input, int wrapChars)
        {
            string normalized = input.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] paragraphs = normalized.Split('\n');
            var outputLines = new List<string>(paragraphs.Length);

            for (int p = 0; p < paragraphs.Length; p++)
            {
                string para = paragraphs[p];
                if (string.IsNullOrEmpty(para))
                {
                    outputLines.Add(string.Empty);
                    continue;
                }

                if (wrapChars > 0)
                {
                    var wrapped = WrapLogicalLinePreservingTags(para, wrapChars);
                    for (int w = 0; w < wrapped.Count; w++)
                    {
                        outputLines.Add(ShapeSingleVisualLine(wrapped[w]));
                    }
                }
                else
                {
                    outputLines.Add(ShapeSingleVisualLine(para));
                }
            }

            return string.Join("\n", outputLines);
        }

        private static bool IsRichTextTagStart(string s, int index, out int endIndex)
        {
            endIndex = -1;
            if (index >= s.Length || s[index] != '<') return false;
            int close = s.IndexOf('>', index + 1);
            if (close < 0 || close - index > 36) return false;

            string inner = s.Substring(index + 1, close - index - 1);
            if (inner.StartsWith("color=", StringComparison.OrdinalIgnoreCase) ||
                inner.Equals("/color", StringComparison.OrdinalIgnoreCase) ||
                inner.Equals("b", StringComparison.OrdinalIgnoreCase) ||
                inner.Equals("/b", StringComparison.OrdinalIgnoreCase) ||
                inner.Equals("i", StringComparison.OrdinalIgnoreCase) ||
                inner.Equals("/i", StringComparison.OrdinalIgnoreCase) ||
                inner.StartsWith("size=", StringComparison.OrdinalIgnoreCase) ||
                inner.Equals("/size", StringComparison.OrdinalIgnoreCase))
            {
                endIndex = close;
                return true;
            }
            return false;
        }

        private static string GetClosingTag(string openTag)
        {
            if (openTag.StartsWith("<color=", StringComparison.OrdinalIgnoreCase)) return "</color>";
            if (openTag.StartsWith("<size=", StringComparison.OrdinalIgnoreCase)) return "</size>";
            if (openTag.Equals("<b>", StringComparison.OrdinalIgnoreCase)) return "</b>";
            if (openTag.Equals("<i>", StringComparison.OrdinalIgnoreCase)) return "</i>";
            return string.Empty;
        }

        private static List<string> WrapLogicalLinePreservingTags(string line, int maxChars)
        {
            var result = new List<string>();
            var activeOpenTags = new List<string>();

            // Tokenize into words/spaces while keeping rich-text tags attached
            var tokens = new List<(string raw, int visibleLen, bool isSpace, string tagAction)>();
            int i = 0;
            var curWord = new StringBuilder();
            int curVis = 0;

            void FlushWord()
            {
                if (curWord.Length > 0)
                {
                    tokens.Add((curWord.ToString(), curVis, false, null));
                    curWord.Clear();
                    curVis = 0;
                }
            }

            while (i < line.Length)
            {
                if (IsRichTextTagStart(line, i, out int endIdx))
                {
                    string tag = line.Substring(i, endIdx - i + 1);
                    curWord.Append(tag);
                    i = endIdx + 1;
                    continue;
                }

                char c = line[i];
                if (c == ' ')
                {
                    FlushWord();
                    tokens.Add((" ", 1, true, null));
                }
                else
                {
                    curWord.Append(c);
                    if (c != '\u200C' && !IsDiacritic(c)) curVis++;
                }
                i++;
            }
            FlushWord();

            var curLine = new StringBuilder();
            int curLineVis = 0;

            void TrackTagsInToken(string raw)
            {
                int idx = 0;
                while (idx < raw.Length)
                {
                    if (IsRichTextTagStart(raw, idx, out int eIdx))
                    {
                        string tag = raw.Substring(idx, eIdx - idx + 1);
                        if (tag.StartsWith("</"))
                        {
                            string closeName = tag.Substring(2, tag.Length - 3).Trim();
                            for (int ti = activeOpenTags.Count - 1; ti >= 0; ti--)
                            {
                                string open = activeOpenTags[ti];
                                if (open.StartsWith("<" + closeName + ">", StringComparison.OrdinalIgnoreCase) ||
                                    open.StartsWith("<" + closeName + "=", StringComparison.OrdinalIgnoreCase))
                                {
                                    activeOpenTags.RemoveAt(ti);
                                    break;
                                }
                            }
                        }
                        else
                        {
                            activeOpenTags.Add(tag);
                        }
                        idx = eIdx + 1;
                    }
                    else
                    {
                        idx++;
                    }
                }
            }

            foreach (var tok in tokens)
            {
                if (tok.isSpace && curLineVis == 0) continue;

                if (!tok.isSpace && curLineVis > 0 && curLineVis + tok.visibleLen > maxChars)
                {
                    // Close any active rich-text tags at end of this line
                    for (int t = activeOpenTags.Count - 1; t >= 0; t--)
                    {
                        curLine.Append(GetClosingTag(activeOpenTags[t]));
                    }
                    result.Add(curLine.ToString().TrimEnd());
                    curLine.Clear();
                    curLineVis = 0;

                    // Re-open active rich-text tags on the next line
                    for (int t = 0; t < activeOpenTags.Count; t++)
                    {
                        curLine.Append(activeOpenTags[t]);
                    }
                }

                curLine.Append(tok.raw);
                curLineVis += tok.visibleLen;
                TrackTagsInToken(tok.raw);
            }

            if (curLine.Length > 0)
            {
                for (int t = activeOpenTags.Count - 1; t >= 0; t--)
                {
                    curLine.Append(GetClosingTag(activeOpenTags[t]));
                }
                result.Add(curLine.ToString().Trim());
            }

            return result;
        }

        private readonly struct StyledAtom
        {
            public readonly string Text;
            public readonly string PrefixTags;
            public readonly string SuffixTags;
            public readonly bool IsLtr;
            public readonly bool IsNeutral;

            public StyledAtom(string text, string prefix, string suffix, bool isLtr, bool isNeutral)
            {
                Text = text;
                PrefixTags = prefix;
                SuffixTags = suffix;
                IsLtr = isLtr;
                IsNeutral = isNeutral;
            }
        }

        private static string ShapeSingleVisualLine(string line)
        {
            if (!ContainsRtl(line)) return line;

            // Step 1: Extract styled text chunks so rich-text tags stay cleanly attached to their own text
            var segments = new List<(string text, string openTags, string closeTags)>();
            var openStack = new List<string>();
            var buf = new StringBuilder();

            void FlushSegment()
            {
                if (buf.Length == 0) return;
                string open = openStack.Count > 0 ? string.Concat(openStack) : string.Empty;
                var closeSb = new StringBuilder();
                for (int k = openStack.Count - 1; k >= 0; k--)
                {
                    closeSb.Append(GetClosingTag(openStack[k]));
                }
                segments.Add((buf.ToString(), open, closeSb.ToString()));
                buf.Clear();
            }

            int i = 0;
            while (i < line.Length)
            {
                if (IsRichTextTagStart(line, i, out int endIdx))
                {
                    FlushSegment();
                    string tag = line.Substring(i, endIdx - i + 1);
                    if (tag.StartsWith("</"))
                    {
                        if (openStack.Count > 0) openStack.RemoveAt(openStack.Count - 1);
                    }
                    else
                    {
                        openStack.Add(tag);
                    }
                    i = endIdx + 1;
                }
                else
                {
                    buf.Append(line[i]);
                    i++;
                }
            }
            FlushSegment();

            // Step 2: Shape Persian contextual letters inside each segment and split into directional runs (RTL / LTR / Neutral)
            var rawAtoms = new List<StyledAtom>();
            foreach (var seg in segments)
            {
                string shaped = ApplyContextualShaping(seg.text);
                SplitIntoDirectionalAtoms(shaped, seg.openTags, seg.closeTags, rawAtoms);
            }

            // Step 2b: Merge contiguous RTL words with matching tags separated only by spaces or Persian punctuation
            // so Unity 6000.6's native BiDi orders multi-word Persian phrases cleanly in one RTL run.
            var atoms = new List<StyledAtom>(rawAtoms.Count);
            int rIdx = 0;
            while (rIdx < rawAtoms.Count)
            {
                var cur = rawAtoms[rIdx];
                if (!cur.IsLtr && !cur.IsNeutral)
                {
                    var phrase = new StringBuilder(cur.Text);
                    int look = rIdx + 1;
                    while (look < rawAtoms.Count)
                    {
                        var nxt = rawAtoms[look];
                        if (!nxt.IsLtr && !nxt.IsNeutral && nxt.PrefixTags == cur.PrefixTags && nxt.SuffixTags == cur.SuffixTags)
                        {
                            phrase.Append(nxt.Text);
                            look++;
                        }
                        else if (nxt.IsNeutral && IsRtlGlue(nxt.Text) &&
                                 nxt.PrefixTags == cur.PrefixTags && nxt.SuffixTags == cur.SuffixTags &&
                                 look + 1 < rawAtoms.Count &&
                                 !rawAtoms[look + 1].IsLtr && !rawAtoms[look + 1].IsNeutral &&
                                 rawAtoms[look + 1].PrefixTags == cur.PrefixTags && rawAtoms[look + 1].SuffixTags == cur.SuffixTags)
                        {
                            phrase.Append(nxt.Text);
                            phrase.Append(rawAtoms[look + 1].Text);
                            look += 2;
                        }
                        else
                        {
                            break;
                        }
                    }
                    atoms.Add(new StyledAtom(phrase.ToString(), cur.PrefixTags, cur.SuffixTags, isLtr: false, isNeutral: false));
                    rIdx = look;
                }
                else
                {
                    atoms.Add(cur);
                    rIdx++;
                }
            }

            // Step 3: Resolve neutral atoms (spaces, punctuation) adjacent to LTR runs
            // Keep internal LTR separators (e.g., "03:10", "1/4", "[TAB]", "TC-1A2B3C4D", "Room 101") grouped with LTR
            var merged = new List<StyledAtom>(atoms.Count);
            int idx = 0;
            while (idx < atoms.Count)
            {
                var cur = atoms[idx];
                if (cur.IsLtr)
                {
                    // Merge consecutive LTR atoms separated by neutral glue (spaces, :, /, -, ., +) when followed by LTR
                    var group = new List<StyledAtom> { cur };
                    int look = idx + 1;
                    while (look < atoms.Count)
                    {
                        if (atoms[look].IsLtr)
                        {
                            group.Add(atoms[look]);
                            look++;
                        }
                        else if (atoms[look].IsNeutral && IsLtrGlue(atoms[look].Text) &&
                                 look + 1 < atoms.Count && atoms[look + 1].IsLtr)
                        {
                            group.Add(atoms[look]);
                            group.Add(atoms[look + 1]);
                            look += 2;
                        }
                        else
                        {
                            break;
                        }
                    }

                    // Check if immediately wrapped by matching [ ... ] brackets around an LTR keybind like [TAB] or [ESC / E]
                    if (merged.Count > 0 && merged[merged.Count - 1].IsNeutral && merged[merged.Count - 1].Text == "[" &&
                        look < atoms.Count && atoms[look].IsNeutral && atoms[look].Text == "]")
                    {
                        var openBr = merged[merged.Count - 1];
                        merged.RemoveAt(merged.Count - 1);
                        var closeBr = atoms[look];
                        look++;

                        var sbLtr = new StringBuilder();
                        sbLtr.Append(openBr.PrefixTags).Append('[').Append(openBr.SuffixTags);
                        foreach (var g in group)
                        {
                            sbLtr.Append(g.PrefixTags).Append(g.Text).Append(g.SuffixTags);
                        }
                        sbLtr.Append(closeBr.PrefixTags).Append(']').Append(closeBr.SuffixTags);
                        merged.Add(new StyledAtom(sbLtr.ToString(), string.Empty, string.Empty, isLtr: true, isNeutral: false));
                    }
                    else
                    {
                        var sbLtr = new StringBuilder();
                        foreach (var g in group)
                        {
                            sbLtr.Append(g.PrefixTags).Append(g.Text).Append(g.SuffixTags);
                        }
                        merged.Add(new StyledAtom(sbLtr.ToString(), string.Empty, string.Empty, isLtr: true, isNeutral: false));
                    }
                    idx = look;
                }
                else
                {
                    merged.Add(cur);
                    idx++;
                }
            }

            // Step 4: Reverse top-level atom sequence for right-to-left visual layout in Unity's LTR base direction.
            // Unity 6000.6's IMGUI TextCore BiDi automatically reverses each contiguous RTL run ONCE, so keep
            // RTL Presentation-Form characters in LOGICAL order (do NOT reverse inside RTL words/phrases).
            // Mirror neutral boundary punctuation/brackets and keep LTR tokens intact.
            var finalSb = new StringBuilder(line.Length + 32);
            for (int k = merged.Count - 1; k >= 0; k--)
            {
                var atom = merged[k];
                if (atom.IsLtr || !atom.IsNeutral)
                {
                    finalSb.Append(atom.PrefixTags).Append(atom.Text).Append(atom.SuffixTags);
                }
                else
                {
                    finalSb.Append(atom.PrefixTags);
                    for (int c = atom.Text.Length - 1; c >= 0; c--)
                    {
                        finalSb.Append(MirrorBracket(atom.Text[c]));
                    }
                    finalSb.Append(atom.SuffixTags);
                }
            }

            return finalSb.ToString();
        }

        private static bool IsRtlGlue(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != ' ' && c != '،' && c != '؛' && c != '؟' && c != 'ـ')
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsLtrGlue(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != ' ' && c != ':' && c != '/' && c != '-' && c != '.' && c != '+' && c != '_' && c != '%')
                {
                    return false;
                }
            }
            return true;
        }

        private static char MirrorBracket(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '«': return '»';
                case '»': return '«';
                default: return c;
            }
        }

        private static void SplitIntoDirectionalAtoms(string shaped, string openTags, string closeTags, List<StyledAtom> output)
        {
            if (string.IsNullOrEmpty(shaped)) return;

            int i = 0;
            while (i < shaped.Length)
            {
                char c = shaped[i];

                // Isolate square brackets so [TAB] / [ESC] can be cleanly recognized as LTR keybind tokens
                if (c == '[' || c == ']')
                {
                    output.Add(new StyledAtom(c.ToString(), openTags, closeTags, isLtr: false, isNeutral: true));
                    i++;
                    continue;
                }

                int cls = ClassifyChar(c); // 1 = RTL, 2 = LTR, 0 = Neutral
                int start = i;
                i++;
                while (i < shaped.Length)
                {
                    char nc = shaped[i];
                    if (nc == '[' || nc == ']') break;
                    int ncls = ClassifyChar(nc);
                    if (ncls != cls) break;
                    i++;
                }

                string sub = shaped.Substring(start, i - start);
                output.Add(new StyledAtom(sub, openTags, closeTags, isLtr: cls == 2, isNeutral: cls == 0));
            }
        }

        private static int ClassifyChar(char c)
        {
            if ((c >= '\u0600' && c <= '\u06FF' && !(c >= '\u06F0' && c <= '\u06F9') && !(c >= '\u0660' && c <= '\u0669')) ||
                (c >= '\uFB50' && c <= '\uFDFF') ||
                (c >= '\uFE70' && c <= '\uFEFF'))
            {
                return 1; // RTL Arabic/Persian letter
            }

            if ((c >= 'A' && c <= 'Z') ||
                (c >= 'a' && c <= 'z') ||
                (c >= '0' && c <= '9') ||
                (c >= '\u06F0' && c <= '\u06F9') || // Persian digits ۰-۹ stay LTR (101 reads 1-0-1)
                (c >= '\u0660' && c <= '\u0669'))
            {
                return 2; // LTR Latin / Digits
            }

            return 0; // Neutral (spaces, punctuation)
        }

        private static bool IsDiacritic(char c)
        {
            return (c >= '\u064B' && c <= '\u065F') || c == '\u0670' || (c >= '\u06D6' && c <= '\u06ED');
        }

        private static bool CanJoinToNext(char c)
        {
            return LetterMap.TryGetValue(c, out var forms) && forms.JoinsLeft;
        }

        private static bool IsShapableLetter(char c)
        {
            return LetterMap.ContainsKey(c);
        }

        private static string ApplyContextualShaping(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            // Strip diacritics / ZWNJ cleanly while honoring ZWNJ join-breaking
            var sb = new StringBuilder(text.Length);
            int n = text.Length;

            for (int i = 0; i < n; i++)
            {
                char cur = text[i];

                // ZWNJ (نیم‌فاصله) is invisible and simply prevents joining
                if (cur == '\u200C' || cur == '\u200D' || IsDiacritic(cur))
                {
                    continue;
                }

                if (!LetterMap.TryGetValue(cur, out var forms))
                {
                    sb.Append(cur);
                    continue;
                }

                // Look backward (skipping diacritics, stopping at ZWNJ)
                bool prevJoins = false;
                for (int p = i - 1; p >= 0; p--)
                {
                    char pc = text[p];
                    if (IsDiacritic(pc)) continue;
                    if (pc == '\u200C') { prevJoins = false; break; }
                    prevJoins = CanJoinToNext(pc);
                    break;
                }

                // Handle Lam-Alef ligatures (ل + ا/آ/أ/إ)
                if (cur == '\u0644')
                {
                    int nextIdx = -1;
                    for (int nx = i + 1; nx < n; nx++)
                    {
                        if (IsDiacritic(text[nx])) continue;
                        nextIdx = nx;
                        break;
                    }

                    if (nextIdx >= 0)
                    {
                        char nextChar = text[nextIdx];
                        char ligIso = '\0', ligFin = '\0';
                        if (nextChar == '\u0622') { ligIso = '\uFEF5'; ligFin = '\uFEF6'; }      // لآ
                        else if (nextChar == '\u0623') { ligIso = '\uFEF7'; ligFin = '\uFEF8'; } // لأ
                        else if (nextChar == '\u0625') { ligIso = '\uFEF9'; ligFin = '\uFEFA'; } // لإ
                        else if (nextChar == '\u0627') { ligIso = '\uFEFB'; ligFin = '\uFEFC'; } // لا

                        if (ligIso != '\0')
                        {
                            sb.Append(prevJoins ? ligFin : ligIso);
                            i = nextIdx; // Consume the Alef too
                            continue;
                        }
                    }
                }

                // Look forward (skipping diacritics, stopping at ZWNJ)
                bool nextJoins = false;
                if (forms.JoinsLeft)
                {
                    for (int nx = i + 1; nx < n; nx++)
                    {
                        char nc = text[nx];
                        if (IsDiacritic(nc)) continue;
                        if (nc == '\u200C') { nextJoins = false; break; }
                        nextJoins = IsShapableLetter(nc) && nc != '\u0621'; // Hamza doesn't join
                        break;
                    }
                }

                if (prevJoins && nextJoins && forms.Medial != '\0')
                {
                    sb.Append(forms.Medial);
                }
                else if (prevJoins)
                {
                    sb.Append(forms.Final);
                }
                else if (nextJoins && forms.Initial != '\0')
                {
                    sb.Append(forms.Initial);
                }
                else
                {
                    sb.Append(forms.Isolated);
                }
            }

            return sb.ToString();
        }
    }
}
