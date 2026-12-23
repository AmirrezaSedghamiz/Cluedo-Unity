using System;
using UnityEngine;

namespace TomorrowsCrime.Audio
{
    /// <summary>
    /// Generates high-fidelity procedural PCM AudioClips at runtime using mathematical waveform synthesis.
    /// Eliminates external asset dependencies and guarantees immediate, crisp audio feedback
    /// for footsteps, clock chimes, paper rustles, clue discoveries, door interactions, and case resolutions.
    /// </summary>
    public static class ProceduralAudioEngine
    {
        private const int SampleRate = 44100;

        /// <summary>
        /// Generates a muffled low-frequency footstep thud on floor.
        /// </summary>
        public static AudioClip CreateFootstepClip(bool isSprinting, bool isCarpet)
        {
            float duration = 0.12f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            float baseFreq = isCarpet ? 65f : (isSprinting ? 95f : 80f);
            var rng = new System.Random();

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 35f); // Fast decay

                // Low thud frequency with slight pitch drop
                float freq = Mathf.Lerp(baseFreq * 1.3f, baseFreq * 0.7f, t / duration);
                float sinWave = Mathf.Sin(2f * Mathf.PI * freq * t);

                // Subtle surface texture noise
                float noise = ((float)rng.NextDouble() * 2f - 1f) * (isCarpet ? 0.05f : 0.18f);

                samples[i] = (sinWave * 0.85f + noise * 0.15f) * env * 0.6f;
            }

            var clip = AudioClip.Create(isCarpet ? "Footstep_Carpet" : "Footstep_Hardwood", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a rhythmic antique clock tick-tock sound.
        /// </summary>
        public static AudioClip CreateClockTickClip(bool isTock)
        {
            float duration = 0.045f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            float freq = isTock ? 980f : 1250f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 90f); // Very snappy transient
                float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * (freq * 1.8f) * t) * 0.3f;
                samples[i] = wave * env * 0.35f;
            }

            var clip = AudioClip.Create(isTock ? "Clock_Tock" : "Clock_Tick", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a deep resonant grandfather clock bell chime (Midnight Chime).
        /// Fundamental 220Hz (A3) with harmonic overtones and long exponential decay.
        /// </summary>
        public static AudioClip CreateMidnightBellChime()
        {
            float duration = 3.2f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            float f0 = 220f; // A3

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 1.2f);
                float strike = Mathf.Exp(-t * 25f); // Initial hammer strike transient

                float h1 = Mathf.Sin(2f * Mathf.PI * f0 * t) * 0.50f;
                float h2 = Mathf.Sin(2f * Mathf.PI * (f0 * 2.02f) * t) * 0.25f;
                float h3 = Mathf.Sin(2f * Mathf.PI * (f0 * 3.01f) * t) * 0.15f;
                float h4 = Mathf.Sin(2f * Mathf.PI * (f0 * 4.25f) * t) * 0.10f;

                samples[i] = ((h1 + h2 + h3 + h4) * env + strike * 0.4f) * 0.65f;
            }

            var clip = AudioClip.Create("Bell_MidnightChime", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a tactile paper rustle sound when opening or turning notebook/dossier pages.
        /// </summary>
        public static AudioClip CreatePaperRustleClip()
        {
            float duration = 0.22f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            var rng = new System.Random();
            float lastVal = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.PI * (t / duration)); // Smooth bell envelope

                // Filtered brown noise for paper friction
                float white = (float)rng.NextDouble() * 2f - 1f;
                lastVal = (lastVal + (0.15f * white)) / 1.15f;

                samples[i] = lastVal * env * 0.45f;
            }

            var clip = AudioClip.Create("Paper_Rustle", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a shimmering crystal/brass evidence discovery chime (Ascending major triad).
        /// </summary>
        public static AudioClip CreateEvidenceDiscoveryChime()
        {
            float duration = 0.9f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            // C5 (523.25Hz), E5 (659.25Hz), G5 (783.99Hz), C6 (1046.5Hz)
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            float noteDuration = 0.15f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float mixedSample = 0f;

                for (int n = 0; n < notes.Length; n++)
                {
                    float noteStart = n * noteDuration;
                    if (t >= noteStart)
                    {
                        float noteT = t - noteStart;
                        float env = Mathf.Exp(-noteT * 3.5f);
                        float vibrato = Mathf.Sin(2f * Mathf.PI * 6f * noteT) * 0.015f;
                        float freq = notes[n] * (1f + vibrato);

                        float wave = Mathf.Sin(2f * Mathf.PI * freq * noteT) * 0.7f
                                   + Mathf.Sin(2f * Mathf.PI * freq * 2f * noteT) * 0.25f
                                   + Mathf.Sin(2f * Mathf.PI * freq * 3f * noteT) * 0.05f;

                        mixedSample += wave * env * 0.25f;
                    }
                }

                samples[i] = Mathf.Clamp(mixedSample, -1f, 1f);
            }

            var clip = AudioClip.Create("Evidence_Discovery_Chime", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a mechanical door creak and latch unlock sound.
        /// </summary>
        public static AudioClip CreateDoorCreakClip()
        {
            float duration = 0.45f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.PI * (t / duration));

                // Wood friction squeak: frequency modulation
                float creakFreq = 340f + Mathf.Sin(2f * Mathf.PI * 18f * t) * 80f;
                float creak = Mathf.Sin(2f * Mathf.PI * creakFreq * t) * 0.4f;

                // Latch click at end
                float latchT = t - 0.38f;
                float latch = 0f;
                if (latchT > 0f)
                {
                    latch = Mathf.Sin(2f * Mathf.PI * 1200f * latchT) * Mathf.Exp(-latchT * 90f) * 0.5f;
                }

                samples[i] = (creak * env + latch) * 0.4f;
            }

            var clip = AudioClip.Create("Door_Creak", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a metallic keycard / lock mechanism click.
        /// </summary>
        public static AudioClip CreateLockClickClip()
        {
            float duration = 0.12f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float click1 = Mathf.Sin(2f * Mathf.PI * 1400f * t) * Mathf.Exp(-t * 80f);
                float click2 = 0f;
                if (t > 0.04f)
                {
                    float t2 = t - 0.04f;
                    click2 = Mathf.Sin(2f * Mathf.PI * 2100f * t2) * Mathf.Exp(-t2 * 100f);
                }

                samples[i] = (click1 * 0.5f + click2 * 0.5f) * 0.4f;
            }

            var clip = AudioClip.Create("Lock_Click", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a dramatic triumphant brass stinger for correctly solving the murder mystery!
        /// </summary>
        public static AudioClip CreateVictoryStinger()
        {
            float duration = 3.0f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            // Grand brass organ chord: C4 (261.63), G4 (392.00), C5 (523.25), E5 (659.25), G5 (783.99)
            float[] freqs = { 261.63f, 392.00f, 523.25f, 659.25f, 783.99f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(t / 0.15f) * Mathf.Exp(-t * 0.75f); // Swell into sustained decay

                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float wave = Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * 0.4f
                               + Mathf.Sin(2f * Mathf.PI * freqs[f] * 2f * t) * 0.2f
                               + Mathf.Sin(2f * Mathf.PI * freqs[f] * 3f * t) * 0.08f;
                    sum += wave;
                }

                samples[i] = (sum / freqs.Length) * env * 0.75f;
            }

            var clip = AudioClip.Create("Music_Victory_Stinger", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a dissonant ominous minor chord stinger when an accusation is incorrect.
        /// </summary>
        public static AudioClip CreateDefeatStinger()
        {
            float duration = 2.4f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            // Low dissonant minor second cluster: 110Hz (A2), 116.54Hz (Bb2), 164.81Hz (E3)
            float[] freqs = { 110f, 116.54f, 164.81f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 1.1f);

                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float wave = Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
                    sum += wave;
                }

                samples[i] = (sum / freqs.Length) * env * 0.65f;
            }

            var clip = AudioClip.Create("Music_Defeat_Stinger", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a whooshing reverse time-warp sweep when the 5-minute loop turns over.
        /// </summary>
        public static AudioClip CreateLoopRewindSweep()
        {
            float duration = 1.4f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float normT = t / duration;

                // Rising exponential sweep (reverse time perception)
                float freq = Mathf.Lerp(120f, 1600f, normT * normT);
                float env = Mathf.Sin(Mathf.PI * normT);

                float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f
                           + Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t) * 0.4f;

                samples[i] = wave * env * 0.55f;
            }

            var clip = AudioClip.Create("Loop_Rewind_Sweep", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a seamless 3.5-second cozy hearth fireplace crackle & low warm roar loop (mono for 3D spatialization).
        /// </summary>
        public static AudioClip CreateFireplaceCrackleLoop()
        {
            float duration = 3.5f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(1928);
            float lp = 0f;
            float popEnv = 0f;
            float popFreq = 1800f;
            float popPhase = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.965f + white * 0.035f; // warm low flame rumble

                // Random sparse crisp wood pops
                if (rng.NextDouble() < 0.00045)
                {
                    popEnv = 0.45f + (float)rng.NextDouble() * 0.45f;
                    popFreq = 1100f + (float)rng.NextDouble() * 2400f;
                    popPhase = 0f;
                }
                float pop = 0f;
                if (popEnv > 0.001f)
                {
                    popPhase += 2f * Mathf.PI * popFreq / SampleRate;
                    pop = (Mathf.Sin(popPhase) * 0.5f + white * 0.5f) * popEnv;
                    popEnv *= 0.992f;
                }

                // Gentle crossfade window edges for click-free looping
                float edge = Mathf.Min(1f, Mathf.Min(t / 0.12f, (duration - t) / 0.12f));
                samples[i] = Mathf.Clamp((lp * 2.4f + pop * 0.55f) * edge * 0.55f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Ambience_FireplaceCrackle", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a subtle 4.5-second London midnight rain-against-glass ambient room-tone bed.
        /// </summary>
        public static AudioClip CreateRainAmbienceLoop()
        {
            float duration = 4.5f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(1929);
            float b0 = 0f, b1 = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                b0 = b0 * 0.92f + white * 0.08f;
                b1 = b1 * 0.985f + b0 * 0.015f;
                float swell = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * (t / duration) * 2f);
                float edge = Mathf.Min(1f, Mathf.Min(t / 0.25f, (duration - t) / 0.25f));
                samples[i] = Mathf.Clamp((b0 * 0.45f + b1 * 0.85f) * swell * edge * 0.30f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("Ambience_LondonNightRain", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a classic warm brass 1928 hotel elevator arrival bell (D5 -> A5 soft harmonic ring).
        /// </summary>
        public static AudioClip CreateElevatorChime()
        {
            float duration = 1.6f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                // First soft brass tone D5 (587.33 Hz)
                float e1 = Mathf.Exp(-t * 2.8f);
                s += (Mathf.Sin(2f * Mathf.PI * 587.33f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 1174.66f * t) * 0.2f) * e1;
                // Second chime A5 (880 Hz) slightly delayed
                if (t > 0.18f)
                {
                    float t2 = t - 0.18f;
                    float e2 = Mathf.Exp(-t2 * 2.4f);
                    s += (Mathf.Sin(2f * Mathf.PI * 880.0f * t2) * 0.75f + Mathf.Sin(2f * Mathf.PI * 1760.0f * t2) * 0.18f) * e2;
                }
                samples[i] = Mathf.Clamp(s * 0.45f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Elevator_ArrivalChime", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a smooth 0.55s brass scissor-gate sliding track sound (open/close).
        /// </summary>
        public static AudioClip CreateElevatorDoorSlideClip()
        {
            float duration = 0.55f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(1930);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(Mathf.PI * u);
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.88f + white * 0.12f;
                float roller = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 75f, u) * t) * 0.25f;
                float latch = u > 0.88f ? Mathf.Exp(-(u - 0.88f) * 65f) * Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.35f : 0f;
                samples[i] = Mathf.Clamp((lp * 0.55f + roller) * env * 0.5f + latch, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("Elevator_DoorSlide", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a tactile brass push-button click for the 1928 elevator control panel.
        /// </summary>
        public static AudioClip CreateElevatorButtonClickClip()
        {
            float duration = 0.085f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float press = Mathf.Sin(2f * Mathf.PI * 1650f * t) * Mathf.Exp(-t * 140f) * 0.45f
                            + Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 95f) * 0.40f;
                float release = 0f;
                if (t > 0.042f)
                {
                    float t2 = t - 0.042f;
                    release = Mathf.Sin(2f * Mathf.PI * 2200f * t2) * Mathf.Exp(-t2 * 160f) * 0.25f;
                }
                samples[i] = Mathf.Clamp((press + release) * 0.72f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Elevator_ButtonClick", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a heavy electromechanical solenoid relay clunk when elevator engages drive motor.
        /// </summary>
        public static AudioClip CreateElevatorRelayClunkClip()
        {
            float duration = 0.22f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(192801);

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 55f, t / duration) * t) * Mathf.Exp(-t * 28f);
                float snap = Mathf.Sin(2f * Mathf.PI * 820f * t) * Mathf.Exp(-t * 85f) * 0.35f;
                float grit = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f) * 0.22f;
                samples[i] = Mathf.Clamp((thud * 0.70f + snap + grit) * 0.65f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Elevator_RelayClunk", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a smooth pneumatic brass door opening slide with track roller resonance.
        /// </summary>
        public static AudioClip CreateElevatorDoorOpenClip()
        {
            float duration = 0.78f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(193001);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(Mathf.PI * u);
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.90f + white * 0.10f;
                float roller = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 132f, u) * t) * 0.22f;
                float stopCushion = u > 0.90f ? Mathf.Exp(-(u - 0.90f) * 48f) * Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.30f : 0f;
                samples[i] = Mathf.Clamp((lp * 0.65f + roller) * env * 0.50f + stopCushion, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("Elevator_DoorOpen", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a weighted biparting elevator door close slide ending in a crisp mechanical latch lock.
        /// </summary>
        public static AudioClip CreateElevatorDoorCloseClip()
        {
            float duration = 0.80f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(193002);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = u < 0.86f ? Mathf.Sin(Mathf.PI * (u / 0.86f)) : 0f;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.88f + white * 0.12f;
                float roller = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(125f, 76f, u) * t) * 0.24f;
                float latch = 0f;
                if (u >= 0.85f)
                {
                    float tl = t - 0.85f * duration;
                    latch = Mathf.Sin(2f * Mathf.PI * 140f * tl) * Mathf.Exp(-tl * 42f) * 0.52f
                          + Mathf.Sin(2f * Mathf.PI * 690f * tl) * Mathf.Exp(-tl * 90f) * 0.30f;
                }
                samples[i] = Mathf.Clamp((lp * 0.58f + roller) * env * 0.52f + latch, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create("Elevator_DoorClose", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a gentle traction brake leveling sigh as the cabin aligns with a floor landing.
        /// </summary>
        public static AudioClip CreateElevatorBrakeStopClip()
        {
            float duration = 0.48f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(193003);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Exp(-u * 1.4f);
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.94f + white * 0.06f;
                float whine = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(160f, 52f, u * u) * t) * 0.25f;
                float settle = u > 0.72f ? Mathf.Sin(2f * Mathf.PI * 82f * (t - 0.72f * duration)) * Mathf.Exp(-(t - 0.72f * duration) * 28f) * 0.42f : 0f;
                samples[i] = Mathf.Clamp((lp * 0.48f + whine) * env * 0.58f + settle, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("Elevator_BrakeStop", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a warm 2.4s low-frequency traction motor hum loop for the 1928 hotel elevator.
        /// </summary>
        public static AudioClip CreateElevatorMotorHumLoop()
        {
            float duration = 2.4f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float hum = Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.45f
                          + Mathf.Sin(2f * Mathf.PI * 124f * t) * 0.22f
                          + Mathf.Sin(2f * Mathf.PI * 186f * t) * 0.08f;
                float pulse = 0.88f + 0.12f * Mathf.Sin(2f * Mathf.PI * (t / duration) * 4f);
                samples[i] = Mathf.Clamp(hum * pulse * 0.28f, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("Elevator_MotorHum", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a crisp hard-sole dress shoe footstep on polished marble with subtle high ring decay.
        /// </summary>
        public static AudioClip CreateFootstepMarbleClip(bool isSprinting)
        {
            float duration = 0.15f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(isSprinting ? 2104 : 2101);

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float clickEnv = Mathf.Exp(-t * 95f);
                float ringEnv = Mathf.Exp(-t * 28f);
                float heel = Mathf.Sin(2f * Mathf.PI * (isSprinting ? 185f : 145f) * t) * Mathf.Exp(-t * 48f);
                float stoneClick = (Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.4f + Mathf.Sin(2f * Mathf.PI * 2920f * t) * 0.22f) * ringEnv;
                float grit = ((float)rng.NextDouble() * 2f - 1f) * 0.32f * clickEnv;
                samples[i] = Mathf.Clamp((heel * 0.45f + stoneClick * 0.30f + grit) * (isSprinting ? 0.65f : 0.48f), -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(isSprinting ? "Footstep_Marble_Sprint" : "Footstep_Marble", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a solid muted stone/slate footstep for kitchen, utility, and terrace floors.
        /// </summary>
        public static AudioClip CreateFootstepSlateClip(bool isSprinting)
        {
            float duration = 0.13f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(isSprinting ? 2208 : 2203);

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 42f);
                float thud = Mathf.Sin(2f * Mathf.PI * (isSprinting ? 112f : 88f) * t) * env;
                float scrape = ((float)rng.NextDouble() * 2f - 1f) * 0.28f * Mathf.Exp(-t * 68f);
                samples[i] = Mathf.Clamp((thud * 0.72f + scrape) * (isSprinting ? 0.62f : 0.46f), -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(isSprinting ? "Footstep_Slate_Sprint" : "Footstep_Slate", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Synthesizes a subtle, atmospheric 28-second seamless 1928 noir detective underscore
        /// (Dm9 -> G13 -> Bbmaj7 -> A7b9 felt piano chords, warm muted upright-bass pedal,
        /// delicate cello pad, and soft seamless boundary crossfade).
        /// </summary>
        public static AudioClip CreateNoirDetectiveMusicLoop()
        {
            const int musicRate = 22050;
            const float duration = 28.0f;
            int totalSamples = (int)(musicRate * duration);
            float[] buf = new float[totalSamples];

            // 4 bars x 7s each: moody late-night minor-9th jazz noir progression
            float[][] chords =
            {
                new[] { 146.83f, 220.00f, 261.63f, 329.63f, 349.23f }, // Dm9
                new[] { 196.00f, 246.94f, 293.66f, 349.23f, 392.00f }, // G13
                new[] { 116.54f, 174.61f, 220.00f, 261.63f, 293.66f }, // Bbmaj7
                new[] { 110.00f, 164.81f, 207.65f, 233.08f, 329.63f }  // A7b9
            };
            float[] bassRoots = { 73.42f, 98.00f, 58.27f, 55.00f }; // D2, G2, Bb1, A1
            float[] melodyNotes = { 523.25f, 440.00f, 392.00f, 349.23f, 329.63f, 293.66f, 349.23f, 415.30f };
            float[] melodyTimes = { 1.4f, 4.2f, 8.2f, 11.6f, 15.2f, 18.8f, 22.0f, 25.0f };

            float barLen = 7.0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / musicRate;
                int bar = Mathf.Clamp((int)(t / barLen), 0, 3);
                float bt = t - bar * barLen;

                // 1. Warm felt-piano/Rhodes chord strike with slow breathing pad tail
                float chordEnv = Mathf.Min(1f, bt / 0.16f) * Mathf.Exp(-bt * 0.42f);
                float padEnv = Mathf.Sin(Mathf.PI * Mathf.Clamp01(bt / barLen));
                float sample = 0f;
                float[] ch = chords[bar];
                for (int n = 0; n < ch.Length; n++)
                {
                    float f = ch[n];
                    float trem = 0.90f + 0.10f * Mathf.Sin(2f * Mathf.PI * 0.35f * t + n);
                    sample += (Mathf.Sin(2f * Mathf.PI * f * t) * 0.72f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.14f)
                              * (chordEnv * 0.11f + padEnv * 0.045f) * trem;
                }

                // 2. Deep muted upright-bass/cello pedal tone
                float bf = bassRoots[bar];
                float bassEnv = Mathf.Min(1f, bt / 0.12f) * Mathf.Exp(-bt * 0.55f);
                sample += (Mathf.Sin(2f * Mathf.PI * bf * t) * 0.80f + Mathf.Sin(2f * Mathf.PI * bf * 2f * t) * 0.20f) * bassEnv * 0.22f;

                // 3. Sparse wistful solo felt-piano melody notes
                for (int m = 0; m < melodyNotes.Length; m++)
                {
                    float mt = t - melodyTimes[m];
                    if (mt >= 0f && mt < 3.4f)
                    {
                        float menv = Mathf.Min(1f, mt / 0.035f) * Mathf.Exp(-mt * 1.15f);
                        float mf = melodyNotes[m];
                        float detune = mf * 1.0018f;
                        sample += (Mathf.Sin(2f * Mathf.PI * mf * mt) * 0.65f + Mathf.Sin(2f * Mathf.PI * detune * mt) * 0.22f
                                 + Mathf.Sin(2f * Mathf.PI * mf * 2f * mt) * 0.08f) * menv * 0.11f;
                    }
                }

                buf[i] = Mathf.Clamp(sample, -0.85f, 0.85f);
            }

            // Smooth 1.2s cosine crossfade across loop seam for zero click or obvious jump
            int fadeLen = (int)(musicRate * 1.2f);
            for (int i = 0; i < fadeLen; i++)
            {
                float w = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (i / (float)fadeLen));
                buf[i] = buf[i] * w + buf[totalSamples - fadeLen + i] * (1f - w);
            }

            var clip = AudioClip.Create("Music_NoirDetective_Loop", totalSamples, 1, musicRate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        /// <summary>
        /// Generates a realistic heavy oak door closing thump followed by a crisp brass latch snap.
        /// </summary>
        public static AudioClip CreateDoorLatchCloseClip()
        {
            float duration = 0.28f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(192811);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.85f + white * 0.15f;

                // Heavy oak frame impact at t = 0
                float woodThud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 48f, Mathf.Min(1f, t * 7f)) * t) * Mathf.Exp(-t * 24f) * 0.65f
                               + lp * Mathf.Exp(-t * 38f) * 0.30f;

                // Crisp brass latch bolt clicking into strike plate at t = 0.065s
                float latch = 0f;
                if (t > 0.065f)
                {
                    float tl = t - 0.065f;
                    latch = Mathf.Sin(2f * Mathf.PI * 1950f * tl) * Mathf.Exp(-tl * 130f) * 0.34f
                          + Mathf.Sin(2f * Mathf.PI * 840f * tl) * Mathf.Exp(-tl * 95f) * 0.25f;
                }

                samples[i] = Mathf.Clamp((woodThud + latch) * 0.78f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Door_LatchClose", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a metallic brass doorknob rattling twice against a locked deadbolt.
        /// </summary>
        public static AudioClip CreateLockedDoorRattleClip()
        {
            float duration = 0.36f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(192812);

            float[] hits = { 0.0f, 0.095f, 0.19f };
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float acc = 0f;
                foreach (float h in hits)
                {
                    if (t >= h)
                    {
                        float dt = t - h;
                        float metal = Mathf.Sin(2f * Mathf.PI * 1420f * dt) * Mathf.Exp(-dt * 95f) * 0.36f
                                    + Mathf.Sin(2f * Mathf.PI * 610f * dt) * Mathf.Exp(-dt * 70f) * 0.34f;
                        float wood = Mathf.Sin(2f * Mathf.PI * 135f * dt) * Mathf.Exp(-dt * 42f) * 0.38f;
                        float grit = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-dt * 120f) * 0.14f;
                        acc += metal + wood + grit;
                    }
                }
                samples[i] = Mathf.Clamp(acc * 0.72f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Door_LockedRattle", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates an authentic 3-rap wooden knuckle knock on a solid hotel suite door.
        /// </summary>
        public static AudioClip CreateDoorKnockClip()
        {
            float duration = 0.62f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(192813);

            float[] knocks = { 0.02f, 0.19f, 0.36f };
            float[] gains = { 0.92f, 1.0f, 0.86f };
            float[] pitches = { 195f, 208f, 190f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float acc = 0f;
                for (int k = 0; k < knocks.Length; k++)
                {
                    float dt = t - knocks[k];
                    if (dt >= 0f && dt < 0.18f)
                    {
                        float f0 = pitches[k];
                        float body = Mathf.Sin(2f * Mathf.PI * f0 * dt) * Mathf.Exp(-dt * 34f) * 0.58f
                                   + Mathf.Sin(2f * Mathf.PI * (f0 * 2.15f) * dt) * Mathf.Exp(-dt * 52f) * 0.28f
                                   + Mathf.Sin(2f * Mathf.PI * (f0 * 3.7f) * dt) * Mathf.Exp(-dt * 85f) * 0.14f;
                        float tap = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-dt * 180f) * 0.22f;
                        acc += (body + tap) * gains[k];
                    }
                }
                samples[i] = Mathf.Clamp(acc * 0.85f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Door_WoodKnock", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a tactile brass toggle / pull-chain click for banker lamps and desk lights.
        /// </summary>
        public static AudioClip CreateLampSwitchClip()
        {
            float duration = 0.09f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float snap1 = Mathf.Sin(2f * Mathf.PI * 2600f * t) * Mathf.Exp(-t * 210f) * 0.55f
                            + Mathf.Sin(2f * Mathf.PI * 980f * t) * Mathf.Exp(-t * 140f) * 0.35f;
                float snap2 = t > 0.022f
                    ? Mathf.Sin(2f * Mathf.PI * 3400f * (t - 0.022f)) * Mathf.Exp(-(t - 0.022f) * 240f) * 0.38f
                    : 0f;
                samples[i] = Mathf.Clamp((snap1 + snap2) * 0.72f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Lamp_SwitchClick", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a wooden desk/nightstand drawer sliding along rails with realistic friction and stop thud.
        /// </summary>
        public static AudioClip CreateDrawerSlideClip(bool opening)
        {
            float duration = 0.38f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];
            var rng = new System.Random(opening ? 192814 : 192815);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp1 = lp1 * 0.86f + white * 0.14f;
                lp2 = lp2 * 0.94f + lp1 * 0.06f;
                float band = lp1 - lp2 * 0.7f;

                float slideEnv = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / 0.88f));
                float woodRes = Mathf.Sin(2f * Mathf.PI * (opening ? Mathf.Lerp(155f, 195f, u) : Mathf.Lerp(185f, 130f, u)) * t) * 0.18f;
                float stopThud = 0f;
                if (u > 0.82f)
                {
                    float ts = t - 0.82f * duration;
                    float thudGain = opening ? 0.30f : 0.58f;
                    stopThud = Mathf.Sin(2f * Mathf.PI * 108f * ts) * Mathf.Exp(-ts * 42f) * thudGain;
                }

                samples[i] = Mathf.Clamp((band * 0.85f + woodRes) * slideEnv * 0.55f + stopThud, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(opening ? "Drawer_Open" : "Drawer_Close", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a shimmering 1928 Art Deco brass hotel reception counter service bell ("DING!").
        /// </summary>
        public static AudioClip CreateServiceBellClip()
        {
            float duration = 1.65f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            float[] freqs = { 2180f, 4390f, 6510f, 3240f, 1090f };
            float[] decays = { 2.4f, 4.2f, 6.8f, 3.6f, 2.9f };
            float[] amps = { 0.48f, 0.24f, 0.11f, 0.16f, 0.18f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float attack = Mathf.Min(1f, t / 0.004f);
                float strike = Mathf.Sin(2f * Mathf.PI * 5200f * t) * Mathf.Exp(-t * 160f) * 0.28f;
                float ring = 0f;
                for (int h = 0; h < freqs.Length; h++)
                {
                    ring += Mathf.Sin(2f * Mathf.PI * freqs[h] * t) * Mathf.Exp(-t * decays[h]) * amps[h];
                }
                samples[i] = Mathf.Clamp((strike + ring) * attack * 0.72f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Reception_ServiceBell", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a crisp vintage brass torch slide-switch click.
        /// </summary>
        public static AudioClip CreateFlashlightClickClip()
        {
            float duration = 0.085f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float click = Mathf.Sin(2f * Mathf.PI * 1850f * t) * Mathf.Exp(-t * 170f) * 0.48f
                            + Mathf.Sin(2f * Mathf.PI * 580f * t) * Mathf.Exp(-t * 110f) * 0.42f;
                float spring = t > 0.025f
                    ? Mathf.Sin(2f * Mathf.PI * 2900f * (t - 0.025f)) * Mathf.Exp(-(t - 0.025f) * 210f) * 0.30f
                    : 0f;
                samples[i] = Mathf.Clamp((click + spring) * 0.75f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Detective_FlashlightClick", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Generates a delicate spring-hinged brass pocket watch lid snap with faint escapement tick.
        /// </summary>
        public static AudioClip CreatePocketWatchOpenClip()
        {
            float duration = 0.32f;
            int totalSamples = (int)(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float lidSnap = Mathf.Sin(2f * Mathf.PI * 3100f * t) * Mathf.Exp(-t * 145f) * 0.42f
                              + Mathf.Sin(2f * Mathf.PI * 1680f * t) * Mathf.Exp(-t * 85f) * 0.25f;
                float chime = Mathf.Sin(2f * Mathf.PI * 4650f * t) * Mathf.Exp(-t * 24f) * 0.12f;
                float tick = t > 0.16f
                    ? Mathf.Sin(2f * Mathf.PI * 3900f * (t - 0.16f)) * Mathf.Exp(-(t - 0.16f) * 260f) * 0.22f
                    : 0f;
                samples[i] = Mathf.Clamp((lidSnap + chime + tick) * 0.72f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create("Detective_PocketWatchOpen", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
