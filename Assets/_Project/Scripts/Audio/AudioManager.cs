using UnityEngine;
using UnityEngine.Audio;
using TomorrowsCrime.Core;
using TomorrowsCrime.NPC;
using TomorrowsCrime.Settings;
using TomorrowsCrime.Simulation;
using TomorrowsCrime.UI.Core;

namespace TomorrowsCrime.Audio
{
    public enum FootstepSurface
    {
        Wood,
        Marble,
        Carpet,
        Slate
    }
    /// <summary>
    /// Central audio controller for Tomorrow's Crime.
    /// Manages procedural sound effects, atmospheric clock ticking, chime playback,
    /// and implements ILoopResetReceiver for dynamic time-loop audio transitions.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class AudioManager : MonoBehaviour, ILoopResetReceiver
    {
        private static AudioManager _instance;
        public static AudioManager Instance => _instance;

        [Header("Audio Sources")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource tickSource;
        private AudioSource _footstepSource;
        private AudioSource _ambienceSource;
        private Coroutine _resetChimeRoutine;

        [Header("Optional Audio Mixer Routing")]
        [Tooltip("Assign groups from an AudioMixer created via Window > Audio > Audio Mixer.")]
        [SerializeField] private AudioMixerGroup sfxMixerGroup;
        [SerializeField] private AudioMixerGroup musicMixerGroup;
        [SerializeField] private AudioMixerGroup ambienceMixerGroup;

        public AudioMixerGroup SfxMixerGroup => sfxMixerGroup;
        public AudioMixerGroup AmbienceMixerGroup => ambienceMixerGroup;

        [Header("Settings")]
        [Tooltip("Local AudioManager bus gain. Global player volume is applied via GameSettingsManager -> AudioListener.volume.")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 1.0f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.75f;

        // Cached Procedural AudioClips
        private AudioClip _clipFootstepWood;
        private AudioClip _clipFootstepSprint;
        private AudioClip _clipFootstepCarpet;
        private AudioClip _clipFootstepMarble;
        private AudioClip _clipFootstepMarbleSprint;
        private AudioClip _clipFootstepSlate;
        private AudioClip _clipFootstepSlateSprint;
        private AudioClip _clipNoirMusic;
        private float _musicFade = 0f;
        private bool _musicOverridden = false;
        private AudioClip _clipClockTick;
        private AudioClip _clipClockTock;
        private AudioClip _clipBellChime;
        private AudioClip _clipPaperRustle;
        private AudioClip _clipEvidenceChime;
        private AudioClip _clipDoorCreak;
        private AudioClip _clipLockClick;
        private AudioClip _clipVictory;
        private AudioClip _clipDefeat;
        private AudioClip _clipLoopRewind;
        private AudioClip _clipFireplaceCrackle;
        private AudioClip _clipRainAmbience;
        private AudioClip _clipElevatorChime;
        private AudioClip _clipElevatorDoorSlide;
        private AudioClip _clipElevatorDoorOpen;
        private AudioClip _clipElevatorDoorClose;
        private AudioClip _clipElevatorButtonClick;
        private AudioClip _clipElevatorRelayClunk;
        private AudioClip _clipElevatorBrakeStop;
        private AudioClip _clipElevatorMotorHum;
        private AudioClip _clipDoorLatchClose;
        private AudioClip _clipLockedDoorRattle;
        private AudioClip _clipDoorKnock;
        private AudioClip _clipLampSwitch;
        private AudioClip _clipDrawerOpen;
        private AudioClip _clipDrawerClose;
        private AudioClip _clipServiceBell;
        private AudioClip _clipFlashlightClick;
        private AudioClip _clipPocketWatchOpen;

        public AudioClip FireplaceCrackleClip => _clipFireplaceCrackle;
        public AudioClip ElevatorMotorHumClip => _clipElevatorMotorHum;
        public AudioClip ElevatorDoorOpenClip => _clipElevatorDoorOpen;
        public AudioClip ElevatorDoorCloseClip => _clipElevatorDoorClose;
        public AudioClip ElevatorButtonClickClip => _clipElevatorButtonClick;
        public AudioClip ElevatorRelayClunkClip => _clipElevatorRelayClunk;
        public AudioClip ElevatorBrakeStopClip => _clipElevatorBrakeStop;
        public AudioClip ElevatorChimeClip => _clipElevatorChime;

        // Clock Ticking State
        private float _tickTimer = 0f;
        private bool _tickTockState = false;
        private bool _isTickingActive = true;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            // Ensure persisted player settings (including AudioListener.volume) are loaded at startup
            _ = GameSettingsManager.Instance;

            EnsureAudioSources();
            SynthesizeAllClips();
        }

        private void Start()
        {
            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.RegisterResetReceiver(this);
            }
        }

        private void OnDestroy()
        {
            if (_resetChimeRoutine != null)
            {
                StopCoroutine(_resetChimeRoutine);
                _resetChimeRoutine = null;
            }

            if (SimulationManager.Instance != null)
            {
                SimulationManager.Instance.UnregisterResetReceiver(this);
            }

            if (_instance == this)
            {
                _instance = null;
            }

            DestroyProceduralClips();
        }

        private void DestroyProceduralClips()
        {
            DestroyClip(ref _clipFootstepWood);
            DestroyClip(ref _clipFootstepSprint);
            DestroyClip(ref _clipFootstepCarpet);
            DestroyClip(ref _clipFootstepMarble);
            DestroyClip(ref _clipFootstepMarbleSprint);
            DestroyClip(ref _clipFootstepSlate);
            DestroyClip(ref _clipFootstepSlateSprint);
            DestroyClip(ref _clipNoirMusic);
            DestroyClip(ref _clipClockTick);
            DestroyClip(ref _clipClockTock);
            DestroyClip(ref _clipBellChime);
            DestroyClip(ref _clipPaperRustle);
            DestroyClip(ref _clipEvidenceChime);
            DestroyClip(ref _clipDoorCreak);
            DestroyClip(ref _clipLockClick);
            DestroyClip(ref _clipVictory);
            DestroyClip(ref _clipDefeat);
            DestroyClip(ref _clipLoopRewind);
            DestroyClip(ref _clipFireplaceCrackle);
            DestroyClip(ref _clipRainAmbience);
            DestroyClip(ref _clipElevatorChime);
            DestroyClip(ref _clipElevatorDoorSlide);
            DestroyClip(ref _clipElevatorDoorOpen);
            DestroyClip(ref _clipElevatorDoorClose);
            DestroyClip(ref _clipElevatorButtonClick);
            DestroyClip(ref _clipElevatorRelayClunk);
            DestroyClip(ref _clipElevatorBrakeStop);
            DestroyClip(ref _clipElevatorMotorHum);
            DestroyClip(ref _clipDoorLatchClose);
            DestroyClip(ref _clipLockedDoorRattle);
            DestroyClip(ref _clipDoorKnock);
            DestroyClip(ref _clipLampSwitch);
            DestroyClip(ref _clipDrawerOpen);
            DestroyClip(ref _clipDrawerClose);
            DestroyClip(ref _clipServiceBell);
            DestroyClip(ref _clipFlashlightClick);
            DestroyClip(ref _clipPocketWatchOpen);
        }

        private static void DestroyClip(ref AudioClip clip)
        {
            if (clip == null) return;
            Destroy(clip);
            clip = null;
        }

        private void EnsureAudioSources()
        {
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f; // 2D crisp interface sound
            }
            if (sfxMixerGroup != null) sfxSource.outputAudioMixerGroup = sfxMixerGroup;

            if (musicSource == null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.playOnAwake = false;
                musicSource.spatialBlend = 0f;
            }
            if (musicMixerGroup != null) musicSource.outputAudioMixerGroup = musicMixerGroup;

            if (tickSource == null)
            {
                tickSource = gameObject.AddComponent<AudioSource>();
                tickSource.playOnAwake = false;
                tickSource.spatialBlend = 0f;
            }
            if (sfxMixerGroup != null) tickSource.outputAudioMixerGroup = sfxMixerGroup;

            if (_footstepSource == null)
            {
                _footstepSource = gameObject.AddComponent<AudioSource>();
                _footstepSource.playOnAwake = false;
                _footstepSource.spatialBlend = 0f;
            }
            if (sfxMixerGroup != null) _footstepSource.outputAudioMixerGroup = sfxMixerGroup;

            if (_ambienceSource == null)
            {
                _ambienceSource = gameObject.AddComponent<AudioSource>();
                _ambienceSource.playOnAwake = false;
                _ambienceSource.loop = true;
                _ambienceSource.spatialBlend = 0f;
                _ambienceSource.volume = 0.14f * masterVolume;
            }
            if (ambienceMixerGroup != null) _ambienceSource.outputAudioMixerGroup = ambienceMixerGroup;
        }

        private void SynthesizeAllClips()
        {
            _clipFootstepWood = ProceduralAudioEngine.CreateFootstepClip(false, false);
            _clipFootstepSprint = ProceduralAudioEngine.CreateFootstepClip(true, false);
            _clipFootstepCarpet = ProceduralAudioEngine.CreateFootstepClip(false, true);
            _clipFootstepMarble = ProceduralAudioEngine.CreateFootstepMarbleClip(false);
            _clipFootstepMarbleSprint = ProceduralAudioEngine.CreateFootstepMarbleClip(true);
            _clipFootstepSlate = ProceduralAudioEngine.CreateFootstepSlateClip(false);
            _clipFootstepSlateSprint = ProceduralAudioEngine.CreateFootstepSlateClip(true);
            _clipNoirMusic = ProceduralAudioEngine.CreateNoirDetectiveMusicLoop();
            _clipClockTick = ProceduralAudioEngine.CreateClockTickClip(false);
            _clipClockTock = ProceduralAudioEngine.CreateClockTickClip(true);
            _clipBellChime = ProceduralAudioEngine.CreateMidnightBellChime();
            _clipPaperRustle = ProceduralAudioEngine.CreatePaperRustleClip();
            _clipEvidenceChime = ProceduralAudioEngine.CreateEvidenceDiscoveryChime();
            _clipDoorCreak = ProceduralAudioEngine.CreateDoorCreakClip();
            _clipLockClick = ProceduralAudioEngine.CreateLockClickClip();
            _clipVictory = ProceduralAudioEngine.CreateVictoryStinger();
            _clipDefeat = ProceduralAudioEngine.CreateDefeatStinger();
            _clipLoopRewind = ProceduralAudioEngine.CreateLoopRewindSweep();
            _clipFireplaceCrackle = ProceduralAudioEngine.CreateFireplaceCrackleLoop();
            _clipRainAmbience = ProceduralAudioEngine.CreateRainAmbienceLoop();
            _clipElevatorChime = ProceduralAudioEngine.CreateElevatorChime();
            _clipElevatorDoorSlide = ProceduralAudioEngine.CreateElevatorDoorSlideClip();
            _clipElevatorDoorOpen = ProceduralAudioEngine.CreateElevatorDoorOpenClip();
            _clipElevatorDoorClose = ProceduralAudioEngine.CreateElevatorDoorCloseClip();
            _clipElevatorButtonClick = ProceduralAudioEngine.CreateElevatorButtonClickClip();
            _clipElevatorRelayClunk = ProceduralAudioEngine.CreateElevatorRelayClunkClip();
            _clipElevatorBrakeStop = ProceduralAudioEngine.CreateElevatorBrakeStopClip();
            _clipElevatorMotorHum = ProceduralAudioEngine.CreateElevatorMotorHumLoop();
            _clipDoorLatchClose = ProceduralAudioEngine.CreateDoorLatchCloseClip();
            _clipLockedDoorRattle = ProceduralAudioEngine.CreateLockedDoorRattleClip();
            _clipDoorKnock = ProceduralAudioEngine.CreateDoorKnockClip();
            _clipLampSwitch = ProceduralAudioEngine.CreateLampSwitchClip();
            _clipDrawerOpen = ProceduralAudioEngine.CreateDrawerSlideClip(true);
            _clipDrawerClose = ProceduralAudioEngine.CreateDrawerSlideClip(false);
            _clipServiceBell = ProceduralAudioEngine.CreateServiceBellClip();
            _clipFlashlightClick = ProceduralAudioEngine.CreateFlashlightClickClip();
            _clipPocketWatchOpen = ProceduralAudioEngine.CreatePocketWatchOpenClip();

            // Start subtle London midnight rain room-tone bed automatically
            if (_ambienceSource != null && _clipRainAmbience != null && !_ambienceSource.isPlaying)
            {
                _ambienceSource.clip = _clipRainAmbience;
                _ambienceSource.volume = 0.16f * sfxVolume * masterVolume;
                _ambienceSource.Play();
            }

            // Start subtle atmospheric 1928 noir detective underscore (smooth fade-in, ducks during dialogue)
            if (musicSource != null && _clipNoirMusic != null && !musicSource.isPlaying)
            {
                musicSource.clip = _clipNoirMusic;
                musicSource.loop = true;
                musicSource.volume = 0f;
                _musicFade = 0f;
                _musicOverridden = false;
                musicSource.Play();
            }
        }

        private void Update()
        {
            // Smoothly fade in and duck noir underscore during NPC dialogue / TTS
            if (musicSource != null && !_musicOverridden && musicSource.clip == _clipNoirMusic)
            {
                bool inDialogue = (UIManager.Instance != null && UIManager.Instance.CurrentState == UIState.NPCDialogueModal)
                                  || NPCTextToSpeechService.IsSpeaking;
                float targetDuck = inDialogue ? 0.35f : 1.0f;
                _musicFade = Mathf.MoveTowards(_musicFade, 1f, Time.unscaledDeltaTime * 0.4f);
                float targetVol = 0.22f * _musicFade * targetDuck * musicVolume * masterVolume;
                musicSource.volume = Mathf.Lerp(musicSource.volume, targetVol, 1f - Mathf.Exp(-3.5f * Time.unscaledDeltaTime));
            }

            if (!_isTickingActive) return;

            // Update rhythmic clock tick once per second
            _tickTimer += Time.deltaTime;
            if (_tickTimer >= 1.0f)
            {
                _tickTimer -= 1.0f;
                _tickTockState = !_tickTockState;

                // Louder ticks when time is running low in the round (< 45s)
                float remaining = SimulationManager.Instance != null && SimulationManager.Instance.Clock != null
                    ? SimulationManager.Instance.Clock.RemainingSeconds
                    : 1200f;

                float tickVol = remaining < 45f ? 0.35f : 0.12f;
                PlaySoundOneShot(_tickTockState ? _clipClockTick : _clipClockTock, tickVol * sfxVolume);
            }
        }

        private void PlaySoundOneShot(AudioClip clip, float volumeScale = 1.0f)
        {
            if (clip == null || sfxSource == null) return;
            float finalVol = volumeScale * masterVolume;
            sfxSource.PlayOneShot(clip, finalVol);
        }

        public void PlayFootstep(bool isSprinting, bool isCarpet)
        {
            PlayFootstep(isSprinting, isCarpet ? FootstepSurface.Carpet : FootstepSurface.Wood);
        }

        public void PlayFootstep(bool isSprinting, FootstepSurface surface)
        {
            AudioClip clip = surface switch
            {
                FootstepSurface.Carpet => _clipFootstepCarpet,
                FootstepSurface.Marble => isSprinting ? _clipFootstepMarbleSprint : _clipFootstepMarble,
                FootstepSurface.Slate => isSprinting ? _clipFootstepSlateSprint : _clipFootstepSlate,
                _ => isSprinting ? _clipFootstepSprint : _clipFootstepWood
            };
            if (clip == null) return;
            float baseVol = surface == FootstepSurface.Carpet ? 0.24f : (isSprinting ? 0.46f : 0.32f);
            float vol = baseVol * UnityEngine.Random.Range(0.88f, 1.06f) * sfxVolume * masterVolume;
            if (_footstepSource != null)
            {
                _footstepSource.pitch = UnityEngine.Random.Range(0.92f, 1.09f);
                _footstepSource.PlayOneShot(clip, vol);
            }
            else
            {
                PlaySoundOneShot(clip, vol);
            }
        }

        public void PlayElevatorChime()
        {
            PlaySoundOneShot(_clipElevatorChime != null ? _clipElevatorChime : _clipEvidenceChime, 0.72f * sfxVolume);
        }

        public void PlayElevatorDoorSlide()
        {
            PlaySoundOneShot(_clipElevatorDoorSlide, 0.48f * sfxVolume);
        }

        public void PlayElevatorDoorOpen()
        {
            PlaySoundOneShot(_clipElevatorDoorOpen != null ? _clipElevatorDoorOpen : _clipElevatorDoorSlide, 0.56f * sfxVolume);
        }

        public void PlayElevatorDoorClose()
        {
            PlaySoundOneShot(_clipElevatorDoorClose != null ? _clipElevatorDoorClose : _clipElevatorDoorSlide, 0.58f * sfxVolume);
        }

        public void PlayElevatorButtonClick()
        {
            PlaySoundOneShot(_clipElevatorButtonClick != null ? _clipElevatorButtonClick : _clipLockClick, 0.65f * sfxVolume);
        }

        public void PlayElevatorRelayClunk()
        {
            PlaySoundOneShot(_clipElevatorRelayClunk != null ? _clipElevatorRelayClunk : _clipLockClick, 0.55f * sfxVolume);
        }

        public void PlayElevatorBrakeStop()
        {
            PlaySoundOneShot(_clipElevatorBrakeStop, 0.52f * sfxVolume);
        }

        public static void AttachSpatialAmbientLoop(GameObject target, AudioClip clip, float volume, float minDist = 1.2f, float maxDist = 9.5f)
        {
            if (target == null || clip == null) return;
            var src = target.GetComponent<AudioSource>();
            if (src == null) src = target.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = true;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.volume = volume;
            src.dopplerLevel = 0f;
            if (Instance != null && Instance.AmbienceMixerGroup != null)
            {
                src.outputAudioMixerGroup = Instance.AmbienceMixerGroup;
            }
            if (Application.isPlaying) src.Play();
        }

        public void PlayClockChime()
        {
            PlaySoundOneShot(_clipBellChime, 0.90f * sfxVolume);
        }

        public void PlayPaperRustle()
        {
            PlaySoundOneShot(_clipPaperRustle, 0.50f * sfxVolume);
        }

        public void PlayEvidenceDiscovery()
        {
            PlaySoundOneShot(_clipEvidenceChime, 0.85f * sfxVolume);
        }

        public void PlayDoorCreak()
        {
            PlaySoundOneShot(_clipDoorCreak, 0.60f * sfxVolume);
        }

        public void PlayDoorLatchClose()
        {
            PlaySoundOneShot(_clipDoorLatchClose != null ? _clipDoorLatchClose : _clipLockClick, 0.62f * sfxVolume);
        }

        public void PlayLockedDoorRattle()
        {
            PlaySoundOneShot(_clipLockedDoorRattle != null ? _clipLockedDoorRattle : _clipLockClick, 0.68f * sfxVolume);
        }

        public void PlayDoorKnock()
        {
            PlaySoundOneShot(_clipDoorKnock != null ? _clipDoorKnock : _clipLockClick, 0.78f * sfxVolume);
        }

        public void PlayLampSwitch()
        {
            PlaySoundOneShot(_clipLampSwitch != null ? _clipLampSwitch : _clipLockClick, 0.56f * sfxVolume);
        }

        public void PlayDrawerSlide(bool opening)
        {
            AudioClip clip = opening ? _clipDrawerOpen : _clipDrawerClose;
            PlaySoundOneShot(clip != null ? clip : _clipPaperRustle, 0.58f * sfxVolume);
        }

        public void PlayServiceBell()
        {
            PlaySoundOneShot(_clipServiceBell != null ? _clipServiceBell : _clipBellChime, 0.78f * sfxVolume);
        }

        public void PlayFlashlightClick()
        {
            PlaySoundOneShot(_clipFlashlightClick != null ? _clipFlashlightClick : _clipLockClick, 0.55f * sfxVolume);
        }

        public void PlayPocketWatchOpen()
        {
            PlaySoundOneShot(_clipPocketWatchOpen != null ? _clipPocketWatchOpen : _clipLockClick, 0.54f * sfxVolume);
        }

        public void PlayLockClick()
        {
            PlaySoundOneShot(_clipLockClick, 0.70f * sfxVolume);
        }

        public void PlayVictory()
        {
            if (musicSource != null && _clipVictory != null)
            {
                _musicOverridden = true;
                musicSource.Stop();
                musicSource.loop = false;
                musicSource.clip = _clipVictory;
                musicSource.volume = musicVolume * masterVolume;
                musicSource.Play();
            }
        }

        public void PlayDefeat()
        {
            if (musicSource != null && _clipDefeat != null)
            {
                _musicOverridden = true;
                musicSource.Stop();
                musicSource.loop = false;
                musicSource.clip = _clipDefeat;
                musicSource.volume = musicVolume * masterVolume;
                musicSource.Play();
            }
        }

        public void PlayLoopRewind()
        {
            PlaySoundOneShot(_clipLoopRewind, 0.85f * sfxVolume);
        }

        public void SetTickingEnabled(bool enabled)
        {
            _isTickingActive = enabled;
        }

        public void OnLoopReset()
        {
            PlayLoopRewind();
            if (_resetChimeRoutine != null) StopCoroutine(_resetChimeRoutine);
            _resetChimeRoutine = StartCoroutine(DelayedClockChimeRoutine(0.35f));
        }

        private System.Collections.IEnumerator DelayedClockChimeRoutine(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            PlayClockChime();
            _resetChimeRoutine = null;
        }
    }
}
