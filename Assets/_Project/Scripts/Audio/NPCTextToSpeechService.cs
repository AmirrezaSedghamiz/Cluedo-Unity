using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using TomorrowsCrime.Localization;
using TomorrowsCrime.Procedural.NPCs;

namespace TomorrowsCrime.Audio
{
    /// <summary>
    /// Studio-grade Neural Voice & Text-To-Speech service for Tomorrow's Crime.
    ///
    /// Tier 1 (Instant, Zero-Latency): Plays pre-generated Microsoft Neural Voice AudioClips
    /// from Resources/Audio/Voices/<npcId>_<hash12> through a dedicated Unity AudioSource,
    /// cast with 13 distinct age-, gender-, accent-, and emotion-tailored human voices.
    /// Exposes real-time RMS speech amplitude (CurrentSpeechAmplitude) for syllable-synced
    /// facial & head animation in NPCProceduralAnimator.
    ///
    /// Tier 2 (Dynamic Runtime Lines): For procedurally interpolated lines (e.g., case titles
    /// or dynamic police briefings), synthesizes & disk-caches a neural MP3 using the exact
    /// same character voice via local Python edge-tts, streaming it seamlessly into the Unity AudioSource.
    ///
    /// Tier 3 (Offline Fallback): Gracefully falls back to Windows SAPI SSML if offline and uncached.
    /// </summary>
    public static class NPCTextToSpeechService
    {
        public readonly struct NeuralVoiceCast
        {
            public readonly string VoiceName;
            public readonly int BasePitchHz;
            public readonly int BaseRatePercent;

            public NeuralVoiceCast(string voiceName, int basePitchHz, int baseRatePercent)
            {
                VoiceName = voiceName;
                BasePitchHz = basePitchHz;
                BaseRatePercent = baseRatePercent;
            }
        }

        private sealed class VoicePlayerHost : MonoBehaviour
        {
            [System.NonSerialized] public AudioSource Source;
            [System.NonSerialized] public Coroutine ActiveDynamicRoutine;
            [System.NonSerialized] public float SmoothedAmplitude;
            private readonly float[] _sampleBuffer = new float[256];

            private void Awake()
            {
                Source = gameObject.AddComponent<AudioSource>();
                Source.playOnAwake = false;
                Source.loop = false;
                Source.spatialBlend = 0f; // Clear cinematic dialogue presence
                Source.priority = 32;
                Source.volume = 0.96f;
                SyncMixerGroup();
            }

            public void SyncMixerGroup()
            {
                if (Source != null && AudioManager.Instance != null && AudioManager.Instance.SfxMixerGroup != null)
                {
                    Source.outputAudioMixerGroup = AudioManager.Instance.SfxMixerGroup;
                }
            }

            private void Update()
            {
                if (Source != null && Source.isPlaying)
                {
                    Source.GetOutputData(_sampleBuffer, 0);
                    double sumSq = 0.0;
                    for (int i = 0; i < _sampleBuffer.Length; i++)
                    {
                        float s = _sampleBuffer[i];
                        sumSq += s * s;
                    }
                    float rms = Mathf.Sqrt((float)(sumSq / _sampleBuffer.Length));
                    float normalized = Mathf.Clamp01(rms * 5.2f);
                    float smoothRate = normalized > SmoothedAmplitude ? 24f : 12f;
                    SmoothedAmplitude = Mathf.Lerp(SmoothedAmplitude, normalized, 1f - Mathf.Exp(-smoothRate * Time.unscaledDeltaTime));
                }
                else
                {
                    SmoothedAmplitude = Mathf.Lerp(SmoothedAmplitude, 0f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                    if (ActiveDynamicRoutine == null && _activeProcess == null && !string.IsNullOrEmpty(_activeSpeakerNpcId))
                    {
                        _activeSpeakerNpcId = null;
                    }
                }
            }

            private void OnDestroy()
            {
                StopAllCoroutines();
                ActiveDynamicRoutine = null;
                if (_host == this)
                {
                    _host = null;
                }
            }
        }

        private static readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private static readonly Dictionary<string, AudioClip> _runtimeDiskCache = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private static readonly Queue<string> _runtimeDiskOrder = new Queue<string>();
        private const int MaxRuntimeDiskCacheEntries = 64;
        private static VoicePlayerHost _host;
        private static Process _activeProcess;
        private static Process _activeSynthProcess;
        private static string _activeSpeakerNpcId;
        private static int _speechRequestToken;
        private static string _cachedPythonPath;
        private static bool _pythonSearched;
        private static bool _hooksRegistered;
        private static float _voiceVolume = 0.96f;

        public enum VoiceSfxIntent
        {
            Greeting,
            Question,
            Thinking,
            Surprised,
            SternDenial,
            WarmAgreement,
            NervousSigh,
            Neutral
        }

        public readonly struct RealVoiceCast
        {
            public readonly string ActorBank;
            public readonly float PitchMultiplier;
            public readonly float VolumeScale;
            public readonly string ActorLabel;

            public RealVoiceCast(string actorBank, float pitchMultiplier, float volumeScale, string actorLabel)
            {
                ActorBank = actorBank;
                PitchMultiplier = pitchMultiplier;
                VolumeScale = volumeScale;
                ActorLabel = actorLabel;
            }
        }

        /// <summary>
        /// When true (default), NPC dialogue plays genuine human voice-actor (dubber) recordings
        /// from Resources/Audio/RealVoices/<actorBank>/ instead of synthetic AI TTS speech.
        /// </summary>
        public static bool UseRealHumanVoiceSfx { get; set; } = true;

        private static readonly string[] RealVoiceBanks =
        {
            "male_distinguished",
            "male_expressive",
            "female_bright",
            "female_mature"
        };

        // Deterministic fallback manifest matching curated files on disk (also used in EditMode tests).
        private static readonly Dictionary<string, string[]> RealVoiceClipManifest = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["male_distinguished"] = new[]
            {
                "greeting_01", "greeting_02", "greeting_03",
                "thinking_01", "stern_01", "question_01",
                "warm_01", "warm_02",
                "neutral_01", "neutral_02", "neutral_03"
            },
            ["male_expressive"] = new[]
            {
                "greeting_01", "greeting_02",
                "stern_01", "stern_02",
                "warm_01", "warm_02", "warm_03",
                "thinking_01", "question_01", "neutral_01"
            },
            ["female_bright"] = new[]
            {
                "greeting_01", "greeting_02", "greeting_03",
                "question_01", "question_02", "question_03",
                "thinking_01",
                "warm_01", "warm_02", "warm_03",
                "surprised_01", "surprised_02",
                "nervous_01", "nervous_02",
                "stern_01",
                "neutral_01", "neutral_02"
            },
            ["female_mature"] = new[]
            {
                "greeting_01", "greeting_02",
                "thinking_01", "thinking_02",
                "surprised_01", "surprised_02",
                "question_01", "question_02",
                "stern_01", "stern_02",
                "nervous_01", "nervous_02",
                "warm_01", "warm_02",
                "neutral_01", "neutral_02"
            }
        };

        private static readonly Dictionary<string, string> _lastRealClipPerNpc = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<string>> _runtimeBankClipNames = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public static RealVoiceCast GetRealHumanVoiceCast(string npcId, NPCRole role)
        {
            switch (npcId)
            {
                case "npc_receptionist_celeste":
                    return new RealVoiceCast("female_bright", 1.02f, 0.96f, "Celeste (Bright Female)");
                case "npc_maid_clara":
                    return new RealVoiceCast("female_bright", 1.05f, 0.94f, "Clara (Soft Bright Female)");
                case "npc_madame_valerie":
                    return new RealVoiceCast("female_mature", 0.95f, 0.98f, "Madame Valerie (Mature Female)");
                case "npc_journalist_monroe":
                    return new RealVoiceCast("female_mature", 1.03f, 0.98f, "Monroe (Sharp Female)");
                case "npc_lord_harrington":
                    return new RealVoiceCast("male_distinguished", 0.93f, 1.00f, "Lord Harrington (Deep Aristocrat)");
                case "npc_manager_adler":
                    return new RealVoiceCast("male_distinguished", 0.97f, 0.98f, "Adler (Polished Manager)");
                case "npc_dr_sterling":
                    return new RealVoiceCast("male_distinguished", 0.95f, 0.96f, "Dr. Sterling (Measured Male)");
                case "npc_concierge_pierre":
                    return new RealVoiceCast("male_distinguished", 1.01f, 0.97f, "Pierre (Courteous Concierge)");
                case "npc_police_vance":
                    return new RealVoiceCast("male_distinguished", 0.94f, 1.00f, "Inspector Vance (Commanding Male)");
                case "npc_chef_marcel":
                    return new RealVoiceCast("male_expressive", 1.04f, 1.00f, "Chef Marcel (Animated Male)");
                case "npc_engineer_otto":
                    return new RealVoiceCast("male_expressive", 0.93f, 0.98f, "Otto (Gruff Engineer)");
                case "npc_police_miller":
                    return new RealVoiceCast("male_expressive", 1.01f, 0.98f, "Forensic Miller (Alert Male)");
                case "npc_police_hayes":
                    return new RealVoiceCast("male_expressive", 1.05f, 0.97f, "Officer Hayes (Brisk Male)");
                case "npc_assistant_arthur":
                    return new RealVoiceCast("male_expressive", 0.99f, 0.96f, "Arthur (Steady Partner)");
            }

            bool isFemale = role == NPCRole.Receptionist || role == NPCRole.HousekeepingMaid ||
                            role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
            if (isFemale)
            {
                bool mature = role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
                return mature
                    ? new RealVoiceCast("female_mature", 0.98f, 0.96f, "Female Guest")
                    : new RealVoiceCast("female_bright", 1.02f, 0.96f, "Female Staff");
            }
            bool distinguished = role == NPCRole.Concierge || role == NPCRole.HotelManager || role == NPCRole.DoctorGuest;
            return distinguished
                ? new RealVoiceCast("male_distinguished", 0.98f, 0.96f, "Male Staff")
                : new RealVoiceCast("male_expressive", 1.00f, 0.96f, "Male Guest");
        }

        public static VoiceSfxIntent ClassifyVoiceIntent(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return VoiceSfxIntent.Neutral;
            string t = text.Trim();
            string lower = t.ToLowerInvariant();

            // 1. Stern denial / confrontation
            if (lower.Contains("how dare") || lower.Contains("interrupt") || lower.Contains("leave me") ||
                lower.Contains("never") || lower.Contains("not a police") || lower.Contains("no!") ||
                lower.Contains("liar") || lower.Contains("accuse") || lower.Contains("absurd") ||
                t.Contains("هرگز") || t.Contains("جرات") || t.Contains("دروغ") || t.Contains("ترک کن"))
            {
                return VoiceSfxIntent.SternDenial;
            }

            // 2. Surprise / strong exclamation
            if (t.Contains("?!") || t.Contains("؟!") || lower.Contains("sacré") || lower.Contains("oh!") ||
                lower.Contains("what!") || lower.Contains("impossible") || lower.Contains("good heavens") ||
                lower.Contains("oh, darling") || t.Contains("خدای من") || t.Contains("غیرممکن") || t.Contains("وای"))
            {
                return VoiceSfxIntent.Surprised;
            }

            // 3. Nervous / hesitant
            if (lower.StartsWith("o-oh") || lower.StartsWith("i-i") || lower.Contains("sorry") ||
                lower.Contains("excuse") || lower.Contains("please") || lower.Contains("terrible") ||
                t.Contains("ببخشید") || t.Contains("متاسفم") || t.Contains("متأسفم") || t.Contains("لطفاً") ||
                t.Contains("..."))
            {
                return VoiceSfxIntent.NervousSigh;
            }

            // 4. Question
            if (t.Contains("?") || t.Contains("؟") ||
                lower.StartsWith("what ") || lower.StartsWith("who ") || lower.StartsWith("where ") ||
                lower.StartsWith("why ") || lower.StartsWith("how ") ||
                t.StartsWith("آیا ") || t.StartsWith("چرا ") || t.StartsWith("کجا ") || t.StartsWith("کی "))
            {
                return VoiceSfxIntent.Question;
            }

            // 5. Greeting
            if (lower.Contains("bonsoir") || lower.Contains("good evening") || lower.Contains("guten abend") ||
                lower.Contains("good afternoon") || lower.Contains("good morning") || lower.Contains("hello") ||
                lower.Contains("welcome") || lower.Contains("glad you made it") || lower.Contains("evening, detective") ||
                t.Contains("سلام") || t.Contains("شب بخیر") || t.Contains("خوش آمدید") || t.Contains("درود"))
            {
                return VoiceSfxIntent.Greeting;
            }

            // 6. Thinking / analytical / forensic
            if (lower.Contains("hmm") || lower.Contains("hmph") || lower.StartsWith("ah,") || lower.StartsWith("well,") ||
                lower.Contains("forensic") || lower.Contains("evidence") || lower.Contains("clue") ||
                lower.Contains("ledger") || lower.Contains("toxicology") || lower.Contains("residue") ||
                t.Contains("سرنخ") || t.Contains("مدرک") || t.Contains("بررسی") || t.Contains("پزشکی قانونی"))
            {
                return VoiceSfxIntent.Thinking;
            }

            // 7. Warm / agreement
            if (lower.Contains("thank") || lower.Contains("certainly") || lower.Contains("of course") ||
                lower.Contains("glad") || lower.Contains("deal") || lower.StartsWith("yes") ||
                lower.Contains("at your service") || lower.Contains("ready whenever") ||
                t.Contains("بله") || t.Contains("حتماً") || t.Contains("ممنون") || t.Contains("سپاس"))
            {
                return VoiceSfxIntent.WarmAgreement;
            }

            if (t.Contains("!")) return VoiceSfxIntent.Surprised;
            return VoiceSfxIntent.Neutral;
        }

        private static string GetIntentPrefix(VoiceSfxIntent intent)
        {
            switch (intent)
            {
                case VoiceSfxIntent.Greeting: return "greeting_";
                case VoiceSfxIntent.Question: return "question_";
                case VoiceSfxIntent.Thinking: return "thinking_";
                case VoiceSfxIntent.Surprised: return "surprised_";
                case VoiceSfxIntent.SternDenial: return "stern_";
                case VoiceSfxIntent.WarmAgreement: return "warm_";
                case VoiceSfxIntent.NervousSigh: return "nervous_";
                default: return "neutral_";
            }
        }

        private static List<string> GetClipNamesForBank(string bank)
        {
            if (_runtimeBankClipNames.TryGetValue(bank, out var cached) && cached.Count > 0)
            {
                return cached;
            }

            var list = new List<string>();
            try
            {
                var loaded = Resources.LoadAll<AudioClip>("Audio/RealVoices/" + bank);
                if (loaded != null)
                {
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        if (loaded[i] != null && !string.IsNullOrEmpty(loaded[i].name))
                        {
                            list.Add(loaded[i].name);
                            string resPath = "Audio/RealVoices/" + bank + "/" + loaded[i].name;
                            _clipCache["real:" + resPath] = loaded[i];
                        }
                    }
                }
            }
            catch { }

            if (list.Count == 0 && RealVoiceClipManifest.TryGetValue(bank, out var manifest))
            {
                list.AddRange(manifest);
            }

            list.Sort(StringComparer.Ordinal);
            if (list.Count > 0) _runtimeBankClipNames[bank] = list;
            return list;
        }

        /// <summary>
        /// Selects a real human voice-actor Resources path (without file extension) matching
        /// the NPC's gender/role bank and the dialogue line's emotional intent, rotating away
        /// from the previous clip played for the same NPC whenever multiple clips match.
        /// </summary>
        public static string SelectRealHumanVoiceResourcePath(string npcId, NPCRole role, string text)
        {
            var cast = GetRealHumanVoiceCast(npcId, role);
            var intent = ClassifyVoiceIntent(text);
            string bank = cast.ActorBank;
            var allClips = GetClipNamesForBank(bank);
            if (allClips.Count == 0) return null;

            string[] fallbackPrefixes =
            {
                GetIntentPrefix(intent),
                intent == VoiceSfxIntent.Surprised ? "question_" :
                intent == VoiceSfxIntent.SternDenial ? "thinking_" :
                intent == VoiceSfxIntent.NervousSigh ? "thinking_" :
                "neutral_",
                "neutral_",
                "greeting_"
            };

            var candidates = new List<string>();
            for (int p = 0; p < fallbackPrefixes.Length && candidates.Count == 0; p++)
            {
                string pref = fallbackPrefixes[p];
                for (int i = 0; i < allClips.Count; i++)
                {
                    if (allClips[i].StartsWith(pref, StringComparison.OrdinalIgnoreCase))
                    {
                        candidates.Add(allClips[i]);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                candidates.AddRange(allClips);
            }

            string speakerKey = string.IsNullOrEmpty(npcId) ? "default" : npcId;
            string lastClip = _lastRealClipPerNpc.TryGetValue(speakerKey, out var prev) ? prev : null;

            // Deterministic hash seed from speaker + line so tests & variety feel organic
            string seedKey = ComputeVoiceClipKey(speakerKey, text);
            int startIdx = 0;
            if (seedKey.Length >= 4 && uint.TryParse(seedKey.Substring(seedKey.Length - 4), System.Globalization.NumberStyles.HexNumber, null, out uint h))
            {
                startIdx = (int)(h % (uint)candidates.Count);
            }

            string chosen = candidates[startIdx];
            if (candidates.Count > 1 && chosen == lastClip)
            {
                chosen = candidates[(startIdx + 1) % candidates.Count];
            }

            _lastRealClipPerNpc[speakerKey] = chosen;
            return "Audio/RealVoices/" + bank + "/" + chosen;
        }

        private static AudioClip LoadRealHumanClip(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            string cacheKey = "real:" + resourcePath;
            if (_clipCache.TryGetValue(cacheKey, out AudioClip cached) && cached != null)
            {
                return cached;
            }
            AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
            if (loaded != null)
            {
                _clipCache[cacheKey] = loaded;
            }
            return loaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            KillActiveProcess();
            _clipCache.Clear();
            _lastRealClipPerNpc.Clear();
            _runtimeBankClipNames.Clear();
            ClearRuntimeDiskCache();
            _host = null;
            _activeSpeakerNpcId = null;
            _speechRequestToken = 0;
            _cachedPythonPath = null;
            _pythonSearched = false;
            _hooksRegistered = false;
            UseRealHumanVoiceSfx = true;
        }

        private static void ClearRuntimeDiskCache()
        {
            foreach (var kvp in _runtimeDiskCache)
            {
                if (kvp.Value != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(kvp.Value);
                    else UnityEngine.Object.DestroyImmediate(kvp.Value);
                }
            }
            _runtimeDiskCache.Clear();
            _runtimeDiskOrder.Clear();
        }

        private static void StoreRuntimeDiskClip(string key, AudioClip clip)
        {
            if (clip == null) return;
            if (_runtimeDiskCache.TryGetValue(key, out AudioClip oldClip) && oldClip != null && oldClip != clip)
            {
                UnityEngine.Object.Destroy(oldClip);
            }
            else if (!_runtimeDiskCache.ContainsKey(key))
            {
                _runtimeDiskOrder.Enqueue(key);
            }
            _runtimeDiskCache[key] = clip;

            while (_runtimeDiskOrder.Count > MaxRuntimeDiskCacheEntries)
            {
                string evictKey = _runtimeDiskOrder.Dequeue();
                if (_runtimeDiskCache.TryGetValue(evictKey, out AudioClip evictClip))
                {
                    if (evictClip != null) UnityEngine.Object.Destroy(evictClip);
                    _runtimeDiskCache.Remove(evictKey);
                }
            }
        }

        public static float VoiceVolume
        {
            get => _voiceVolume;
            set
            {
                _voiceVolume = Mathf.Clamp01(value);
                if (_host != null && _host.Source != null)
                {
                    _host.Source.volume = _voiceVolume;
                }
            }
        }

        public static string ActiveSpeakerNpcId => IsSpeaking ? _activeSpeakerNpcId : null;

        public static float CurrentSpeechAmplitude
        {
            get
            {
                if (_host != null && _host.Source != null && _host.Source.isPlaying)
                {
                    return _host.SmoothedAmplitude;
                }
                if (_activeProcess != null)
                {
                    try
                    {
                        if (!_activeProcess.HasExited)
                        {
                            return 0.35f + 0.25f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 11f));
                        }
                    }
                    catch { }
                }
                return 0f;
            }
        }

        public static bool IsSpeaking
        {
            get
            {
                if (_host != null)
                {
                    if (_host.Source != null && _host.Source.isPlaying) return true;
                    if (_host.ActiveDynamicRoutine != null) return true;
                }
                try
                {
                    return _activeProcess != null && !_activeProcess.HasExited;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Normalizes dialogue text identically to generate_npc_voices.py.
        /// </summary>
        public static string NormalizeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            return Regex.Replace(text.Trim(), @"\s+", " ");
        }

        /// <summary>
        /// Computes the deterministic Resources/Audio/Voices clip key: <npcId>_<12-hex FNV-1a 64-bit>.
        /// Matches Python generate_npc_voices.py byte-for-byte.
        /// </summary>
        public static string ComputeVoiceClipKey(string npcId, string text)
        {
            string safeId = string.IsNullOrEmpty(npcId) ? "npc_concierge_pierre" : npcId.Trim();
            string norm = NormalizeText(text);
            string composite = safeId + "|" + norm;
            byte[] utf8 = Encoding.UTF8.GetBytes(composite);

            ulong h = 0xCBF29CE484222325UL;
            for (int i = 0; i < utf8.Length; i++)
            {
                h ^= utf8[i];
                h *= 0x100000001B3UL;
            }
            string hex12 = h.ToString("x16").Substring(0, 12);
            return safeId + "_" + hex12;
        }

        /// <summary>
        /// Returns the studio Microsoft Neural Voice casting assigned to each character.
        /// Automatically selects Persian Neural voices (fa-IR-DilaraNeural / fa-IR-FaridNeural)
        /// with tailored age & personality prosody when Persian language or RTL text is active.
        /// </summary>
        /// <summary>
        /// Normalizes mixed Persian strings (keybinds, room numbers, loanwords, homographs)
        /// into accurate, natural spoken Persian strictly for TTS engines.
        /// Never used when hashing clip keys so Unity Resources lookup stays exact.
        /// </summary>
        public static string NormalizePersianForTts(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string s = NormalizeText(text);
            s = s.Replace("[TAB]", "تَب").Replace("[Tab]", "تَب");
            s = Regex.Replace(s, @"\bTab\b", "تَب", RegexOptions.IgnoreCase);
            s = s.Replace("[ESC]", "اِسکیپ").Replace("[Esc]", "اِسکیپ");
            s = s.Replace("[SPACE]", "اسپِیس").Replace("[Space]", "اسپِیس");
            s = s.Replace("[RMB]", "کلیک راست").Replace("[LMB]", "کلیک چپ").Replace("[MMB]", "کلیک وسط");
            s = s.Replace("[H]", "اِچ").Replace("[F]", "اِف").Replace("[K]", "کِی").Replace("[E]", "ای");
            s = Regex.Replace(s, @"\[([A-Za-z])\]", m => "کلید " + m.Groups[1].Value.ToUpperInvariant());
            s = Regex.Replace(s, @"(?<![A-Za-z])H(?![A-Za-z])", "اِچ");
            s = Regex.Replace(s, @"(?<![A-Za-z])F(?![A-Za-z])", "اِف");
            s = Regex.Replace(s, @"(?<![A-Za-z])K(?![A-Za-z])", "کِی");
            s = s.Replace("1928", "هزار و نهصد و بیست و هشت");
            s = s.Replace("101", "صد و یک").Replace("102", "صد و دو").Replace("103", "صد و سه").Replace("104", "صد و چهار");
            s = s.Replace("105", "صد و پنج").Replace("201", "دویست و یک").Replace("202", "دویست و دو").Replace("203", "دویست و سه");
            s = s.Replace("204", "دویست و چهار").Replace("301", "سیصد و یک").Replace("302", "سیصد و دو");
            s = s.Replace("کلیدو", "کلودو");
            s = s.Replace("مریدین", "مِریدیِن");
            s = s.Replace("نه مظنون", "نُه نفر مظنون");
            s = s.Replace("مون دیو", "مُن دیو");
            s = Regex.Replace(s, @"(?<![\u0600-\u06FF])پیر(?![\u0600-\u06FF])", "پی‌یر");
            s = Regex.Replace(s, @"(?<![\u0600-\u06FF])اتو(?![\u0600-\u06FF])", "اُتو");
            s = Regex.Replace(s, @"(?<![\u0600-\u06FF])شری(?![\u0600-\u06FF])", "شِری");
            return s;
        }

        public static NeuralVoiceCast GetNeuralVoiceCast(string npcId, NPCRole role, bool forcePersian = false)
        {
            if (forcePersian || LocalizationManager.IsPersian)
            {
                // Gentle, natural prosody ranges (no extreme ±15Hz distortion)
                switch (npcId)
                {
                    case "npc_receptionist_celeste": return new NeuralVoiceCast("fa-IR-DilaraNeural", +3, -2);
                    case "npc_maid_clara":           return new NeuralVoiceCast("fa-IR-DilaraNeural", +4, -4);
                    case "npc_madame_valerie":       return new NeuralVoiceCast("fa-IR-DilaraNeural", -3, -5);
                    case "npc_journalist_monroe":    return new NeuralVoiceCast("fa-IR-DilaraNeural", +1, +3);
                    case "npc_concierge_pierre":     return new NeuralVoiceCast("fa-IR-FaridNeural", -1, -2);
                    case "npc_chef_marcel":          return new NeuralVoiceCast("fa-IR-FaridNeural", -1, +4);
                    case "npc_engineer_otto":        return new NeuralVoiceCast("fa-IR-FaridNeural", -4, -4);
                    case "npc_manager_adler":        return new NeuralVoiceCast("fa-IR-FaridNeural", -2, -2);
                    case "npc_lord_harrington":      return new NeuralVoiceCast("fa-IR-FaridNeural", -4, -5);
                    case "npc_dr_sterling":          return new NeuralVoiceCast("fa-IR-FaridNeural", -2, -3);
                    case "npc_police_vance":         return new NeuralVoiceCast("fa-IR-FaridNeural", -3, -2);
                    case "npc_police_miller":        return new NeuralVoiceCast("fa-IR-FaridNeural", +2, +2);
                    case "npc_police_hayes":         return new NeuralVoiceCast("fa-IR-FaridNeural", +1, +2);
                    case "npc_assistant_arthur":     return new NeuralVoiceCast("fa-IR-FaridNeural", 0, -2);
                }
                bool isFemaleFa = role == NPCRole.Receptionist || role == NPCRole.HousekeepingMaid ||
                                  role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
                return isFemaleFa
                    ? new NeuralVoiceCast("fa-IR-DilaraNeural", +2, -2)
                    : new NeuralVoiceCast("fa-IR-FaridNeural", -1, -2);
            }

            switch (npcId)
            {
                case "npc_receptionist_celeste":
                    return new NeuralVoiceCast("en-US-AvaMultilingualNeural", +6, -3);
                case "npc_maid_clara":
                    return new NeuralVoiceCast("en-IE-EmilyNeural", +6, -6);
                case "npc_madame_valerie":
                    return new NeuralVoiceCast("en-AU-NatashaNeural", -3, -8);
                case "npc_journalist_monroe":
                    return new NeuralVoiceCast("en-US-AriaNeural", +1, +6);
                case "npc_concierge_pierre":
                    return new NeuralVoiceCast("en-GB-OliverNeural", -3, -4);
                case "npc_chef_marcel":
                    return new NeuralVoiceCast("en-AU-WilliamMultilingualNeural", -5, +6);
                case "npc_engineer_otto":
                    return new NeuralVoiceCast("en-US-ChristopherNeural", -11, -8);
                case "npc_manager_adler":
                    return new NeuralVoiceCast("en-US-SteffanNeural", -7, -4);
                case "npc_lord_harrington":
                    return new NeuralVoiceCast("en-US-RogerNeural", -12, -11);
                case "npc_dr_sterling":
                    return new NeuralVoiceCast("en-US-EricNeural", -5, -5);
                case "npc_police_vance":
                    return new NeuralVoiceCast("en-US-AndrewMultilingualNeural", -8, -4);
                case "npc_police_miller":
                    return new NeuralVoiceCast("en-CA-LiamNeural", -1, +2);
                case "npc_police_hayes":
                    return new NeuralVoiceCast("en-IE-ConnorNeural", +4, +5);
                case "npc_assistant_arthur":
                    return new NeuralVoiceCast("en-NZ-MitchellNeural", -1, -2);
            }

            bool isFemale = role == NPCRole.Receptionist || role == NPCRole.HousekeepingMaid ||
                            role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
            return isFemale
                ? new NeuralVoiceCast("en-US-AvaMultilingualNeural", +4, -2)
                : new NeuralVoiceCast("en-GB-OliverNeural", -4, -3);
        }

        public static void Speak(string npcId, NPCRole role, string text, NPCProfile profile = null)
        {
            StopSpeaking();

            if (string.IsNullOrWhiteSpace(text)) return;

            EnsureLifecycleHooks();
            int token = ++_speechRequestToken;
            _activeSpeakerNpcId = npcId;

            bool isPersianSpeech = LocalizationManager.IsPersian || PersianTextShaper.ContainsRtl(text);
            if (isPersianSpeech && !PersianTextShaper.ContainsRtl(text))
            {
                text = LocalizationManager.TranslateText(text);
            }
            string key = ComputeVoiceClipKey(npcId, text);

            // TIER 0 (Default): Genuine human voice-actor (dubber) sound effects — no synthetic AI TTS!
            if (UseRealHumanVoiceSfx)
            {
                var realCast = GetRealHumanVoiceCast(npcId, role);
                string realPath = SelectRealHumanVoiceResourcePath(npcId, role, text);
                AudioClip realClip = LoadRealHumanClip(realPath);
                if (realClip != null)
                {
                    PlayUnityClip(realClip, npcId, realCast.PitchMultiplier, realCast.VolumeScale);
                }
                else
                {
                    _activeSpeakerNpcId = null;
                }
                return;
            }

            // TIER 1 (Legacy opt-in): Pre-generated neural voice AudioClip
            AudioClip clip = LoadPreGeneratedClip(key, isPersianSpeech);
            if (clip != null)
            {
                PlayUnityClip(clip, npcId);
                return;
            }

            // TIER 2: Runtime neural voice synthesis & persistent cache for dynamic lines
            // (e.g. procedural Police Briefings / Forensics / dynamic Clue names)
            if (Application.isPlaying)
            {
                var host = EnsureVoiceHost();
                if (host != null)
                {
                    host.ActiveDynamicRoutine = host.StartCoroutine(
                        SpeakDynamicNeuralOrFallbackRoutine(token, key, npcId, role, text, profile, isPersianSpeech));
                    return;
                }
            }

            // TIER 3: Immediate offline fallback (English only — never speak Persian with English Windows SAPI!)
            if (!isPersianSpeech)
            {
                SpeakWindowsFallback(npcId, role, text, profile);
            }
        }

        public static void StopSpeaking()
        {
            _speechRequestToken++;
            _activeSpeakerNpcId = null;

            if (_host != null)
            {
                if (_host.ActiveDynamicRoutine != null)
                {
                    _host.StopCoroutine(_host.ActiveDynamicRoutine);
                    _host.ActiveDynamicRoutine = null;
                }
                if (_host.Source != null && _host.Source.isPlaying)
                {
                    _host.Source.Stop();
                }
                _host.SmoothedAmplitude = 0f;
            }

            KillActiveProcess();
        }

        private static AudioClip LoadPreGeneratedClip(string key, bool preferPersian)
        {
            string cacheKey = (preferPersian ? "fa:" : "en:") + key;
            if (_clipCache.TryGetValue(cacheKey, out AudioClip cached))
            {
                return cached;
            }

            string folder = preferPersian ? "Audio/Voices_FA/" : "Audio/Voices/";
            AudioClip loaded = Resources.Load<AudioClip>(folder + key);
            if (loaded != null)
            {
                _clipCache[cacheKey] = loaded;
            }
            return loaded;
        }

        private static void PlayUnityClip(AudioClip clip, string npcId, float pitch = 1.0f, float volumeScale = 1.0f)
        {
            var host = EnsureVoiceHost();
            if (host == null || host.Source == null || clip == null) return;

            host.SyncMixerGroup();
            _activeSpeakerNpcId = npcId;
            host.Source.Stop();
            host.Source.clip = clip;
            host.Source.pitch = Mathf.Clamp(pitch, 0.85f, 1.15f);
            host.Source.volume = Mathf.Clamp01(_voiceVolume * volumeScale);
            host.Source.Play();
        }

        private static VoicePlayerHost EnsureVoiceHost()
        {
            if (_host != null) return _host;
            if (!Application.isPlaying) return null;

            var go = new GameObject("[NPC_VoicePlayer]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _host = go.AddComponent<VoicePlayerHost>();
            return _host;
        }

        private static void EnsureLifecycleHooks()
        {
            if (_hooksRegistered) return;
            _hooksRegistered = true;
            Application.quitting += StopSpeaking;
        }

        private static IEnumerator SpeakDynamicNeuralOrFallbackRoutine(
            int token, string key, string npcId, NPCRole role, string text, NPCProfile profile, bool isPersianSpeech)
        {
            // Check in-memory runtime cache first
            if (_runtimeDiskCache.TryGetValue(key, out AudioClip memClip) && memClip != null)
            {
                if (_host != null) _host.ActiveDynamicRoutine = null;
                if (token == _speechRequestToken) PlayUnityClip(memClip, npcId);
                yield break;
            }

            string cacheDir = Path.Combine(Application.persistentDataPath, isPersianSpeech ? "VoiceCache_FA" : "VoiceCache");
            string mp3Path = Path.Combine(cacheDir, key + ".mp3");

            bool fileReady = File.Exists(mp3Path) && new FileInfo(mp3Path).Length > 2000;

            if (!fileReady)
            {
                string pythonExe = FindPythonExecutable();
                if (!string.IsNullOrEmpty(pythonExe))
                {
                    try { Directory.CreateDirectory(cacheDir); } catch { }

                    var cast = GetNeuralVoiceCast(npcId, role, forcePersian: isPersianSpeech);
                    int pitchHz = cast.BasePitchHz;
                    int ratePct = cast.BaseRatePercent;

                    // Subtle line-level emotion prosody for dynamic lines
                    if (text.Contains("?!") || text.Contains("؟!")) { pitchHz += 3; ratePct += 5; }
                    else if (text.Contains("!")) { pitchHz += 1; ratePct += 3; }

                    string pitchStr = pitchHz >= 0 ? $"+{pitchHz}Hz" : $"{pitchHz}Hz";
                    string rateStr = ratePct >= 0 ? $"+{ratePct}%" : $"{ratePct}%";
                    string cleanSpeech = isPersianSpeech
                        ? NormalizePersianForTts(text)
                        : NormalizeText(text);

                    string tmpMp3Path = mp3Path + ".tmp";
                    Process synthProc = null;
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = pythonExe,
                            Arguments = "-c \"import asyncio, os, edge_tts; asyncio.run(edge_tts.Communicate(os.environ['TC_EDGE_TEXT'], os.environ['TC_EDGE_VOICE'], pitch=os.environ['TC_EDGE_PITCH'], rate=os.environ['TC_EDGE_RATE']).save(os.environ['TC_EDGE_OUT']))\"",
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            RedirectStandardOutput = false,
                            RedirectStandardError = false
                        };
                        psi.EnvironmentVariables["TC_EDGE_TEXT"] = cleanSpeech;
                        psi.EnvironmentVariables["TC_EDGE_VOICE"] = cast.VoiceName;
                        psi.EnvironmentVariables["TC_EDGE_PITCH"] = pitchStr;
                        psi.EnvironmentVariables["TC_EDGE_RATE"] = rateStr;
                        psi.EnvironmentVariables["TC_EDGE_OUT"] = tmpMp3Path;

                        synthProc = Process.Start(psi);
                        _activeSynthProcess = synthProc;
                    }
                    catch
                    {
                        synthProc = null;
                    }

                    if (synthProc != null)
                    {
                        float elapsed = 0f;
                        const float timeoutSeconds = 12.0f;
                        while (!synthProc.HasExited && elapsed < timeoutSeconds)
                        {
                            if (token != _speechRequestToken)
                            {
                                KillTrackedProcess(ref _activeSynthProcess);
                                TryDeleteFile(tmpMp3Path);
                                yield break;
                            }
                            elapsed += Time.unscaledDeltaTime;
                            yield return null;
                        }

                        if (_activeSynthProcess == synthProc)
                        {
                            KillTrackedProcess(ref _activeSynthProcess);
                        }
                        else
                        {
                            try { if (!synthProc.HasExited) synthProc.Kill(); synthProc.Dispose(); } catch { }
                        }

                        if (File.Exists(tmpMp3Path) && new FileInfo(tmpMp3Path).Length > 2000)
                        {
                            try
                            {
                                if (File.Exists(mp3Path)) File.Delete(mp3Path);
                                File.Move(tmpMp3Path, mp3Path);
                            }
                            catch { }
                        }
                        else
                        {
                            TryDeleteFile(tmpMp3Path);
                        }

                        fileReady = File.Exists(mp3Path) && new FileInfo(mp3Path).Length > 2000;
                    }
                }
            }

            if (token != _speechRequestToken)
            {
                yield break;
            }

            if (fileReady)
            {
                string fileUri = new Uri(mp3Path).AbsoluteUri;
                using (var req = UnityWebRequestMultimedia.GetAudioClip(fileUri, AudioType.MPEG))
                {
                    yield return req.SendWebRequest();

                    if (token != _speechRequestToken) yield break;

                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        AudioClip dynamicClip = DownloadHandlerAudioClip.GetContent(req);
                        if (dynamicClip != null)
                        {
                            dynamicClip.name = key;
                            StoreRuntimeDiskClip(key, dynamicClip);
                            if (_host != null) _host.ActiveDynamicRoutine = null;
                            PlayUnityClip(dynamicClip, npcId);
                            yield break;
                        }
                    }
                }
            }

            // Offline or synthesis timeout fallback (English only — never fall back to English SAPI in Persian mode!)
            if (_host != null) _host.ActiveDynamicRoutine = null;
            if (token == _speechRequestToken && !isPersianSpeech)
            {
                SpeakWindowsFallback(npcId, role, text, profile);
            }
        }

        private static string FindPythonExecutable()
        {
            if (_pythonSearched) return _cachedPythonPath;
            _pythonSearched = true;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var candidateList = new List<string>
            {
                @"C:\Python314\python.exe",
                @"C:\Python313\python.exe",
                @"C:\Python312\python.exe",
                @"C:\Python311\python.exe",
                @"C:\Python310\python.exe"
            };
            if (!string.IsNullOrEmpty(localAppData))
            {
                foreach (var ver in new[] { "Python314", "Python313", "Python312", "Python311", "Python310" })
                {
                    candidateList.Add(Path.Combine(localAppData, "Programs", "Python", ver, "python.exe"));
                }
            }
            candidateList.Add("python.exe");
            string[] candidates = candidateList.ToArray();

            foreach (string c in candidates)
            {
                if (Path.IsPathRooted(c))
                {
                    if (File.Exists(c))
                    {
                        _cachedPythonPath = c;
                        return _cachedPythonPath;
                    }
                }
                else
                {
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = "where.exe",
                            Arguments = c,
                            UseShellExecute = false,
                            CreateNoWindow = true,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true
                        };
                        using (var p = Process.Start(psi))
                        {
                            if (p != null && p.WaitForExit(300) && p.ExitCode == 0)
                            {
                                string line = p.StandardOutput.ReadLine();
                                if (!string.IsNullOrWhiteSpace(line) && File.Exists(line.Trim()))
                                {
                                    _cachedPythonPath = line.Trim();
                                    return _cachedPythonPath;
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
#endif
            return null;
        }

        private static void SpeakWindowsFallback(string npcId, NPCRole role, string text, NPCProfile profile)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                BuildLegacyVoiceProfile(npcId, role, profile, out string gender, out int pitchPercent, out int ratePercent, out string preferredVoiceHint);

                string ssmlBody = FormatExpressiveSsmlBody(text);
                string pitchStr = pitchPercent >= 0 ? $"+{pitchPercent}%" : $"{pitchPercent}%";
                string rateStr = ratePercent >= 0 ? $"+{ratePercent}%" : $"{ratePercent}%";

                string ssml =
                    $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'>" +
                    $"<prosody pitch='{pitchStr}' rate='{rateStr}'>{ssmlBody}</prosody>" +
                    $"</speak>";

                string psScript =
                    "Add-Type -AssemblyName System.Speech; " +
                    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                    "$s.Volume = 100; " +
                    "$voices = $s.GetInstalledVoices() | Where-Object { $_.Enabled }; " +
                    "$hint = $env:TC_TTS_HINT; " +
                    "$targetGender = $env:TC_TTS_GENDER; " +
                    "$chosen = $voices | Where-Object { $hint -and $_.VoiceInfo.Name -like ('*' + $hint + '*') } | Select-Object -First 1; " +
                    "if (-not $chosen) { $chosen = $voices | Where-Object { $_.VoiceInfo.Gender.ToString().ToLower() -eq $targetGender } | Select-Object -First 1 }; " +
                    "if ($chosen) { $s.SelectVoice($chosen.VoiceInfo.Name) }; " +
                    "$s.SpeakSsml($env:TC_TTS_SSML);";

                byte[] bytes = Encoding.Unicode.GetBytes(psScript);
                string encoded = Convert.ToBase64String(bytes);

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {encoded}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false
                };
                psi.EnvironmentVariables["TC_TTS_HINT"] = preferredVoiceHint ?? string.Empty;
                psi.EnvironmentVariables["TC_TTS_GENDER"] = gender ?? string.Empty;
                psi.EnvironmentVariables["TC_TTS_SSML"] = ssml;

                _activeProcess = Process.Start(psi);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[NPCTextToSpeechService] Fallback TTS unavailable: {ex.Message}");
            }
#endif
        }

        private static void KillActiveProcess()
        {
            KillTrackedProcess(ref _activeSynthProcess);
            KillTrackedProcess(ref _activeProcess);
        }

        private static void KillTrackedProcess(ref Process proc)
        {
            if (proc == null) return;
            try
            {
                if (!proc.HasExited)
                {
                    proc.Kill();
                }
                proc.Dispose();
            }
            catch { }
            finally
            {
                proc = null;
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static string FormatExpressiveSsmlBody(string rawText)
        {
            string sanitized = Regex.Replace(rawText, @"[\x00-\x08\x0B\x0C\x0E-\x1F]", " ");
            string escaped = SecurityElement.Escape(sanitized) ?? string.Empty;
            escaped = escaped.Replace("...", "<break time='380ms'/>");
            escaped = escaped.Replace("—", "<break time='240ms'/>");
            escaped = Regex.Replace(escaped, @"\.\s+", ". <break time='210ms'/>");
            escaped = Regex.Replace(escaped, @"\?\s+", "? <break time='240ms'/>");
            escaped = Regex.Replace(escaped, @"!\s+", "! <break time='220ms'/>");
            return escaped;
        }

        private static void BuildLegacyVoiceProfile(string npcId, NPCRole role, NPCProfile profile,
            out string gender, out int pitchPercent, out int ratePercent, out string preferredVoiceHint)
        {
            bool isFemale = role == NPCRole.Receptionist || role == NPCRole.HousekeepingMaid ||
                            role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
            gender = isFemale ? "female" : "male";
            preferredVoiceHint = isFemale ? "Hazel" : "George";

            var cast = GetNeuralVoiceCast(npcId, role);
            pitchPercent = Mathf.Clamp(cast.BasePitchHz * 2, -24, 24);
            ratePercent = Mathf.Clamp(cast.BaseRatePercent, -18, 22);

            if (profile != null && profile.Personality != null)
            {
                ratePercent = Mathf.Clamp(
                    ratePercent + Mathf.RoundToInt((profile.Personality.Irritability - 0.5f) * 8f),
                    -18, 22);
            }
        }
    }
}
