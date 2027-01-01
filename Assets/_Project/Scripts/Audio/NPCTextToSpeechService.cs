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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            KillActiveProcess();
            _clipCache.Clear();
            ClearRuntimeDiskCache();
            _host = null;
            _activeSpeakerNpcId = null;
            _speechRequestToken = 0;
            _cachedPythonPath = null;
            _pythonSearched = false;
            _hooksRegistered = false;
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

            // TIER 1: Instant zero-latency playback of full dubbed voice-actor dialogue AudioClip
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

        private static void PlayUnityClip(AudioClip clip, string npcId)
        {
            var host = EnsureVoiceHost();
            if (host == null || host.Source == null || clip == null) return;

            host.SyncMixerGroup();
            _activeSpeakerNpcId = npcId;
            host.Source.Stop();
            host.Source.clip = clip;
            host.Source.pitch = 1.0f;
            host.Source.volume = _voiceVolume;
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
