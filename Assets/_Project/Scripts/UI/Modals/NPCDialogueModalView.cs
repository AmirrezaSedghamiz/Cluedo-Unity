using System;
using System.Collections.Generic;
using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Core;
using TomorrowsCrime.Investigation;
using TomorrowsCrime.Localization;
using TomorrowsCrime.NPC;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Notebook;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.UI.Modals
{
    /// <summary>
    /// Interactive Cluedo-style theatrical interrogation modal for questioning suspects and witnesses.
    /// Features:
    /// - Character identity header with wax seal badge, role designation, and demeanor.
    /// - Dynamic conversational responses reflecting NPC schedule, personality, and current loop time.
    /// - Actionable inquiry choices (Alibi, Background, Witness observation, Evidence confrontation).
    /// - Automatic recording of witness testimonies into the persistent Case Dossier / Notebook.
    /// - Direct link to formulate an Accusation against the suspect.
    /// </summary>
    public class NPCDialogueModalView : MonoBehaviour
    {
        private NPCController _activeNpc;
        private string _currentDialogueText = "";
        private string _currentTopicTitle = "GREETING";
        private string _lastSpokenLine = "";
        private Vector2 _scrollPos = Vector2.zero;
        private bool _isConfrontingEvidence = false;
        private Camera _dialogueCamera;
        private Light _dialogueKeyLight;
        private float _cinematicTimer = 0f;
        private GUIStyle _topNameStyle;
        private GUIStyle _subTextStyle;
        private readonly Dictionary<string, Texture2D> _portraitCache = new();

        private Texture2D GetPortraitTexture(NPCController npc)
        {
            if (npc == null) return null;
            return UITheme.LoadCharacterPortrait(npc.CharacterId);
        }

        private void Update()
        {
            var uiMgr = UIManager.Instance;
            bool isActive = uiMgr != null && uiMgr.CurrentState == UIState.NPCDialogueModal && uiMgr.CurrentInteractingNpc != null;

            if (!isActive)
            {
                CleanupDialogueCinematic();
                return;
            }

            if (_activeNpc != uiMgr.CurrentInteractingNpc)
            {
                _activeNpc = uiMgr.CurrentInteractingNpc;
                _currentDialogueText = "";
                _currentTopicTitle = "GREETING";
                _lastSpokenLine = "";
                _isConfrontingEvidence = false;
                _cinematicTimer = 0f;
                SetupDialogueCamera();
                SpeakCurrentLine(GetDefaultGreeting());
            }

            _cinematicTimer += Time.unscaledDeltaTime;
            UpdateDialogueCamera();
        }

        private void SetupDialogueCamera()
        {
            CleanupDialogueCameraOnly();
            if (_activeNpc == null) return;

            var camGo = new GameObject("Dialogue_CinematicCamera");
            _dialogueCamera = camGo.AddComponent<Camera>();
            _dialogueCamera.depth = 45f;
            _dialogueCamera.fieldOfView = 46f;
            _dialogueCamera.nearClipPlane = 0.08f;
            TomorrowsCrime.World.AtmosphericVFX.EnsureCameraPostProcessing(_dialogueCamera);

            // Soft warm portrait key/fill light (no shadow map cost -> keeps 100% shadow budget safe!)
            // Gives expressive facial depth, eye catchlights, and clear lip-sync even in dark hotel rooms.
            var lightGo = new GameObject("Dialogue_PortraitKeyLight");
            lightGo.transform.SetParent(camGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0.42f, 0.34f, 0.12f);
            _dialogueKeyLight = lightGo.AddComponent<Light>();
            _dialogueKeyLight.type = LightType.Point;
            _dialogueKeyLight.color = new Color(1.0f, 0.93f, 0.84f);
            _dialogueKeyLight.intensity = 2.6f;
            _dialogueKeyLight.range = 4.6f;
            _dialogueKeyLight.shadows = LightShadows.None;

            // Hide player viewmodel arms during cinematic conversation
            var player = FindAnyObjectByType<TomorrowsCrime.Player.PlayerController>();
            if (player != null)
            {
                var vm = player.GetComponent<TomorrowsCrime.Player.PlayerViewmodelAnimator>();
                if (vm != null)
                {
                    foreach (var r in vm.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                }
            }

            UpdateDialogueCamera();
        }

        private void UpdateDialogueCamera()
        {
            if (_dialogueCamera == null || _activeNpc == null) return;

            Transform npcT = _activeNpc.transform;
            Vector3 lookTarget = npcT.position + Vector3.up * 1.56f;
            float subtleDrift = Mathf.Sin(_cinematicTimer * 0.40f) * 0.05f;
            float idealDist = 1.85f + subtleDrift;

            // Try 4 clean medium-portrait camera directions, ignoring triggers & ALL NPC colliders
            // so a nearby bystander officer never forces an extreme nose zoom!
            Vector3[] candidates =
            {
                (npcT.forward * idealDist + npcT.right * 0.24f),
                (npcT.forward * idealDist - npcT.right * 0.24f),
                (npcT.forward * idealDist),
                (Camera.main != null
                    ? (Camera.main.transform.position - npcT.position)
                    : npcT.forward)
            };
            candidates[3].y = 0f;
            if (candidates[3].sqrMagnitude < 0.01f) candidates[3] = npcT.forward;
            candidates[3] = candidates[3].normalized * idealDist;

            Vector3 chosenPos = lookTarget + candidates[0] + Vector3.up * 0.06f;
            float bestClearDist = 0f;
            bool foundClean = false;

            foreach (var offset in candidates)
            {
                Vector3 candidatePos = npcT.position + offset + Vector3.up * 1.62f;
                Vector3 dir = candidatePos - lookTarget;
                float dist = dir.magnitude;
                if (dist < 0.05f) continue;

                float hitDist = dist;
                var hits = Physics.RaycastAll(lookTarget, dir.normalized, dist, ~0, QueryTriggerInteraction.Ignore);
                foreach (var h in hits)
                {
                    if (h.collider == null) continue;
                    if (h.collider.transform.IsChildOf(npcT)) continue;
                    if (h.collider.GetComponentInParent<NPCController>() != null) continue;
                    if (h.collider.CompareTag("Player")) continue;
                    if (h.distance < hitDist) hitDist = h.distance;
                }

                float clearDist = Mathf.Max(0f, hitDist - 0.24f);
                if (clearDist >= 1.30f)
                {
                    chosenPos = lookTarget + dir.normalized * clearDist;
                    foundClean = true;
                    break;
                }
                if (clearDist > bestClearDist)
                {
                    bestClearDist = clearDist;
                    chosenPos = lookTarget + dir.normalized * Mathf.Max(1.15f, clearDist);
                }
            }

            if (!foundClean && (chosenPos - lookTarget).magnitude < 1.15f)
            {
                Vector3 backDir = (chosenPos - lookTarget).sqrMagnitude > 0.001f ? (chosenPos - lookTarget).normalized : npcT.forward;
                chosenPos = lookTarget + backDir * 1.15f + Vector3.up * 0.08f;
            }

            _dialogueCamera.transform.position = chosenPos;
            _dialogueCamera.transform.LookAt(lookTarget);
        }

        private void CleanupDialogueCameraOnly()
        {
            if (_dialogueCamera != null)
            {
                Destroy(_dialogueCamera.gameObject);
                _dialogueCamera = null;
                _dialogueKeyLight = null;
            }
        }

        private void CleanupDialogueCinematic()
        {
            if (_dialogueCamera != null || _activeNpc != null)
            {
                CleanupDialogueCameraOnly();
                NPCTextToSpeechService.StopSpeaking();
                if (_activeNpc != null)
                {
                    var prevAnim = _activeNpc.GetComponent<NPCProceduralAnimator>();
                    prevAnim?.StopDialogueExpression();
                }
                _activeNpc = null;
                _lastSpokenLine = "";

                var player = FindAnyObjectByType<TomorrowsCrime.Player.PlayerController>();
                if (player != null)
                {
                    var vm = player.GetComponent<TomorrowsCrime.Player.PlayerViewmodelAnimator>();
                    if (vm != null)
                    {
                        foreach (var r in vm.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                    }
                }
            }
        }

        private void SpeakCurrentLine(string line)
        {
            if (string.IsNullOrEmpty(line) || _activeNpc == null) return;
            string spokenText = LocalizationManager.IsPersian ? LocalizationManager.TranslateText(line) : line;
            string langStampedKey = (LocalizationManager.IsPersian ? "fa:" : "en:") + spokenText;
            if (langStampedKey == _lastSpokenLine) return;
            _lastSpokenLine = langStampedKey;
            var role = _activeNpc.Profile != null ? _activeNpc.Profile.Role : TomorrowsCrime.Procedural.NPCs.NPCRole.Concierge;
            NPCTextToSpeechService.Speak(_activeNpc.CharacterId, role, spokenText, _activeNpc.Profile);

            // Drive expressive facial BlendShapes + text-synchronized multi-viseme lip-sync (English & Persian!)
            var anim = _activeNpc.GetComponent<NPCProceduralAnimator>();
            if (anim != null)
            {
                var emotion = InferDialogueEmotion(line, _currentTopicTitle, _activeNpc);
                float intensity = emotion == NPCEmotion.WarmSmile ? 0.80f : 0.92f;
                anim.NotifySpokenLine(spokenText, emotion, intensity);
            }
        }

        private static NPCEmotion InferDialogueEmotion(string rawLine, string topicTitle, NPCController npc)
        {
            string lower = (rawLine ?? string.Empty).ToLowerInvariant();
            string topic = (topicTitle ?? string.Empty).ToUpperInvariant();
            bool isCulprit = npc != null && npc.Profile != null && npc.Profile.IsCulprit;
            if (!isCulprit && npc != null && CaseAccusationService.Instance != null && CaseAccusationService.Instance.CurrentGroundTruth != null)
            {
                isCulprit = CaseAccusationService.Instance.CurrentGroundTruth.CulpritId == npc.CharacterId;
            }

            if (topic.Contains("CONFRONTATION"))
            {
                if (lower.Contains("duel") || lower.Contains("skin them") || lower.Contains("no legal authorization") || lower.Contains("sovereign right") || lower.Contains("do not wave") || lower.Contains("baseless")
                    || lower.Contains("دوئل") || lower.Contains("مجوز") || lower.Contains("بی‌اساس"))
                    return NPCEmotion.Angry;
                if (lower.Contains("bingo") || lower.Contains("smoking gun") || lower.Contains("بینگو"))
                    return NPCEmotion.Happy;
                if (lower.Contains("horrifying") || lower.Contains("saints preserve") || lower.Contains("heavens") || lower.Contains("mon dieu") || lower.Contains("?!")
                    || lower.Contains("وحشتناک") || lower.Contains("خدای من") || lower.Contains("مون دیو") || lower.Contains("؟!"))
                    return isCulprit ? NPCEmotion.Nervous : NPCEmotion.Surprised;
                if (lower.Contains("demanding") || lower.Contains("threatened") || lower.Contains("ruin")
                    || lower.Contains("تهدید") || lower.Contains("آبرو"))
                    return NPCEmotion.Sad;
                return isCulprit ? NPCEmotion.Nervous : NPCEmotion.Surprised;
            }

            if (topic.Contains("ALIBI"))
            {
                if (isCulprit)
                {
                    if (lower.Contains("lying") || lower.Contains("not a murderer") || lower.Contains("no need")
                        || lower.Contains("دروغ") || lower.Contains("قاتل"))
                        return NPCEmotion.Angry;
                    return NPCEmotion.Nervous;
                }
                if (lower.Contains("believe me") || lower.Contains("nervous") || lower.Contains("باور کنید"))
                    return NPCEmotion.Nervous;
                return NPCEmotion.WarmSmile;
            }

            if (lower.Contains("sacré bleu") || lower.Contains("hmph") || lower.Contains("foul temper") || lower.Contains("deafening") || lower.Contains("budget") || lower.Contains("complaining")
                || lower.Contains("ساکره") || lower.Contains("همف") || lower.Contains("عصبانی") || lower.Contains("شکایت"))
                return NPCEmotion.Angry;
            if (lower.Contains("terrible") || lower.Contains("tragedy") || lower.Contains("trembling") || lower.Contains("pale") || lower.Contains("excuse the mess")
                || lower.Contains("هولناک") || lower.Contains("فاجعه") || lower.Contains("می‌لرزید") || lower.Contains("ببخشید"))
                return NPCEmotion.Sad;
            if (lower.Contains("keep this between us") || lower.Contains("walls have ears") || lower.Contains("sweating") || lower.Contains("whispered") || lower.Contains("snooping") || lower.Contains("lurking") || lower.Contains("cyanide")
                || lower.Contains("بین خودمان") || lower.Contains("گوش دارند") || lower.Contains("پچ‌پچ") || lower.Contains("مشکوک") || lower.Contains("سیانور"))
                return NPCEmotion.Suspicious;
            if (lower.Contains("o-oh") || lower.Contains("please believe") || lower.Contains("اوه..."))
                return NPCEmotion.Nervous;
            if (lower.Contains("darling") || lower.Contains("bonsoir") || lower.Contains("glad you made it") || lower.Contains("good evening") || lower.Contains("chief") || lower.Contains("right behind you") || lower.Contains("glamorous")
                || lower.Contains("عزیزم") || lower.Contains("بونسوار") || lower.Contains("خوشحالم") || lower.Contains("عصر بخیر") || lower.Contains("رئیس"))
                return NPCEmotion.WarmSmile;
            if (lower.Contains("bingo") || lower.Contains("excitement") || lower.Contains("deal?") || lower.Contains("قبوله؟") || lower.Contains("هیجان"))
                return NPCEmotion.Happy;

            return NPCEmotion.WarmSmile;
        }

        private void OnDisable()
        {
            CleanupDialogueCinematic();
        }

        private void OnGUI()
        {
            var uiMgr = UIManager.Instance;
            if (uiMgr == null || uiMgr.CurrentState != UIState.NPCDialogueModal) return;

            _activeNpc = uiMgr.CurrentInteractingNpc;
            if (_activeNpc == null)
            {
                uiMgr.CloseModal();
                return;
            }

            // Witcher-style Cinema Letterbox Bars (leaves 3D character fully visible!)
            float barH = 54f;
            UITheme.DrawSolidRect(new Rect(0, 0, Screen.width, barH), new Color(0.02f, 0.03f, 0.05f, 0.96f));
            UITheme.DrawSolidRect(new Rect(0, Screen.height - barH, Screen.width, barH), new Color(0.02f, 0.03f, 0.05f, 0.96f));
            UITheme.DrawSolidRect(new Rect(0, barH - 1f, Screen.width, 1f), new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f));
            UITheme.DrawSolidRect(new Rect(0, Screen.height - barH, Screen.width, 1f), new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.45f));

            // Top Cinema Bar: Speaker Name & Role on Left, Actions on Right
            bool isOfficer = _activeNpc.Profile != null &&
                             _activeNpc.Profile.Role == TomorrowsCrime.Procedural.NPCs.NPCRole.PoliceOfficer;
            bool isAssistant = _activeNpc.Profile != null &&
                               _activeNpc.Profile.Role == TomorrowsCrime.Procedural.NPCs.NPCRole.DetectiveAssistant;
            bool isFa = LocalizationManager.IsPersian;
            string roleTag = isAssistant
                ? LocalizationManager.Pick("DETECTIVE PARTNER • SCOTLAND YARD AIDE", "دستیار کارآگاه • مأمور اسکاتلند یارد")
                : (isOfficer
                    ? LocalizationManager.Pick("METROPOLITAN POLICE", "پلیس متروپولیتن")
                    : (isFa ? LocalizationManager.TranslateRole(_activeNpc.CharacterRole) : _activeNpc.CharacterRole.ToUpper()));
            string displaySpeaker = isFa
                ? LocalizationManager.TranslateProperName(_activeNpc.CharacterDisplayName)
                : _activeNpc.CharacterDisplayName.ToUpper();
            _topNameStyle ??= new GUIStyle(UITheme.HeaderStyle)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = UITheme.BrassHighlight }
            };
            UITheme.EnsureFont(_topNameStyle);
            _topNameStyle.alignment = TextAnchor.MiddleLeft;
            float nameMaxW = Mathf.Clamp(Screen.width - 350f, 180f, 560f);
            GUI.Label(new Rect(24f, 12f, nameMaxW, 30f),
                UITheme.Shape($"{displaySpeaker}  <size=11><color=#A6AEB8>• {roleTag}</color></size>"), _topNameStyle);

            if (isAssistant)
            {
                if (GUI.Button(new Rect(Screen.width - 310f, 11f, 145f, 32f), UITheme.T("Field Manual", "راهنمای میدانی"), UITheme.ButtonStyle))
                {
                    _currentTopicTitle = "INVESTIGATION FIELD MANUAL";
                    _isConfrontingEvidence = false;
                    AudioManager.Instance?.PlayPaperRustle();
                    _currentDialogueText = CaseGuidanceService.GetFieldManualTip();
                }
            }
            else if (GUI.Button(new Rect(Screen.width - 310f, 11f, 145f, 32f), UITheme.T("Make Accusation", "ثبت اتهام"), UITheme.ButtonStyle))
            {
                string suspectName = _activeNpc != null ? _activeNpc.CharacterDisplayName : string.Empty;
                CleanupDialogueCinematic();
                TriggerAccusationScreen(suspectName);
                return;
            }
            if (GUI.Button(new Rect(Screen.width - 155f, 11f, 135f, 32f), UITheme.T("Step Away [Esc]", "پایان گفت‌وگو [Esc]"), UITheme.PrimaryButtonStyle))
            {
                CleanupDialogueCinematic();
                UIManager.Instance.CloseModal();
                return;
            }

            // Spoken Line Subtitle Bar (Bottom Center-Left, clear of choices)
            string quote = string.IsNullOrEmpty(_currentDialogueText) ? GetDefaultGreeting() : _currentDialogueText;
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                SpeakCurrentLine(quote);
            }

            // Compact safe layout so dialogue choices & subtitle text never clip or collide on short Game views
            float choiceW = Mathf.Min(360f, Screen.width * 0.34f);
            float subW = Screen.width - choiceW - 60f;
            float maxMiddleH = Mathf.Max(140f, Screen.height - barH * 2f - 24f);
            float subH = Mathf.Clamp(118f, 92f, maxMiddleH * 0.62f);
            float subX = 24f;
            float subY = Screen.height - barH - subH - 12f;

            // Optional Art Deco Character Portrait Card above/beside subtitle bar
            Texture2D portraitTex = GetPortraitTexture(_activeNpc);
            float textStartX = subX;
            float textTotalW = subW;
            if (portraitTex != null)
            {
                float pH = Mathf.Min(168f, maxMiddleH);
                float pW = pH * 0.76f;
                Rect portraitFrame = new Rect(subX, subY + subH - pH, pW, pH);
                UITheme.DrawShadow(portraitFrame, 4f, 0.55f);
                UITheme.DrawSolidRect(portraitFrame, UITheme.ObsidianSurface);
                GUI.DrawTexture(new Rect(portraitFrame.x + 4f, portraitFrame.y + 4f, pW - 8f, pH - 8f), portraitTex, ScaleMode.ScaleAndCrop);
                UITheme.DrawOrnateFrame(portraitFrame, UITheme.PolishedBrass, UITheme.BrassHighlight, 2f);

                textStartX = subX + pW + 12f;
                textTotalW = Mathf.Max(180f, subW - pW - 12f);
            }

            Rect subRect = new Rect(textStartX, subY, textTotalW, subH);
            UITheme.DrawShadow(subRect, 4f, 0.55f);
            UITheme.DrawSolidRect(subRect, new Color(0.03f, 0.04f, 0.07f, 0.93f));
            UITheme.DrawBorder(subRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.55f), 1.25f);
            UITheme.DrawSolidRect(new Rect(textStartX, subY, 4.5f, subH), UITheme.PolishedBrass);

            // Live subtle golden voice-level equalizer bars when character is speaking
            if (NPCTextToSpeechService.IsSpeaking)
            {
                float amp = NPCTextToSpeechService.CurrentSpeechAmplitude;
                float eqX = subRect.xMax - 46f;
                float eqBaseY = subRect.y + 22f;
                for (int b = 0; b < 5; b++)
                {
                    float wave = 0.25f + 0.75f * Mathf.Clamp01(amp * 1.4f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * (8f + b * 2.1f) + b)) * 0.45f);
                    float bh = Mathf.Lerp(3f, 14f, wave);
                    UITheme.DrawSolidRect(new Rect(eqX + b * 6f, eqBaseY - bh, 4f, bh), UITheme.BrassHighlight);
                }
            }

            GUILayout.BeginArea(new Rect(textStartX + 14f, subY + 8f, textTotalW - 24f, subH - 14f));
            _subTextStyle ??= new GUIStyle(UITheme.BodyStyle)
            {
                wordWrap = true,
                richText = true,
                normal = { textColor = UITheme.TextIvory }
            };
            UITheme.EnsureFont(_subTextStyle);
            _subTextStyle.wordWrap = !isFa;
            _subTextStyle.alignment = isFa ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            _subTextStyle.fontSize = Screen.height < 420f ? 11 : 13;
            string speakingTag = NPCTextToSpeechService.IsSpeaking
                ? (isFa ? " <color=#E5A93C>[در حال صحبت]</color>" : " <color=#E5A93C>[Speaking]</color>")
                : "";
            string localizedQuote = isFa ? LocalizationManager.TranslateText(quote) : quote;
            string cleanQuote = UITheme.FormatReadableText(localizedQuote);
            int wrapCols = Mathf.Clamp(Mathf.FloorToInt((textTotalW - 36f) / 9.0f), 28, 78);
            string speakerLine = isFa
                ? UITheme.Shape($"<color=#F5D973><b>{LocalizationManager.TranslateProperName(_activeNpc.CharacterDisplayName)}:</b></color>{speakingTag}")
                : $"<color=#F5D973><b>{_activeNpc.CharacterDisplayName}:</b></color>{speakingTag}";
            string quoteBody = isFa
                ? UITheme.Shape($"«{cleanQuote}»", wrapCols)
                : $"\"{cleanQuote}\"";
            GUILayout.Label($"{speakerLine}\n{quoteBody}", _subTextStyle);
            GUILayout.EndArea();

            // Witcher-style Compact Dialogue Choices Docked on Bottom-Right (clamped clear of top bar!)
            float choiceH = Mathf.Min(232f, maxMiddleH);
            float choiceX = Screen.width - choiceW - 20f;
            float choiceY = Screen.height - barH - choiceH - 12f;
            Rect choiceRect = new Rect(choiceX, choiceY, choiceW, choiceH);

            UITheme.DrawShadow(choiceRect, 4f, 0.55f);
            UITheme.DrawSolidRect(choiceRect, new Color(UITheme.ObsidianSurface.r, UITheme.ObsidianSurface.g, UITheme.ObsidianSurface.b, 0.95f));
            UITheme.DrawOrnateFrame(choiceRect, new Color(UITheme.PolishedBrass.r, UITheme.PolishedBrass.g, UITheme.PolishedBrass.b, 0.70f), UITheme.BrassDark, 1.25f);

            GUILayout.BeginArea(new Rect(choiceX + 12f, choiceY + 10f, choiceW - 24f, choiceH - 20f));
            if (_isConfrontingEvidence)
            {
                DrawEvidenceConfrontationMenu();
            }
            else
            {
                DrawInquiryOptions();
            }
            GUILayout.EndArea();
        }

        private string GetDefaultGreeting()
        {
            string id = _activeNpc != null ? _activeNpc.CharacterId : "npc_concierge";
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Concierge Pierre";
            var role = _activeNpc != null && _activeNpc.Profile != null ? _activeNpc.Profile.Role : TomorrowsCrime.Procedural.NPCs.NPCRole.Concierge;

            return GetCharacterGreeting(id, name, role);
        }

        private static string GetCharacterGreeting(string id, string name, TomorrowsCrime.Procedural.NPCs.NPCRole role)
        {
            switch (id)
            {
                case "npc_concierge_pierre":
                    return "Ah, Detective. Good evening. I trust Meridian House meets your standards. The front desk remains entirely at your service, though I assure you protocol has been strictly maintained.";
                case "npc_receptionist_celeste":
                    return "Bonsoir, Detective! Please keep your voice down—the walls have ears tonight. What can I check in the registration ledger for you?";
                case "npc_chef_marcel":
                    return "Sacré bleu, Detective! Unless you are here to compliment my midnight consommé, make it fast! I have prep work for tomorrow and my kitchen is not a police precinct!";
                case "npc_maid_clara":
                    return "O-oh! Good evening, Detective... Please excuse the mess, I was just finishing turn-down service. Has... has something terrible happened in the hotel?";
                case "npc_engineer_otto":
                    return "Guten Abend. If you're here to complain about hot water on the upper floors, go speak to the manager. Otherwise, speak up—these boilers are deafening.";
                case "npc_manager_adler":
                    return "Ah, Detective. I trust you are conducting your inquiries with utmost discretion? Meridian House caters to an elite clientele and we cannot afford sensationalized scandal.";
                case "npc_lord_harrington":
                    return "Hmph. Who gave you permission to interrupt me, officer? If this is about the commotion in the east corridor, your staff has already failed my expectations.";
                case "npc_madame_valerie":
                    return "Oh, darling! You have the intense look of an inquisitor. Tell me, is this dreary hotel finally producing some excitement, or are you just admiring my pearls?";
                case "npc_dr_sterling":
                    return "Good evening, Inspector. If someone requires immediate resuscitation or medical attention, take me to them at once. Otherwise, I am attempting to finish my toxicology papers.";
                case "npc_journalist_monroe":
                    return "Well, well. If it isn't the law. Look, Detective, you give me the scoop on what's going down, and I'll give you the real dirt on this gilded snake pit. Deal?";
                case "npc_police_vance":
                    return "Detective, glad you made it. We've cordoned off the body and kept the hotel staff inside the building. Ask me for the crime briefing, forensics, or suspect leads.";
                case "npc_police_miller":
                    return "Detective! I've been dusting the perimeter and cataloging trace residue around the victim. I have the forensic weapon profile ready whenever you want to hear it.";
                case "npc_police_hayes":
                    return "Evening, Detective. I secured the doorway and interviewed the nearest witnesses on the floor. Ask me about room access, the key trail, or suspicious movements.";
                case "npc_assistant_arthur":
                    return "Evening, Chief. Arthur Finch, assigned to assist your inquiry at Meridian House. Take your time — the murder scene is right beside us, and I'll help keep our leads straight without jumping to conclusions.";
                default:
                    return $"Good evening, Inspector. I am {name}. How may I assist your investigation tonight?";
            }
        }

        private void DrawInquiryOptions()
        {
            bool isAssistant = _activeNpc != null && _activeNpc.Profile != null &&
                               _activeNpc.Profile.Role == TomorrowsCrime.Procedural.NPCs.NPCRole.DetectiveAssistant;
            if (isAssistant)
            {
                DrawPartnerGuidanceOptions();
                return;
            }

            bool isOfficer = _activeNpc != null && _activeNpc.Profile != null &&
                             _activeNpc.Profile.Role == TomorrowsCrime.Procedural.NPCs.NPCRole.PoliceOfficer;

            GUILayout.Label(isOfficer
                ? UITheme.T("SCENE BRIEFING", "گزارش صحنه جرم")
                : UITheme.T("DIALOGUE", "سوالات بازجویی"), UITheme.SubHeaderStyle);
            GUILayout.Space(4f);

            // 1. Alibi / Crime Briefing Inquiry
            string btn1 = isOfficer
                ? UITheme.T("1. Crime Scene Status Report", "1. گزارش وضعیت صحنه جرم")
                : UITheme.T("1. Where were you at midnight?", "1. نیمه‌شب کجا بودید؟");
            if (GUILayout.Button(btn1, UITheme.ButtonStyle, GUILayout.Height(34f)))
            {
                if (isOfficer) AskPoliceBriefing();
                else AskAlibi();
            }
            GUILayout.Space(4f);

            // 2. Responsibilities / Forensic Inquiry
            string btn2 = isOfficer
                ? UITheme.T("2. Forensic & Wound Analysis", "2. تحلیل پزشکی قانونی و زخم‌ها")
                : UITheme.T("2. What are your duties tonight?", "2. وظایف شما امشب چیست؟");
            if (GUILayout.Button(btn2, UITheme.ButtonStyle, GUILayout.Height(34f)))
            {
                if (isOfficer) AskPoliceForensics();
                else AskResponsibilities();
            }
            GUILayout.Space(4f);

            // 3. Witness Observations / Leads
            string btn3 = isOfficer
                ? UITheme.T("3. Room Access & Suspect Leads", "3. ورود به اتاق و سرنخ مظنونین")
                : UITheme.T("3. See anything suspicious?", "3. چیز مشکوکی دیده‌اید؟");
            if (GUILayout.Button(btn3, UITheme.ButtonStyle, GUILayout.Height(34f)))
            {
                AskObservations();
            }
            GUILayout.Space(4f);

            // 4. Confront with Evidence
            if (GUILayout.Button(UITheme.T("4. Present Evidence...", "4. ارائه مدرک و مواجهه..."), UITheme.PrimaryButtonStyle, GUILayout.Height(34f)))
            {
                _isConfrontingEvidence = true;
                AudioManager.Instance?.PlayPaperRustle();
            }
        }

        private void DrawPartnerGuidanceOptions()
        {
            var progress = CaseGuidanceService.EvaluateProgress();
            GUILayout.Label(UITheme.T(
                $"PARTNER GUIDANCE  ({progress.CompletedPillars}/4 CLUEDO PILLARS)",
                $"راهنمایی دستیار  ({progress.CompletedPillars}/4 رکن کلیدو)"), UITheme.SubHeaderStyle);
            GUILayout.Space(4f);

            if (GUILayout.Button(UITheme.T("1. Next Step (Gentle Nudge)", "1. قدم بعدی (راهنمایی ملایم)"), UITheme.ButtonStyle, GUILayout.Height(29f)))
            {
                _currentTopicTitle = "PARTNER ADVICE • GENTLE NUDGE";
                AudioManager.Instance?.PlayPaperRustle();
                _currentDialogueText = CaseGuidanceService.GetGentleNudge();
            }
            GUILayout.Space(3f);

            if (GUILayout.Button(UITheme.T("2. Sharper Lead (Floor / Wing Hint)", "2. سرنخ دقیق‌تر (طبقه و بخش)"), UITheme.ButtonStyle, GUILayout.Height(29f)))
            {
                _currentTopicTitle = "PARTNER ADVICE • FOCUSED LEAD";
                AudioManager.Instance?.PlayPaperRustle();
                _currentDialogueText = CaseGuidanceService.GetFocusedLeadHint();
            }
            GUILayout.Space(3f);

            if (GUILayout.Button(UITheme.T("3. Review Our Findings Together", "3. مرور یافته‌های پرونده با هم"), UITheme.ButtonStyle, GUILayout.Height(29f)))
            {
                _currentTopicTitle = "DEDUCTION SYNTHESIS";
                AudioManager.Instance?.PlayPaperRustle();
                _currentDialogueText = CaseGuidanceService.GetDeductionSynthesis();
            }
            GUILayout.Space(3f);

            if (GUILayout.Button(UITheme.T("4. Discuss Collected Evidence...", "4. بررسی مدارک جمع‌شده..."), UITheme.PrimaryButtonStyle, GUILayout.Height(29f)))
            {
                _isConfrontingEvidence = true;
                AudioManager.Instance?.PlayPaperRustle();
            }
            GUILayout.Space(3f);

            var companion = _activeNpc != null ? _activeNpc.GetComponent<DetectiveAssistantCompanion>() : DetectiveAssistantCompanion.Instance;
            bool isFollowing = companion != null && companion.IsFollowing;
            string followLabel = isFollowing
                ? UITheme.T("5. Wait Here at This Post", "5. همین‌جا منتظر بمان")
                : UITheme.T("5. Accompany Me Through Hotel", "5. همراه من در هتل بیا");
            if (GUILayout.Button(followLabel, UITheme.ButtonStyle, GUILayout.Height(29f)))
            {
                AudioManager.Instance?.PlayPaperRustle();
                if (companion != null)
                {
                    bool nowFollowing = companion.ToggleFollow();
                    _currentTopicTitle = nowFollowing ? "PARTNER FOLLOWING" : "PARTNER HOLDING POST";
                    _currentDialogueText = nowFollowing
                        ? LocalizationManager.Pick(
                            "Right behind you, Chief. Lead the way — I'll keep an eye out as we check the rooms.",
                            "پشت سرتان هستم رئیس. شما جلو بروید؛ هنگام بررسی اتاق‌ها حواسم کاملاً به اطراف هست.")
                        : LocalizationManager.Pick(
                            $"Understood, Chief. I'll hold position here and keep our case notes organized. Press {InputBindings.GetSpokenKeyName(ControlAction.AskArthur, false)} whenever you want my thoughts.",
                            $"بسیار خب رئیس. همین‌جا می‌مانم و یادداشت‌های پرونده را مرتب نگه می‌دارم. هر وقت نظرم را خواستید {InputBindings.GetSpokenKeyName(ControlAction.AskArthur, true)} را بزنید.");
                }
            }
        }

        private void DrawEvidenceConfrontationMenu()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(UITheme.T("SELECT CLUE TO PRESENT:", "انتخاب مدرک برای ارائه:"), UITheme.SubHeaderStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(UITheme.T("Back", "بازگشت"), UITheme.ButtonStyle, GUILayout.Width(96f), GUILayout.Height(24f)))
            {
                _isConfrontingEvidence = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            var discoveredClues = InvestigationKnowledgeService.Instance != null
                ? InvestigationKnowledgeService.Instance.GetAllDiscoveredEvidence()
                : new List<DiscoveredEvidenceRecord>();

            if (discoveredClues.Count == 0)
            {
                bool prevWrap = UITheme.BodyMutedStyle.wordWrap;
                if (LocalizationManager.IsPersian) UITheme.BodyMutedStyle.wordWrap = false;
                GUILayout.Label(UITheme.T(
                    "You have not cataloged any physical evidence yet. Search the hotel for clues.",
                    "هنوز هیچ مدرک فیزیکی ثبت نکرده‌اید. اتاق‌های هتل را برای یافتن سرنخ جست‌وجو کنید.", wrapChars: 34), UITheme.BodyMutedStyle);
                UITheme.BodyMutedStyle.wordWrap = prevWrap;
                return;
            }

            float evidenceScrollH = Mathf.Clamp(Screen.height * 0.22f, 80f, 148f);
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(evidenceScrollH));
            foreach (var clue in discoveredClues)
            {
                GUILayout.BeginHorizontal();
                Rect iconRect = GUILayoutUtility.GetRect(38f, 30f, GUILayout.Width(38f), GUILayout.Height(30f));
                Texture2D iconTex = UITheme.LoadEvidenceThumbnail(clue.Definition.EvidenceId + " " + clue.Definition.DisplayName, clue.Definition.Category);
                UITheme.DrawFramedPhoto(iconRect, iconTex, clue.Definition.Category, false);
                GUILayout.Space(5f);
                if (GUILayout.Button(UITheme.Shape(UITheme.FormatReadableText(clue.Definition.DisplayName)), UITheme.CompactButtonStyle, GUILayout.Height(30f)))
                {
                    ConfrontWithClue(clue.Definition);
                    _isConfrontingEvidence = false;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4f);
            }
            GUILayout.EndScrollView();
        }

        private void AskAlibi()
        {
            _currentTopicTitle = "MIDNIGHT ALIBI STATEMENT";
            AudioManager.Instance?.PlayPaperRustle();

            int loop = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                ? SimulationManager.Instance.Clock.LoopCount
                : 1;
            float simTime = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                ? SimulationManager.Instance.Clock.ElapsedSeconds
                : 0f;

            string id = _activeNpc != null ? _activeNpc.CharacterId : "npc_concierge";
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Concierge Pierre";
            var role = _activeNpc != null && _activeNpc.Profile != null ? _activeNpc.Profile.Role : TomorrowsCrime.Procedural.NPCs.NPCRole.Concierge;

            bool isCulprit = false;
            string groundTruthAlibi = null;
            if (CaseAccusationService.Instance != null && CaseAccusationService.Instance.CurrentGroundTruth != null)
            {
                var gt = CaseAccusationService.Instance.CurrentGroundTruth;
                if (gt.CulpritId == id) isCulprit = true;
                if (gt.SuspectAlibis != null) gt.SuspectAlibis.TryGetValue(id, out groundTruthAlibi);
            }
            if (_activeNpc != null && _activeNpc.Profile != null && _activeNpc.Profile.IsCulprit)
            {
                isCulprit = true;
            }

            string statement = GetCharacterAlibi(id, name, role, isCulprit, groundTruthAlibi);
            _currentDialogueText = statement;

            // Record as formal observation testimony in Notebook
            InvestigationKnowledgeService.Instance?.RecordObservation(
                $"obs_alibi_{name.Replace(" ", "_")}_{loop}_{simTime:F0}",
                $"TESTIMONY: {name} stated: \"{statement}\"",
                loop,
                simTime,
                null,
                null,
                ObservationMethod.WitnessedEvent,
                name,
                "Alibi Inquiry");

            UIManager.Instance?.ShowToast(
                LocalizationManager.Pick("TESTIMONY RECORDED", "اظهارات ثبت شد"),
                LocalizationManager.Pick(
                    $"{name}'s alibi logged in Case Dossier.",
                    $"اظهارات {LocalizationManager.TranslateProperName(name)} در پرونده ثبت شد."),
                UITheme.BrassHighlight);
        }

        private static string GetCharacterAlibi(string id, string name, TomorrowsCrime.Procedural.NPCs.NPCRole role, bool isCulprit, string groundTruthAlibi)
        {
            if (isCulprit)
            {
                switch (id)
                {
                    case "npc_concierge_pierre":
                        return "I remained stationed behind the reception desk all evening, Detective! If anyone claims they saw me upstairs near the suites with an apothecary vial, they are lying to ruin my reputation!";
                    case "npc_chef_marcel":
                        return "I was at my cooking range all night, sweat dripping off my brow! If someone took my French cleaver into the executive office, they stole it while I was in the pantry! I am an artist, not a murderer!";
                    case "npc_maid_clara":
                        return "I was folding towels in housekeeping all night, Detective! Please believe me, I would never harm a guest! I... I only entered the guest rooms to drop off clean linens!";
                    case "npc_engineer_otto":
                        return "I was bleeding the valves on Boiler #2 down in the utility basement! The wrench missing from my chest? Anyone could have forced the lock while the blowoff was venting!";
                    case "npc_manager_adler":
                        return "I was locked inside my private executive office balancing the confidential hotel accounts! I had no knowledge of any violence until the alarm was raised! My door was bolted from the inside!";
                    case "npc_lord_harrington":
                        return "I was in my private suite resting, as befits a gentleman of my years and standing! I have no need to account for my movements to inquisitive detectives!";
                    case "npc_madame_valerie":
                        return "I was sitting at my vanity arranging my pearls! A lady does not account for her every minute to strangers, Detective, especially when tragedy strikes!";
                    case "npc_dr_sterling":
                        return "I was in Suite 103 reviewing clinical toxicology case studies! I had no reason to harm anyone with blunt force or poison! I took an oath to preserve human life!";
                    case "npc_journalist_monroe":
                        return "I was sitting right there in the lobby lounge typing notes for my society column! If I slipped into the corridors, it was strictly for journalistic background, not murder!";
                    default:
                        return "I was in my quarters all night, Detective. I know nothing about any crime and I assure you I am completely innocent.";
                }
            }

            switch (id)
            {
                case "npc_concierge_pierre":
                    return "From 00:00 to 01:10 I stood behind the reception desk checking keys. Between 01:10 and 02:20 I inspected the central lobby and east transport hallway. Mademoiselle Celeste saw me at the front desk when she brought the ledger.";
                case "npc_receptionist_celeste":
                    return "I was stationed at the reception counter until 01:30 logging guest telegrams. Between 01:30 and 02:45 I took billing invoices to Mr. Adler's office, then stopped by the lounge for water before returning.";
                case "npc_chef_marcel":
                    return "At midnight I was prepping beef consommé at the cooking range. At 01:20 I was in the dry pantry checking spices, and by 02:30 I carried fresh rolls into the dining room. My apron was covered in broth and flour.";
                case "npc_maid_clara":
                    return "From midnight to 01:15 I was in the linen room sorting fresh towels. Then I did turn-down service in Room 101, dusted the reading tables in the library, and swept the gallery runner. I didn't leave the second floor all night.";
                case "npc_engineer_otto":
                    return "From midnight to 01:15 I was bleeding the valves on Boiler #2. Then I checked the electrical breakers at 01:30 and walked the ground service corridor inspecting steam traps. You can still smell the machine grease on my hands.";
                case "npc_manager_adler":
                    return "I was sequestered in my executive office until 01:40 reviewing accounts. Afterward, I made a brief inspection of the dining hall and lobby before returning to lock the safe at 03:55.";
                case "npc_lord_harrington":
                    return "At midnight I was drafting correspondence in Suite 101. At 01:25 I walked to the library to consult an atlas, glanced into the chess room, and returned to my suite. My valet can confirm my routine.";
                case "npc_madame_valerie":
                    return "Midnight found me at my vanity in Suite 102 fixing my jewelry. Around 01:20 I stepped into the library archive for a volume of poetry, then took the midnight air on the balcony before returning to my desk.";
                case "npc_dr_sterling":
                    return "From midnight to 01:30 I was reading medical treatises in Suite 103. At 01:30 I took a brief stroll to the library to check a pharmacological text, then paced the gallery before turning in.";
                case "npc_journalist_monroe":
                    return "I was in the lobby lounge until 01:20 keeping my eyes peeled. Then I checked the ground corridor and had a drink at the Golden Quill bar. Several patrons saw me taking notes.";
                default:
                    return !string.IsNullOrEmpty(groundTruthAlibi)
                        ? groundTruthAlibi
                        : $"I remained at my designated post throughout the midnight window. You may consult the staff records.";
            }
        }

        private void AskResponsibilities()
        {
            _currentTopicTitle = "DUTIES & BACKGROUND";
            AudioManager.Instance?.PlayPaperRustle();

            string id = _activeNpc != null ? _activeNpc.CharacterId : "npc_concierge";
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Concierge Pierre";
            var role = _activeNpc != null && _activeNpc.Profile != null ? _activeNpc.Profile.Role : TomorrowsCrime.Procedural.NPCs.NPCRole.Concierge;

            _currentDialogueText = GetCharacterDuties(id, name, role);
        }

        private static string GetCharacterDuties(string id, string name, TomorrowsCrime.Procedural.NPCs.NPCRole role)
        {
            switch (id)
            {
                case "npc_concierge_pierre":
                    return "I have served as Head Concierge at Meridian House for twelve years. I manage guest arrivals, supervise the luggage staff, and hold sole custody of the brass key cabinet. Discretion is my highest creed.";
                case "npc_receptionist_celeste":
                    return "I manage guest check-ins, telephone switchboard dispatches, and registration records. People assume receptionists just stamp receipts, but we see who arrives in the dead of night and who pays in unmarked banknotes.";
                case "npc_chef_marcel":
                    return "I am the culinary director of Meridian House! I command the kitchen, prepare the banquet courses, and protect my pantry from cheap bureaucrats like Julian Adler who try to slash my cream and truffle budget!";
                case "npc_maid_clara":
                    return "I am the second-floor chambermaid, sir. I change the linens, air out the suites, turn down beds, and polish the brass fixtures. I try to stay invisible—distinguished guests prefer not to notice servants.";
                case "npc_engineer_otto":
                    return "I keep this grand palace from falling apart. Steam boilers, electrical dynamos, elevator counterweights, plumbing valves. Without me, these wealthy aristocrats would be freezing in the dark.";
                case "npc_manager_adler":
                    return "I am the General Manager. I oversee all operations, balance the books, and ensure our distinguished clientele experiences luxury without vulgar disturbances. The hotel's reputation is in my hands.";
                case "npc_lord_harrington":
                    return "I am Lord Harrington, 7th Earl of Westlake. I do not have 'duties'; I have ancestral estates, investments to safeguard, and family members who seem incapable of living within their means.";
                case "npc_madame_valerie":
                    return "Duties? Mon cher, my duty is to look glamorous, entertain European society, and survive the suffocating boredom of provincial nobility. I am a patron of high art and fine champagne.";
                case "npc_dr_sterling":
                    return "I am a fellow of the Royal College of Surgeons, specializing in toxicology and internal pathology. I am staying at Meridian House while completing my treatise on poisonous alkaloid counter-agents.";
                case "npc_journalist_monroe":
                    return "Senior investigative correspondent for the Daily Chronicle. I uncover corporate blackmail, political payoffs, and high-society scandals. And believe me, Meridian House is crawling with secrets.";
                default:
                    return $"As {role}, I perform my assigned responsibilities diligently to maintain order in Meridian House.";
            }
        }

        private void AskPoliceBriefing()
        {
            _currentTopicTitle = "POLICE CRIME SCENE BRIEFING";
            AudioManager.Instance?.PlayPaperRustle();

            var gt = CaseAccusationService.Instance != null ? CaseAccusationService.Instance.CurrentGroundTruth : null;
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Inspector Vance";
            if (gt == null)
            {
                _currentDialogueText = "We have secured the crime scene perimeter. Examine the body and question all hotel guests and staff.";
                return;
            }

            int min = (int)(gt.MurderTimestamp / 60f);
            int sec = (int)(gt.MurderTimestamp % 60f);
            if (LocalizationManager.IsPersian)
            {
                string vicFa = LocalizationManager.TranslateProperName(gt.VictimName);
                string roomFa = LocalizationManager.TranslateRoomName(gt.CrimeSceneRoomId);
                string dossierFa = InputBindings.GetSpokenKeyName(ControlAction.CaseDossier, true);
                _currentDialogueText =
                    $"گزارش پرونده: مقتول {vicFa} حدود ساعت {min:D2}:{sec:D2} در {roomFa} به قتل رسیده است. بیست دقیقه فرصت دارید جسد را بررسی کنید، سلاح و انگیزه را بیابید و با {dossierFa} اتهام نهایی را ثبت کنید.";
            }
            else
            {
                string dossierTag = InputBindings.GetBracketTag(ControlAction.CaseDossier);
                _currentDialogueText =
                    $"Case: '{gt.CaseTitle}'. Victim {gt.VictimName} was killed here in {gt.CrimeSceneRoomId} around {min:D2}:{sec:D2} into the evening.\n\n" +
                    $"Scene Summary: {gt.CrimeSummary}\n\n" +
                    $"You have 20 minutes before the suspects scatter and the trail goes cold. Examine the body, gather the murder weapon and motive document, and submit your accusation via {dossierTag}.";
            }

            InvestigationKnowledgeService.Instance?.RecordObservation(
                $"obs_police_briefing_{name.Replace(" ", "_")}",
                $"POLICE BRIEFING ({name}): Victim {gt.VictimName} murdered in {gt.CrimeSceneRoomId} via {gt.Method}.",
                1,
                SimulationManager.Instance != null && SimulationManager.Instance.Clock != null ? SimulationManager.Instance.Clock.ElapsedSeconds : 0f,
                null, null, ObservationMethod.WitnessedEvent, name, "Police Briefing");
        }

        private void AskPoliceForensics()
        {
            _currentTopicTitle = "FORENSIC SCENE ANALYSIS";
            AudioManager.Instance?.PlayPaperRustle();

            var gt = CaseAccusationService.Instance != null ? CaseAccusationService.Instance.CurrentGroundTruth : null;
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Officer Miller";
            if (gt == null)
            {
                _currentDialogueText = "Forensic team is still processing trace evidence around the body.";
                return;
            }

            if (LocalizationManager.IsPersian)
            {
                string methodFa = LocalizationManager.TranslateWeaponName(gt.Method.ToString());
                _currentDialogueText =
                    $"روش قتل: {methodFa}. محل کار و اتاق‌های نزدیک را بررسی کنید؛ قاتل احتمالاً سلاح قتل را در نزدیکی محل خود پنهان کرده یا سر جایش برگردانده است.";
            }
            else
            {
                _currentDialogueText =
                    $"Method of Murder: {gt.Method}.\n" +
                    $"Scene Observation: {gt.CrimeSummary}\n" +
                    $"Weapon Trail: {gt.WeaponForensicNote}\n\n" +
                    $"Check the suspect's work station or quarters—the killer likely stashed or returned the weapon ({gt.MurderWeaponObjectId}) nearby.";
            }

            InvestigationKnowledgeService.Instance?.RecordObservation(
                $"obs_police_forensics_{name.Replace(" ", "_")}",
                $"FORENSICS ({name}): {gt.Method} — {gt.WeaponForensicNote}",
                1,
                SimulationManager.Instance != null && SimulationManager.Instance.Clock != null ? SimulationManager.Instance.Clock.ElapsedSeconds : 0f,
                null, null, ObservationMethod.WitnessedEvent, name, "Forensic Analysis");
        }

        private void AskObservations()
        {
            _currentTopicTitle = "WITNESS TESTIMONY";
            AudioManager.Instance?.PlayPaperRustle();

            int loop = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                ? SimulationManager.Instance.Clock.LoopCount
                : 1;
            float simTime = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                ? SimulationManager.Instance.Clock.ElapsedSeconds
                : 0f;

            string id = _activeNpc != null ? _activeNpc.CharacterId : "npc_concierge";
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Concierge Pierre";
            var role = _activeNpc != null && _activeNpc.Profile != null ? _activeNpc.Profile.Role : TomorrowsCrime.Procedural.NPCs.NPCRole.Concierge;

            string observation = GetCharacterObservation(id, name, role);
            _currentDialogueText = observation;

            InvestigationKnowledgeService.Instance?.RecordObservation(
                $"obs_lead_{name.Replace(" ", "_")}_{loop}_{simTime:F0}",
                $"LEAD: {name} observed: \"{observation}\"",
                loop,
                simTime,
                null,
                null,
                ObservationMethod.WitnessedEvent,
                name,
                "Witness Interrogation");

            UIManager.Instance?.ShowToast(
                LocalizationManager.Pick("LEAD ACQUIRED", "سرنخ جدید ثبت شد"),
                LocalizationManager.Pick(
                    $"Suspicious activity lead logged by {name}.",
                    $"سرنخ فعالیت مشکوک از {LocalizationManager.TranslateProperName(name)} ثبت شد."),
                UITheme.PeacockTeal);
        }

        private static string GetCharacterObservation(string id, string name, TomorrowsCrime.Procedural.NPCs.NPCRole role)
        {
            switch (id)
            {
                case "npc_concierge_pierre":
                    return "Around 02:00, Manager Adler left his executive office in high agitation, clutching a leather ledger. And earlier, I noticed the brass tag for Suite 102 was missing from the key cabinet.";
                case "npc_receptionist_celeste":
                    return "Keep this between us, Detective: Vivian Monroe was lurking near the elevator shaft taking notes. And Dr. Sterling looked terribly pale when he crossed the lobby—his hands were trembling as he asked for the time.";
                case "npc_chef_marcel":
                    return "Otto, that greasy wrench-turner, was snooping near my kitchen service entrance smelling of coal smoke! And Madame Valerie complained that her champagne tasted 'bitter and metallic'—my cellar is spotless!";
                case "npc_maid_clara":
                    return "While dusting outside Suite 102, I smelled a strange scent—sweet French perfume mixed with something bitter, like crushed almonds. And the interconnecting door to Suite 104 had been unlocked from inside!";
                case "npc_engineer_otto":
                    return "The freight lift was called to Floor 1 at 02:40 without my authorization. I heard the cable drum whine from the boiler room. Someone was moving between floors without using the grand staircase.";
                case "npc_manager_adler":
                    return "Lord Harrington was in a foul temper earlier—I overheard him in the card room shouting that he would disinherit Dr. Sterling. And Miss Monroe has been attempting to bribe staff for guest files.";
                case "npc_lord_harrington":
                    return "My nephew Alistair—Dr. Sterling—came to my suite demanding an advance on his inheritance to satisfy reckless debts. When I refused, he stormed out looking murderous. The man has lost all restraint.";
                case "npc_madame_valerie":
                    return "Between us, chéri, Julian Adler has been sweating through his collars all week. I saw him stuffing thick envelopes into his coat. And Pierre has been having whispered meetings by the rear door.";
                case "npc_dr_sterling":
                    return "From a clinical perspective, several guests exhibited acute sympathetic nervous arousal tonight. Manager Adler's pupils were dilated and his carotid pulse was visibly elevated. Furthermore, I detected a faint odor of cyanide near the east corridor.";
                case "npc_journalist_monroe":
                    return "Get your pencil out, Detective: Chef Marcel was in a shouting match with Adler near the scullery about withheld salaries. And at 02:15, someone slipped through the service door without turning on lights!";
                case "npc_police_vance":
                case "npc_police_miller":
                case "npc_police_hayes":
                    {
                        var gt = CaseAccusationService.Instance != null ? CaseAccusationService.Instance.CurrentGroundTruth : null;
                        if (gt != null)
                        {
                            return $"Doorway forensics show '{gt.RequiredAccessKeyId}' was used to unlock {gt.CrimeSceneRoomId}. Also, look for motive evidence at the scene: {gt.MotiveForensicNote} (Check the Grand Lobby for the spare keycard.)";
                        }
                        return "Doorway forensics indicate the killer used a hotel keycard to enter quietly without forcing the lock.";
                    }
                default:
                    return "I observed hurried footsteps in the corridors shortly before midnight, and someone lingered in the shadows near the service stairs.";
            }
        }

        private void ConfrontWithClue(EvidenceDefinition clue)
        {
            bool isAssistant = _activeNpc != null && _activeNpc.Profile != null &&
                               _activeNpc.Profile.Role == TomorrowsCrime.Procedural.NPCs.NPCRole.DetectiveAssistant;
            if (isAssistant)
            {
                _currentTopicTitle = $"PARTNER ANALYSIS: {clue.DisplayName.ToUpper()}";
                AudioManager.Instance?.PlayPaperRustle();
                _currentDialogueText = CaseGuidanceService.GetEvidenceAnalysis(clue);
                return;
            }

            _currentTopicTitle = $"CONFRONTATION: {clue.DisplayName.ToUpper()}";
            AudioManager.Instance?.PlayEvidenceDiscovery();

            string id = _activeNpc != null ? _activeNpc.CharacterId : "npc_concierge";
            string name = _activeNpc != null ? _activeNpc.CharacterDisplayName : "Concierge Pierre";
            var role = _activeNpc != null && _activeNpc.Profile != null ? _activeNpc.Profile.Role : TomorrowsCrime.Procedural.NPCs.NPCRole.Concierge;

            bool isCulprit = false;
            if (CaseAccusationService.Instance != null && CaseAccusationService.Instance.CurrentGroundTruth != null)
            {
                if (CaseAccusationService.Instance.CurrentGroundTruth.CulpritId == id) isCulprit = true;
            }
            if (_activeNpc != null && _activeNpc.Profile != null && _activeNpc.Profile.IsCulprit)
            {
                isCulprit = true;
            }

            string reaction = GetCharacterConfrontation(id, name, role, isCulprit, clue);
            _currentDialogueText = reaction;

            UIManager.Instance?.ShowToast(
                LocalizationManager.Pick("SUSPECT REACTION", "واکنش مظنون"),
                LocalizationManager.Pick(
                    $"{name} confronted with {clue.DisplayName}.",
                    $"{LocalizationManager.TranslateProperName(name)} با «{LocalizationManager.TranslateDynamicTerms(clue.DisplayName)}» روبه‌رو شد."),
                UITheme.StatusAmber);
        }

        private static string GetCharacterConfrontation(string id, string name, TomorrowsCrime.Procedural.NPCs.NPCRole role, bool isCulprit, EvidenceDefinition clue)
        {
            string clueName = clue != null ? (clue.DisplayName ?? "").ToLower() : "";
            string clueId = clue != null ? (clue.EvidenceId ?? "").ToLower() : "";

            if (clueName.Contains("poison") || clueName.Contains("vial") || clueId.Contains("poison") || clueName.Contains("cyanide"))
            {
                if (id == "npc_dr_sterling")
                    return "Let me examine that vial... Highly concentrated potassium cyanide in an almond vehicle. That is a lethal dose for three adult men. Such compounds require a licensed chemist's signature—or theft from a dispensary!";
                if (id == "npc_madame_valerie")
                    return "A vial smelling of bitter almonds?! Heavens, get it away from me! My champagne tasted strange earlier—thank God I poured most of it into the fern on the terrace!";
                if (id == "npc_chef_marcel")
                    return "Poison?! If anyone suggests that bitter almond filth came from my spice pantry, I will duel them! Bitter almond extract is kept under lock and key!";
                if (id == "npc_concierge_pierre")
                    return "Cyanide in an apothecary vial?! That did not come from my desk! Though... Madame Valerie did mention feeling unwell after her evening aperitif...";
                return $"A vial of lethal poison?! That is horrifying, Detective. Who would bring such deadly compounds into Meridian House?";
            }

            if (clueName.Contains("cleaver") || clueId.Contains("cleaver"))
            {
                if (id == "npc_chef_marcel")
                    return "Mon dieu! My 12-inch French meat cleaver! It vanished from my magnetic kitchen rack right after 10 o'clock! Tell me who touched my steel and I will skin them!";
                if (id == "npc_concierge_pierre")
                    return "A culinary meat cleaver belongs in Chef Marcel's scullery, not among guests. Marcel is notoriously possessive of his cutlery.";
                return "A heavy kitchen cleaver with dark stains?! That clearly came from the hotel kitchen. Chef Marcel must know who touched it!";
            }

            if (clueName.Contains("candlestick") || clueId.Contains("candlestick"))
            {
                if (id == "npc_lord_harrington")
                    return "A Georgian brass candlestick? Good God, is that one of the heavy pieces from the dining table? It looks dented... Do not wave that near me!";
                if (id == "npc_maid_clara")
                    return "Oh saints preserve us! That candlestick was on the dining sideboard earlier! Is... is that blood on the base?!";
                return "A heavy brass candlestick... The blunt impact from such an object would be devastating.";
            }

            if (clueName.Contains("wrench") || clueId.Contains("wrench"))
            {
                if (id == "npc_engineer_otto")
                    return "Ja, that's a 14-inch Stilsen wrench from my tool chest. What's it doing stained? Someone forced the padlock on my locker while I was at the boilers!";
                return "A heavy mechanic's pipe wrench... That clearly originated from the basement utility workshop.";
            }

            if (clueName.Contains("key") || clueId.Contains("key"))
            {
                if (id == "npc_concierge_pierre")
                    return "That is the master brass key! The tag was taken from my cubby board while I was inspecting the lobby! Whoever held this could enter any suite unhindered.";
                if (id == "npc_receptionist_celeste")
                    return "That key! I saw it hanging on the board before dinner, but by midnight the hook was empty!";
                return "A room keycard... That proves the killer did not need to force the lock to enter the crime scene.";
            }

            if (clueName.Contains("letter") || clueName.Contains("note") || clueName.Contains("blackmail") ||
                clueName.Contains("register") || clueName.Contains("will") || clueId.Contains("letter") || clueId.Contains("register"))
            {
                if (id == "npc_manager_adler")
                    return "Where did you get those documents?! That is private hotel business! You have no legal authorization to examine confidential accounting records!";
                if (id == "npc_madame_valerie")
                    return "Mon dieu... That note! Someone was demanding five hundred pounds or threatened to ruin my reputation before Paris society!";
                if (id == "npc_lord_harrington")
                    return "My confidential testamentary draft! Yes, I intended to strike Alistair from my estate! That is my sovereign right as head of the family!";
                if (id == "npc_journalist_monroe")
                    return "Bingo! That's the smoking gun! That typing matches the ribbon ink on the manager's office typewriter—I'd bet my front-page byline on it!";
                return "This document proves premeditation and a clear motive. The paper trail doesn't lie, Detective.";
            }

            if (isCulprit)
            {
                return $"Where did you uncover that?! I... I assure you that has a completely innocent explanation, Detective! Do not jump to baseless accusations!";
            }

            return $"Where did you find {clue.DisplayName}? That certainly looks like evidence of foul play, Detective. You should examine who had access to it.";
        }

        private void TriggerAccusationScreen(string suspectName)
        {
            UIManager.Instance?.CloseModal();
            // Open Notebook to Accusation Section
            var notebook = FindAnyObjectByType<InvestigationWorkspaceView>();
            if (notebook != null && !string.IsNullOrEmpty(suspectName))
            {
                notebook.SelectAccusationSuspect(suspectName);
            }
            UIManager.Instance?.SetState(UIState.InvestigationNotebook);
        }
    }
}
