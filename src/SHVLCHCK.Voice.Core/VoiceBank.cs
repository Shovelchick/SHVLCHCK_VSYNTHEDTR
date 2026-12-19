// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

namespace SHVLCHCK.Voice.Core;

/// <summary>A voice with the name a game asks for it by.</summary>
public sealed class NamedVoice
{
    /// <summary>What a game calls the voice. Unique within a bank.</summary>
    public required string Name { get; set; }

    /// <summary>How the voice sounds.</summary>
    public required VoiceProfile Profile { get; set; }

    /// <summary>The line the editor speaks to preview the voice. Saved with the voice so a game can show it as a sample.</summary>
    public string PreviewText { get; set; } = "Hello there. Do you want to hear a story?";
}

/// <summary>Everything that is exported together: the voices, the sample rate, the volume and the pronunciations.</summary>
public sealed class VoiceBank
{
    /// <summary>The newest sample rate the synthesizers take, in samples a second.</summary>
    public const int DefaultSampleRate = 22050;

    /// <summary>Samples a second for every voice. 22050 is plenty for speech and keeps buffers small.</summary>
    public int SampleRate { get; set; } = DefaultSampleRate;

    /// <summary>The overall volume of all voices, from 0 to 1.</summary>
    public float Volume { get; set; } = 0.6f;

    /// <summary>The voices, in the order they are listed.</summary>
    public List<NamedVoice> Voices { get; } = [];

    /// <summary>Words whose speech sounds are written out by hand, for formant voices. Keys are words; values are sounds such as <c>Z AA M B IY0</c>.</summary>
    public Dictionary<string, string> Pronunciations { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Finds a voice by name, ignoring case.</summary>
    /// <param name="name">The voice's name.</param>
    /// <returns>The voice, or null.</returns>
    public NamedVoice? Find(string name) => Voices.Find(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>A name like <paramref name="wanted"/> that no voice has yet: "Voice", then "Voice 2" and so on.</summary>
    /// <param name="wanted">The name to start from.</param>
    /// <returns>An unused name.</returns>
    public string UniqueName(string wanted)
    {
        wanted = string.IsNullOrWhiteSpace(wanted) ? "Voice" : wanted.Trim();
        var name = wanted;
        for (var n = 2; Find(name) is not null; n++) name = $"{wanted} {n}";
        return name;
    }

    /// <summary>Checks the sample rate, the volume, the names and every voice.</summary>
    /// <param name="file">The file the bank came from, used in error messages.</param>
    /// <returns>This bank.</returns>
    /// <exception cref="InvalidDataException">A number is out of range, or a name is empty or used twice.</exception>
    public VoiceBank Validate(string file)
    {
        if (SampleRate is < 8000 or > 48000) throw new InvalidDataException($"{file}: sampleRate must be 8000 to 48000.");
        if (Volume is < 0 or > 1) throw new InvalidDataException($"{file}: volume must be 0 to 1.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var voice in Voices)
        {
            if (string.IsNullOrWhiteSpace(voice.Name)) throw new InvalidDataException($"{file}: a voice has no name.");
            if (!seen.Add(voice.Name)) throw new InvalidDataException($"{file}: the voice \"{voice.Name}\" appears twice.");
            voice.Profile.Validate(voice.Name, file);
        }
        return this;
    }

    /// <summary>The default formant and babble profiles, which new voices start from.</summary>
    /// <param name="engine">How the voice speaks.</param>
    /// <param name="seed">The voice's seed.</param>
    /// <returns>The profile.</returns>
    public static VoiceProfile DefaultProfile(VoiceEngine engine, int seed = 1) => engine == VoiceEngine.Formant
        ? new VoiceProfile(120, 0.1f, VoiceWaveform.Sawtooth, 0.09f, 0.12f, 0.3f, 0.85f, 0.06f, 0.05f, 0.9f, seed, VoiceEngine.Formant)
        : new VoiceProfile(300, 0.25f, VoiceWaveform.Square, 0.06f, 0.07f, 0.2f, 0.5f, 0.05f, 0.2f, 0.8f, seed);

    /// <summary>A new bank: one default Formant voice and one default Babble voice.</summary>
    /// <returns>A bank with two voices.</returns>
    public static VoiceBank Starter()
    {
        var bank = new VoiceBank();
        bank.Voices.Add(new NamedVoice { Name = "Formant", Profile = DefaultProfile(VoiceEngine.Formant), PreviewText = "Hello there. Do you want to hear a story?" });
        bank.Voices.Add(new NamedVoice { Name = "Babble", Profile = DefaultProfile(VoiceEngine.Babble), PreviewText = "Hello there. Do you want to hear a story?" });
        return bank;
    }
}
