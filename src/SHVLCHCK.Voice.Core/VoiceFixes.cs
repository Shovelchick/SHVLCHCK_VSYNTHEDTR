// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

namespace SHVLCHCK.Voice.Core;

/// <summary>The quick fixes the editor offers for a line that does not sound right.</summary>
public enum VoiceFix
{
    /// <summary>Less hiss, breath and roughness.</summary>
    ReduceStatic,

    /// <summary>Less jumpy pitch, so the voice flows.</summary>
    Smoother,

    /// <summary>Slower, with more breathing room and less noise, so the words come through.</summary>
    Clearer,

    /// <summary>A slower talker.</summary>
    Slower,

    /// <summary>A faster talker.</summary>
    Faster,
}

/// <summary>Nudges a voice's settings. Each call moves the numbers a step and keeps them in range, so it can be pressed again for more.</summary>
public static class VoiceFixes
{
    /// <summary>Applies a quick fix.</summary>
    /// <param name="profile">The voice as it is.</param>
    /// <param name="fix">What to fix.</param>
    /// <returns>The adjusted voice.</returns>
    public static VoiceProfile Apply(VoiceProfile profile, VoiceFix fix)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var formant = profile.Engine == VoiceEngine.Formant;
        var result = fix switch
        {
            VoiceFix.ReduceStatic => profile with
            {
                ConsonantHiss = profile.ConsonantHiss * 0.4f,
                NoiseFraction = profile.NoiseFraction * 0.5f,
                Jitter = profile.Jitter * 0.5f,
                VowelStrength = profile.VowelStrength + 0.1f,
                Waveform = profile.Waveform is VoiceWaveform.Sawtooth or VoiceWaveform.Square ? VoiceWaveform.Triangle : profile.Waveform,
            },
            VoiceFix.Smoother => profile with
            {
                PitchVariance = profile.PitchVariance * 0.7f,
                Glide = profile.Glide * 0.7f,
                Accent = profile.Accent * 0.8f,
                Jitter = profile.Jitter * 0.8f,
            },
            VoiceFix.Clearer => profile with
            {
                SyllableSeconds = profile.SyllableSeconds * 1.12f,
                WordGapSeconds = profile.WordGapSeconds + 0.03f,
                NoiseFraction = profile.NoiseFraction * 0.7f,
                VowelStrength = profile.VowelStrength + (formant ? 0 : 0.1f),
                Accent = profile.Accent + (formant ? 0.02f : 0),
            },
            VoiceFix.Slower => profile with
            {
                SyllableSeconds = profile.SyllableSeconds * 1.2f,
                WordGapSeconds = profile.WordGapSeconds * 1.15f,
                SentenceGapSeconds = profile.SentenceGapSeconds * 1.15f,
            },
            _ => profile with
            {
                SyllableSeconds = profile.SyllableSeconds / 1.2f,
                WordGapSeconds = profile.WordGapSeconds / 1.15f,
                SentenceGapSeconds = profile.SentenceGapSeconds / 1.15f,
            },
        };
        return result with
        {
            SyllableSeconds = Math.Clamp(result.SyllableSeconds, 0.02f, 1),
            WordGapSeconds = Math.Clamp(result.WordGapSeconds, 0, 2),
            SentenceGapSeconds = Math.Clamp(result.SentenceGapSeconds, 0, 2),
            VowelStrength = Math.Clamp(result.VowelStrength, 0, 1),
            NoiseFraction = Math.Clamp(result.NoiseFraction, 0, 1),
            Glide = Math.Clamp(result.Glide, 0, 1),
            PitchVariance = Math.Clamp(result.PitchVariance, 0, 1),
            Accent = Math.Clamp(result.Accent, 0, 0.5f),
            Jitter = Math.Clamp(result.Jitter, 0, 0.05f),
            ConsonantHiss = result.ConsonantHiss < 0.03f ? 0 : Math.Clamp(result.ConsonantHiss, 0, 1),
        };
    }
}
