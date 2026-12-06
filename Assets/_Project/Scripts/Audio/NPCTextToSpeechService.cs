using System;
using System.Diagnostics;
using System.Security;
using UnityEngine;
using TomorrowsCrime.Procedural.NPCs;

namespace TomorrowsCrime.Audio
{
    /// <summary>
    /// Lightweight Windows SAPI Text-To-Speech service giving every NPC a distinct
    /// custom voice (gender, pitch, speaking rate) without requiring external audio files.
    /// Automatically cancels any active speech when a new line begins or dialogue closes.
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

        public static void Speak(string npcId, NPCRole role, string text)
        {
            StopSpeaking();

            if (string.IsNullOrWhiteSpace(text)) return;

            // Only run OS speech synthesizer on Windows standalone/editor
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                GetVoiceProfile(npcId, role, out string gender, out string pitch, out int rate);

                string escapedText = SecurityElement.Escape(text);
                string ssml =
                    $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'>" +
                    $"<voice gender='{gender}'>" +
                    $"<prosody pitch='{pitch}' rate='{rate}'>{escapedText}</prosody>" +
                    $"</voice></speak>";

                // Base64 encode the PowerShell script so quotes/newlines in dialogue never break CLI parsing
                string psScript =
                    "Add-Type -AssemblyName System.Speech; " +
                    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                    "$s.Volume = 100; " +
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

        private static void GetVoiceProfile(string npcId, NPCRole role, out string gender, out string pitch, out int rate)
        {
            switch (npcId)
            {
                case "npc_concierge_pierre":
                    gender = "male"; pitch = "-5%"; rate = 0; return;
                case "npc_receptionist_celeste":
                    gender = "female"; pitch = "+12%"; rate = 1; return;
                case "npc_chef_marcel":
                    gender = "male"; pitch = "-14%"; rate = 1; return;
                case "npc_maid_clara":
                    gender = "female"; pitch = "+18%"; rate = 0; return;
                case "npc_engineer_otto":
                    gender = "male"; pitch = "-20%"; rate = -1; return;
                case "npc_manager_adler":
                    gender = "male"; pitch = "-8%"; rate = -1; return;
                case "npc_lord_harrington":
                    gender = "male"; pitch = "-12%"; rate = -2; return;
                case "npc_madame_valerie":
                    gender = "female"; pitch = "+6%"; rate = -1; return;
                case "npc_dr_sterling":
                    gender = "male"; pitch = "+2%"; rate = 0; return;
                case "npc_journalist_monroe":
                    gender = "female"; pitch = "+8%"; rate = 2; return;
                case "npc_police_vance":
                    gender = "male"; pitch = "-15%"; rate = 0; return;
                case "npc_police_miller":
                    gender = "male"; pitch = "+4%"; rate = 1; return;
                case "npc_police_hayes":
                    gender = "male"; pitch = "+10%"; rate = 1; return;
                default:
                    bool isFem = role == NPCRole.Receptionist || role == NPCRole.HousekeepingMaid ||
                                 role == NPCRole.SocietyLady || role == NPCRole.JournalistGuest;
                    gender = isFem ? "female" : "male";
                    pitch = isFem ? "+8%" : "-6%";
                    rate = 0;
                    return;
            }
        }
    }
}
