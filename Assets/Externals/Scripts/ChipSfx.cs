using System.Collections.Generic;
using UnityEngine;

namespace FourCore
{
    // Small chiptune UI sounds (square/pulse waves) synthesized at runtime to match the dot art.
    // Like the rest of 4CORE's audio there are no sound files; clips are built once and cached.
    public static class ChipSfx
    {
        public enum Sound { RewardOpen, CardHover, CardSelect, PauseOpen, PauseClose, BossShieldHit }

        private const int Rate = 44100;
        private static readonly Dictionary<(Sound, int), AudioClip> Clips = new();
        private static AudioSource source;
        private static float renderPitch = 1f;

        // pitch scales every note's frequency (0.84 is about three semitones down). Each pitch gets its own
        // rendered clip, so overlapping one-shots never retune each other the way AudioSource.pitch would.
        public static void Play(Sound sound, float volume = 1f, float pitch = 1f)
        {
            if (source == null)
            {
                GameObject host = new("Chip SFX") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(host);
                source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
            }
            var key = (sound, Mathf.RoundToInt(Mathf.Max(0.1f, pitch) * 100f));
            if (!Clips.TryGetValue(key, out AudioClip clip) || clip == null)
            {
                renderPitch = key.Item2 / 100f;
                Clips[key] = clip = Build(sound);
                renderPitch = 1f;
            }
            source.PlayOneShot(clip, volume);
        }

        private static AudioClip Build(Sound sound) => sound switch
        {
            // Rising arpeggio with a sparkle on top: the stage-clear "level up" jingle.
            Sound.RewardOpen => Render("Chip reward open", 0.62f, 0.32f, new[]
            {
                N(0.00f, 0.09f, 72, 0.25f), N(0.07f, 0.09f, 76, 0.25f), N(0.14f, 0.09f, 79, 0.25f),
                N(0.21f, 0.34f, 84, 0.25f), N(0.21f, 0.34f, 60, 0.5f, 0.55f), N(0.30f, 0.22f, 91, 0.125f, 0.35f),
            }),
            // A tiny, high blip so moving across cards stays light.
            Sound.CardHover => Render("Chip card hover", 0.07f, 0.18f, new[] { N(0f, 0.05f, 88, 0.125f), N(0.025f, 0.04f, 95, 0.125f, 0.5f) }),
            // Two-step confirm plus a short noise burst, like locking the card in.
            Sound.CardSelect => Render("Chip card select", 0.34f, 0.3f, new[]
            {
                N(0.00f, 0.07f, 79, 0.25f), N(0.06f, 0.2f, 91, 0.25f), N(0.06f, 0.2f, 67, 0.5f, 0.5f),
            }, noise: 0.06f),
            // Falling pair for pause, rising pair for resume.
            Sound.PauseOpen => Render("Chip pause", 0.2f, 0.26f, new[] { N(0f, 0.08f, 84, 0.25f), N(0.08f, 0.12f, 76, 0.25f) }),
            Sound.PauseClose => Render("Chip resume", 0.2f, 0.26f, new[] { N(0f, 0.08f, 76, 0.25f), N(0.08f, 0.12f, 84, 0.25f) }),
            // A boss slams into a placed shield: a heavy low clang falling a fifth, with a crunchy noise hit.
            Sound.BossShieldHit => Render("Chip boss shield hit", 0.42f, 0.42f, new[]
            {
                N(0.00f, 0.10f, 50, 0.5f), N(0.00f, 0.10f, 62, 0.25f, 0.5f), N(0.08f, 0.3f, 43, 0.5f), N(0.08f, 0.22f, 74, 0.125f, 0.3f),
            }, noise: 0.14f),
            _ => null
        };

        private readonly struct Note
        {
            public readonly float Start, Length, Frequency, Duty, Gain;
            public Note(float start, float length, float frequency, float duty, float gain)
            { Start = start; Length = length; Frequency = frequency; Duty = duty; Gain = gain; }
        }

        private static Note N(float start, float length, int midi, float duty, float gain = 1f) =>
            new(start, length, 440f * Mathf.Pow(2f, (midi - 69) / 12f), duty, gain);

        private static AudioClip Render(string name, float duration, float volume, Note[] notes, float noise = 0f)
        {
            int frames = Mathf.CeilToInt(duration * Rate);
            float[] samples = new float[frames];
            foreach (Note note in notes)
            {
                int start = Mathf.RoundToInt(note.Start * Rate);
                int length = Mathf.RoundToInt(note.Length * Rate);
                for (int i = 0; i < length && start + i < frames; i++)
                {
                    float t = i / (float)Rate;
                    float phase = t * note.Frequency * renderPitch % 1f;
                    float pulse = phase < note.Duty ? 1f : -1f;
                    // Fast attack, stepped decay: chip envelopes move in coarse volume steps.
                    float envelope = Mathf.Min(1f, t / 0.003f) * Mathf.Floor(Mathf.Pow(1f - i / (float)length, 1.6f) * 8f) / 8f;
                    samples[start + i] += pulse * envelope * note.Gain;
                }
            }
            if (noise > 0f)
            {
                var random = new System.Random(4);
                int length = Mathf.Min(frames, Mathf.RoundToInt(noise * Rate));
                float held = 0f;
                for (int i = 0; i < length; i++)
                {
                    if (i % 6 == 0) held = (float)random.NextDouble() * 2f - 1f;   // sample-and-hold: NES-style noise
                    samples[i] += held * 0.45f * (1f - i / (float)length);
                }
            }
            float peak = 0.001f;
            foreach (float s in samples) peak = Mathf.Max(peak, Mathf.Abs(s));
            for (int i = 0; i < frames; i++)
            {
                float fadeOut = Mathf.Clamp01((frames - 1 - i) / (Rate * 0.01f));
                samples[i] = samples[i] / peak * volume * fadeOut;
            }
            AudioClip clip = AudioClip.Create(name, frames, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
