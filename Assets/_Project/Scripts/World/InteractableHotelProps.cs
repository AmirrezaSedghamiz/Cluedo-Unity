using UnityEngine;
using TomorrowsCrime.Audio;
using TomorrowsCrime.Core;
using TomorrowsCrime.NPC;
using TomorrowsCrime.Player;
using TomorrowsCrime.Settings;
using TomorrowsCrime.UI.Core;
using TomorrowsCrime.UI.Styling;

namespace TomorrowsCrime.World
{
    /// <summary>
    /// Interactive Banker's Lamp / Desk Lamp / Bedside Lamp.
    /// Smoothly ramps tungsten bulb intensity and shade glow with a tactile brass switch click.
    /// </summary>
    public class InteractableLamp : MonoBehaviour, IInteractable
    {
        [SerializeField] private string lampDisplayName = "Banker's Lamp";
        [SerializeField] private Light targetLight;
        [SerializeField] private Renderer shadeRenderer;
        [SerializeField] private bool isOn = true;
        [SerializeField] private float onIntensity = 2.0f;

        private float _currentIntensity;
        private MaterialPropertyBlock _mpb;

        public bool IsOn => isOn;
        public bool CanInteract => true;
        public string InteractionPrompt => isOn
            ? $"Switch Off {lampDisplayName} {InputBindings.GetBracketTag(ControlAction.Interact)}"
            : $"Switch On {lampDisplayName} {InputBindings.GetBracketTag(ControlAction.Interact)}";

        public void Configure(string displayName, Light lampLight, Renderer shade, bool startOn = true)
        {
            lampDisplayName = string.IsNullOrEmpty(displayName) ? "Desk Lamp" : displayName;
            targetLight = lampLight;
            shadeRenderer = shade;
            isOn = startOn;
            if (targetLight != null)
            {
                onIntensity = Mathf.Max(0.8f, targetLight.intensity);
                _currentIntensity = isOn ? onIntensity : 0f;
            }
        }

        private void Awake()
        {
            if (targetLight == null) targetLight = GetComponentInChildren<Light>();
            if (targetLight != null)
            {
                if (onIntensity <= 0.01f) onIntensity = Mathf.Max(0.8f, targetLight.intensity);
                _currentIntensity = isOn ? onIntensity : 0f;
            }
        }

        private void Update()
        {
            if (targetLight == null) return;
            float target = isOn ? onIntensity : 0f;
            if (Mathf.Abs(_currentIntensity - target) > 0.01f)
            {
                _currentIntensity = Mathf.Lerp(_currentIntensity, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
                targetLight.intensity = _currentIntensity;
                targetLight.enabled = _currentIntensity > 0.02f;
                ApplyShadeGlow(_currentIntensity / Mathf.Max(0.1f, onIntensity));
            }
        }

        public void Interact(GameObject interactor)
        {
            isOn = !isOn;
            AudioManager.Instance?.PlayLampSwitch();
            if (!Application.isPlaying && targetLight != null)
            {
                _currentIntensity = isOn ? onIntensity : 0f;
                targetLight.intensity = _currentIntensity;
                targetLight.enabled = isOn;
            }
        }

        private void ApplyShadeGlow(float factor)
        {
            if (shadeRenderer == null) return;
            _mpb ??= new MaterialPropertyBlock();
            shadeRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_EmissionColor", new Color(0.28f, 0.55f, 0.30f) * (factor * 0.45f));
            shadeRenderer.SetPropertyBlock(_mpb);
        }
    }

    /// <summary>
    /// Interactive sliding wooden drawer for executive desks, nightstands, and dressers.
    /// Smoothly glides open/closed along its local rail axis with realistic wooden friction audio.
    /// </summary>
    public class InteractableDrawer : MonoBehaviour, IInteractable
    {
        [SerializeField] private string drawerDisplayName = "Desk Drawer";
        [SerializeField] private Transform slidingPart;
        [SerializeField] private Vector3 localSlideOffset = new Vector3(0f, 0f, -0.32f);
        [SerializeField] private string flavorInspectionNote = "";

        private Vector3 _closedLocalPos;
        private bool _isOpen;
        private bool _hasShownFlavor;
        private float _openAmount;

        public bool IsOpen => _isOpen;
        public bool CanInteract => true;
        public string InteractionPrompt => _isOpen
            ? $"Close {drawerDisplayName} {InputBindings.GetBracketTag(ControlAction.Interact)}"
            : $"Search {drawerDisplayName} {InputBindings.GetBracketTag(ControlAction.Interact)}";

        public void Configure(string displayName, Transform slideTransform, Vector3 slideOffset, string note = "")
        {
            drawerDisplayName = string.IsNullOrEmpty(displayName) ? "Drawer" : displayName;
            slidingPart = slideTransform != null ? slideTransform : transform;
            localSlideOffset = slideOffset;
            flavorInspectionNote = note ?? "";
            _closedLocalPos = slidingPart.localPosition;
        }

        private void Awake()
        {
            if (slidingPart == null) slidingPart = transform;
            _closedLocalPos = slidingPart.localPosition;
        }

        private void Update()
        {
            if (slidingPart == null) return;
            float target = _isOpen ? 1f : 0f;
            if (Mathf.Abs(_openAmount - target) > 0.001f)
            {
                _openAmount = Mathf.Lerp(_openAmount, target, 1f - Mathf.Exp(-10.5f * Time.deltaTime));
                float eased = _openAmount * _openAmount * (3f - 2f * _openAmount);
                slidingPart.localPosition = _closedLocalPos + localSlideOffset * eased;
            }
        }

        public void Interact(GameObject interactor)
        {
            _isOpen = !_isOpen;
            AudioManager.Instance?.PlayDrawerSlide(_isOpen);

            if (!Application.isPlaying && slidingPart != null)
            {
                _openAmount = _isOpen ? 1f : 0f;
                slidingPart.localPosition = _closedLocalPos + localSlideOffset * _openAmount;
            }

            if (_isOpen && !_hasShownFlavor && !string.IsNullOrEmpty(flavorInspectionNote))
            {
                _hasShownFlavor = true;
                UIManager.Instance?.ShowToast(drawerDisplayName.ToUpper(), flavorInspectionNote, UITheme.BrassHighlight);
            }
        }
    }

    /// <summary>
    /// Interactive 1928 Art Deco Brass Reception Service Bell.
    /// Depresses its brass plunger, rings with shimmering metallic overtones,
    /// and draws the attention of nearby reception staff (Concierge Pierre / Celeste).
    /// </summary>
    public class InteractableServiceBell : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform plungerTransform;
        private Vector3 _plungerRestPos;
        private float _pressAnim;
        private float _cooldown;

        public bool CanInteract => true;
        public string InteractionPrompt => $"Ring Reception Service Bell {InputBindings.GetBracketTag(ControlAction.Interact)}";

        public void Configure(Transform plunger)
        {
            plungerTransform = plunger;
            if (plungerTransform != null) _plungerRestPos = plungerTransform.localPosition;
        }

        private void Awake()
        {
            if (plungerTransform != null) _plungerRestPos = plungerTransform.localPosition;
        }

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
            if (_pressAnim > 0f && plungerTransform != null)
            {
                _pressAnim = Mathf.Max(0f, _pressAnim - Time.deltaTime * 4.5f);
                float dip = Mathf.Sin(_pressAnim * Mathf.PI) * 0.018f;
                plungerTransform.localPosition = _plungerRestPos - new Vector3(0f, dip, 0f);
            }
        }

        public void Interact(GameObject interactor)
        {
            if (_cooldown > 0f) return;
            _cooldown = 0.65f;
            _pressAnim = 1f;

            AudioManager.Instance?.PlayServiceBell();

            // Nearby staff turn attentively toward the reception counter
            NPCController responder = null;
            float bestDist = 11f;
            foreach (var npc in Object.FindObjectsByType<NPCController>())
            {
                if (npc == null) continue;
                float d = Vector3.Distance(npc.transform.position, transform.position);
                if (d < bestDist && Mathf.Abs(npc.transform.position.y - transform.position.y) < 2f)
                {
                    bestDist = d;
                    responder = npc;
                }
            }

            if (responder != null)
            {
                var anim = responder.GetComponent<NPCProceduralAnimator>();
                anim?.AttendToPoint(transform.position, 5.5f);
                UIManager.Instance?.ShowToast("RECEPTION BELL", $"{responder.CharacterDisplayName} glances toward the front desk.", UITheme.BrassHighlight);
            }
            else
            {
                UIManager.Instance?.ShowToast("RECEPTION BELL", "A crisp brass chime echoes across the Grand Lobby.", UITheme.PolishedBrass);
            }
        }
    }

    /// <summary>
    /// Interactive hotel sofa or lounge armchair allowing the detective to sit smoothly,
    /// survey the room from a realistic seated vantage, and stand back up effortlessly.
    /// </summary>
    public class InteractableSeat : MonoBehaviour, IInteractable
    {
        [SerializeField] private string seatDisplayName = "Velvet Armchair";
        [SerializeField] private Vector3 localSeatOffset = new Vector3(0f, 0.42f, 0.06f);
        [SerializeField] private Vector3 localStandOffset = new Vector3(0f, 0.05f, 0.92f);

        public bool CanInteract => true;
        public string InteractionPrompt => $"Sit in {seatDisplayName} {InputBindings.GetBracketTag(ControlAction.Interact)}";

        public void Configure(string displayName, Vector3 seatOffset, Vector3 standOffset)
        {
            seatDisplayName = string.IsNullOrEmpty(displayName) ? "Armchair" : displayName;
            localSeatOffset = seatOffset;
            localStandOffset = standOffset;
        }

        public void Interact(GameObject interactor)
        {
            if (interactor == null) return;
            var player = interactor.GetComponent<PlayerController>();
            if (player == null) return;

            if (player.IsSeated)
            {
                player.StandUp();
                return;
            }

            Vector3 seatWorld = transform.TransformPoint(localSeatOffset);
            Vector3 standWorld = transform.TransformPoint(localStandOffset);

            // Safety check: if stand point is blocked by a table or wall, use the player's current position
            if (UnityEngine.Physics.CheckSphere(standWorld + Vector3.up * 0.9f, 0.28f, ~0, QueryTriggerInteraction.Ignore))
            {
                standWorld = interactor.transform.position;
            }

            player.SitOn(seatWorld, transform.rotation, standWorld, seatDisplayName);
        }
    }
}
