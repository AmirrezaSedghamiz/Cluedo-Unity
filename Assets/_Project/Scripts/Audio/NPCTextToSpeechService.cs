using System;
using System.Diagnostics;
using System.Security;
using System.Text.RegularExpressions;
using UnityEngine;
using TomorrowsCrime.Procedural.NPCs;

namespace TomorrowsCrime.Audio
{
    /// <summary>
    /// Personality-driven Windows SAPI Text-To-Speech service giving every NPC a distinct,
    /// expressive voice tuned to their identity, age, gender, and PersonalityProfile.
    /// Adds natural SSML pauses, pitch contours, and speaking-rate modulation,
    /// and automatically cancels any active speech when a new line begins or dialogue closes.
    /// </summary>
    public static class NPCTextToSpeechService
    {
        private static Process _activeProcess;

        public static bool IsSpeaking
        {
            get
            {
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

        public static void Speak(string npcId, NPCRole role, string text, NPCProfile profile = null)
        {
            StopSpeaking();

            if (string.IsNullOrWhiteSpace(text)) return;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                BuildVoiceProfile(npcId, role, profile, out string gender, out int pitchPercent, out int ratePercent, out string preferredVoiceHint);

                string ssmlBody = FormatExpressiveSsmlBody(text);
                string pitchStr = pitchPercent >= 0 ? $"+{pitchPercent}%" : $"{pitchPercent}%";
                string rateStr = ratePercent >= 0 ? $"+{ratePercent}%" : $"{ratePercent}%";

                string ssml =
                    $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'>" +
                    $"<prosody pitch='{pitchStr}' rate='{rateStr}'>{ssmlBody}</prosody>" +
                    $"</speak>";

                // Select best matching installed voice (preferring preferredVoiceHint / culture / gender)
                string psScript =
                    "Add-Type -AssemblyName System.Speech; " +
                    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                    "$s.Volume = 100; " +
                    "$voices = $s.GetInstalledVoices() | Where-Object { $_.Enabled }; " +
                    $"$hint = '{preferredVoiceHint}'; " +
                    $"$targetGender = '{gender}'; " +
                    "$chosen = $voices | Where-Object { $hint -ne '' -and $_.VoiceInfo.Name -like \"*$hint*\" } | Select-Object -First 1; " +
                    "if (-not $chosen) { $chosen = $voices | Where-Object { $_.VoiceInfo.Gender.ToString().ToLower() -eq $targetGender } | Select-Object -First 1 }; " +
                    "if ($chosen) { $s.SelectVoice($chosen.VoiceInfo.Name) }; " +
                    $"$ssml = @\"\n{ssml}\n\"@; " +
                    "$s.SpeakSsml($ssml);";

                byte[] bytes = System.Text.Encoding.Unicode.GetBytes(psScript);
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

                _activeProcess = Process.Start(psi);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[NPCTextToSpeechService] TTS unavailable: {ex.Message}");
            }
#endif
        }

        private static string FormatExpressiveSsmlBody(string rawText)
        {
            string escaped = SecurityElement.Escape(rawText);
            // Insert natural dramatic pauses for ellipses, em-dashes, and sentence endings
            escaped = escaped.Replace("...", "<break time='380ms'/>");
            escaped = escaped.Replace("—", "<break time='240ms'/>");
            escaped = Regex.Replace(escaped, @"\.\s+", ". <break time='210ms'/>");
            escaped = Regex.Replace(escaped, @"\?\s+", "? <break time='240ms'/>");
            escaped = Regex.Replace(escaped, @"!\s+", "! <break time='220ms'/>");
            return escaped;
        }

        public static void StopSpeaking()
        {
            if (_activeProcess == null) return;
            try
            {
                if (!_activeProcess.HasExited)
                {
                    _activeProcess.Kill();
                }
                _activeProcess.Dispose();
            }
            catch
            {
                // Ignore already-exited process errors
            }
            finally
            {
                _activeProcess = null;
            }
        }

        private static void BuildVoiceProfile(string npcId, NPCRole role, NPCProfile profile,
            out string gender, out int pitchPercent, out int ratePercent, out string preferredVoiceHint)
        {
            bool isFemale = role == NPCRole.Receptionist || role == NPCRole.HousekeepingMaid ||
                            role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
            gender = isFemale ? "female" : "male";
            preferredVoiceHint = isFemale ? "Hazel" : "George"; // Prefer British voices if installed, else falls back cleanly by gender

            // Base character archetype tuning
            switch (npcId)
            {
                case "npc_concierge_pierre":
                    pitchPercent = -4; ratePercent = -2; break;
                case "npc_receptionist_celeste":
                    pitchPercent = 10; ratePercent = 4; break;
                case "npc_chef_marcel":
                    pitchPercent = -14; ratePercent = 10; break;
                case "npc_maid_clara":
                    pitchPercent = 16; ratePercent = -4; break;
                case "npc_engineer_otto":
                    pitchPercent = -20; ratePercent = -8; break;
                case "npc_manager_adler":
                    pitchPercent = -10; ratePercent = -6; break;
                case "npc_lord_harrington":
                    pitchPercent = -14; ratePercent = -10; break;
                case "npc_madame_valerie":
                    pitchPercent = 4; ratePercent = -6; break;
                case "npc_dr_sterling":
                    pitchPercent = 0; ratePercent = -4; break;
                case "npc_journalist_monroe":
                    pitchPercent = 8; ratePercent = 14; break;
                case "npc_police_vance":
                    pitchPercent = -14; ratePercent = -5; break;
                case "npc_police_miller":
                    pitchPercent = 3; ratePercent = 6; break;
                case "npc_police_hayes":
                    pitchPercent = 10; ratePercent = 8; break;
                default:
                    pitchPercent = isFemale ? 6 : -6;
                    ratePercent = 0;
                    break;
            }

            // Dynamic modulation from the NPC's actual Age and PersonalityProfile
            if (profile != null)
            {
                // Older characters sound deeper and slightly more measured; younger sound brighter
                if (profile.Age >= 55) pitchPercent -= 3;
                else if (profile.Age <= 28) pitchPercent += 3;

                if (profile.Personality != null)
                {
                    // Irritable NPCs speak faster; cautious/guarded NPCs speak more deliberately
                    ratePercent += Mathf.RoundToInt((profile.Personality.Irritability - 0.5f) * 14f);
                    ratePercent -= Mathf.RoundToInt((profile.Personality.Caution - 0.5f) * 10f);

                    // Sociable NPCs have slightly warmer/livelier pitch
                    pitchPercent += Mathf.RoundToInt((profile.Personality.Sociability - 0.5f) * 4f);
                }
            }

            pitchPercent = Mathf.Clamp(pitchPercent, -24, 24);
            ratePercent = Mathf.Clamp(ratePercent, -18, 22);
        }
    }
}
