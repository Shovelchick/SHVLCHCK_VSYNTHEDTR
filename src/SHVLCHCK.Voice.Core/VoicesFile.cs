// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.Text.Json;
using System.Text.Json.Serialization;

namespace SHVLCHCK.Voice.Core;

/// <summary>Writes enums as camelCase words (<c>formant</c>, <c>sawtooth</c>), which are easy to read in a file and in a game's loader.</summary>
internal sealed class CamelEnumConverter<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.CamelCase) where T : struct, Enum;

/// <summary>The middle pitch and how it wanders.</summary>
/// <param name="Hertz">The middle pitch in hertz (40 to 2000).</param>
/// <param name="Variance">How far a letter's or word's pitch strays, as a part of the pitch (0 to 1).</param>
/// <param name="Glide">Babble: how far a letter bends. Formant: how far a question rises (0 to 1).</param>
public sealed record PitchPart(float Hertz, float Variance, float Glide);

/// <summary>How long things take, in seconds.</summary>
/// <param name="Syllable">The length of a letter or speech sound (0.02 to 1).</param>
/// <param name="WordGap">The silence for a space (0 to 2).</param>
/// <param name="SentenceGap">The silence for a full stop, comma or similar (0 to 2).</param>
public sealed record TimingPart(float Syllable, float WordGap, float SentenceGap);

/// <summary>The colour of the sound.</summary>
/// <param name="Waveform">Babble's wave shape. Formant voices ignore it.</param>
/// <param name="VowelStrength">Babble: how much vowel colour (0 to 1). Formant voices ignore it.</param>
/// <param name="Breath">How much breath is mixed in (0 to 1).</param>
/// <param name="FormantScale">Formant: throat size, 1 is average (0.5 to 2). Babble ignores it.</param>
/// <param name="Jitter">Formant: how uneven each cycle is (0 to 0.05). Babble ignores it.</param>
/// <param name="ConsonantHiss">How much of the noise of consonants is heard (0 to 1; 1 if the file leaves it out).</param>
/// <param name="Volume">This voice's own loudness (0 to 1).</param>
public sealed record TonePart(
    [property: JsonConverter(typeof(CamelEnumConverter<VoiceWaveform>))] VoiceWaveform Waveform,
    float VowelStrength, float Breath, float FormantScale, float Jitter, float Volume, float ConsonantHiss = 1);

/// <summary>The melody of a phrase. Only formant voices use it.</summary>
/// <param name="Declination">How far the pitch falls over a phrase (0 to 0.6).</param>
/// <param name="Accent">How far a stressed syllable lifts (0 to 0.5).</param>
public sealed record ProsodyPart(float Declination, float Accent);

/// <summary>One voice in <c>voices.json</c>.</summary>
public sealed record VoiceEntry(
    string Name,
    [property: JsonConverter(typeof(CamelEnumConverter<VoiceEngine>))] VoiceEngine Engine,
    int Seed, PitchPart Pitch, TimingPart Timing, TonePart Tone, ProsodyPart Prosody, string? Preview = null);

/// <summary>The shape of <c>voices.json</c>. <c>VoicesFile.CurrentVersion</c> goes up when a field's meaning changes or a field is removed; adding a field does not change it.</summary>
public sealed record VoiceFile(int Version, int SampleRate, float Volume, List<VoiceEntry> Voices, Dictionary<string, string> Pronunciations);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(VoiceFile))]
internal sealed partial class VoiceJson : JsonSerializerContext;

/// <summary>Reads and writes <c>voices.json</c>, the file a game loads.</summary>
public static class VoicesFile
{
    /// <summary>The version this release reads and writes.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The file's name.</summary>
    public const string FileName = "voices.json";

    /// <summary>Turns a bank into the text of <c>voices.json</c>.</summary>
    /// <param name="bank">The bank.</param>
    /// <returns>JSON text.</returns>
    public static string ToJson(VoiceBank bank)
    {
        ArgumentNullException.ThrowIfNull(bank);
        var voices = bank.Voices.Select(v =>
        {
            var p = v.Profile;
            return new VoiceEntry(v.Name, p.Engine, p.Seed,
                new PitchPart(p.BasePitchHertz, p.PitchVariance, p.Glide),
                new TimingPart(p.SyllableSeconds, p.WordGapSeconds, p.SentenceGapSeconds),
                new TonePart(p.Waveform, p.VowelStrength, p.NoiseFraction, p.FormantScale, p.Jitter, p.Volume, p.ConsonantHiss),
                new ProsodyPart(p.Declination, p.Accent), v.PreviewText);
        }).ToList();
        var pronunciations = bank.Pronunciations.OrderBy(w => w.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(w => w.Key, w => w.Value);
        return JsonSerializer.Serialize(new VoiceFile(CurrentVersion, bank.SampleRate, bank.Volume, voices, pronunciations), VoiceJson.Default.VoiceFile);
    }

    /// <summary>Reads the text of a <c>voices.json</c>.</summary>
    /// <param name="json">The text.</param>
    /// <param name="file">The file's name, used in error messages.</param>
    /// <returns>The bank, checked.</returns>
    /// <exception cref="InvalidDataException">The text is not a voices file, is a newer version, or has a number out of range.</exception>
    public static VoiceBank FromJson(string json, string file = FileName)
    {
        ArgumentNullException.ThrowIfNull(json);
        VoiceFile? parsed;
        try { parsed = JsonSerializer.Deserialize(json, VoiceJson.Default.VoiceFile); }
        catch (JsonException e) { throw new InvalidDataException($"{file}: {e.Message}", e); }
        if (parsed is null) throw new InvalidDataException($"{file}: the file is empty.");
        if (parsed.Version is < 1 or > CurrentVersion)
            throw new InvalidDataException($"{file}: version {parsed.Version} is not one this editor reads (it reads 1 to {CurrentVersion}).");

        var bank = new VoiceBank { SampleRate = parsed.SampleRate, Volume = parsed.Volume };
        foreach (var v in parsed.Voices ?? [])
        {
            if (v.Pitch is null || v.Timing is null || v.Tone is null || v.Prosody is null)
                throw new InvalidDataException($"{file}: the voice \"{v.Name}\" is missing pitch, timing, tone or prosody.");
            bank.Voices.Add(new NamedVoice
            {
                Name = v.Name ?? "",
                PreviewText = v.Preview ?? "",
                Profile = new VoiceProfile(v.Pitch.Hertz, v.Pitch.Variance, v.Tone.Waveform, v.Timing.Syllable, v.Timing.WordGap,
                    v.Timing.SentenceGap, v.Tone.VowelStrength, v.Tone.Breath, v.Pitch.Glide, v.Tone.Volume, v.Seed, v.Engine,
                    v.Tone.FormantScale, v.Prosody.Declination, v.Prosody.Accent, v.Tone.Jitter, v.Tone.ConsonantHiss),
            });
        }
        foreach (var (word, sounds) in parsed.Pronunciations ?? []) bank.Pronunciations[word] = sounds;
        return bank.Validate(file);
    }
}
