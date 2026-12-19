// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.IO.Compression;
using System.Text;
using SHVLCHCK.Voice.Core;
using SHVLCHCK.Voice.Synth;

namespace SHVLCHCK.Voice.Export;

/// <summary>Renders voices to samples and writes them, and the bank, to files.</summary>
public static class VoiceExport
{
    /// <summary>The extension of a pack compressed into one file, with its dot.</summary>
    public const string ArchiveExtension = ".vsyn";

    /// <summary>Builds the pronunciation dictionary of a bank.</summary>
    /// <param name="bank">The bank.</param>
    /// <returns>The dictionary.</returns>
    /// <exception cref="InvalidDataException">A pronunciation is not valid.</exception>
    public static Lexicon BuildLexicon(VoiceBank bank)
    {
        ArgumentNullException.ThrowIfNull(bank);
        return bank.Pronunciations.Count == 0 ? Lexicon.Empty : Lexicon.From(bank.Pronunciations, VoicesFile.FileName);
    }

    /// <summary>Speaks a line.</summary>
    /// <param name="bank">The bank, for its sample rate, volume and pronunciations.</param>
    /// <param name="voice">The voice that says it.</param>
    /// <param name="text">The words.</param>
    /// <param name="lexicon">The bank's dictionary from <see cref="BuildLexicon"/>, or null to build it here.</param>
    /// <returns>16-bit mono samples at the bank's sample rate.</returns>
    public static short[] Speak(VoiceBank bank, VoiceProfile voice, string text, Lexicon? lexicon = null)
    {
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(voice);
        ArgumentNullException.ThrowIfNull(text);
        lexicon ??= BuildLexicon(bank);
        var samples = new short[VoiceSynthesizer.SampleCount(text, voice, bank.SampleRate, lexicon)];
        var written = VoiceSynthesizer.Render(text, voice, bank.SampleRate, bank.Volume, samples, lexicon);
        return written == samples.Length ? samples : samples[..written];
    }

    /// <summary>Writes 16-bit mono samples as a WAV file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="samples">The samples.</param>
    /// <param name="sampleRate">Samples a second.</param>
    public static void WriteWav(string path, ReadOnlySpan<short> samples, int sampleRate)
    {
        using var stream = File.Create(path);
        WriteWav(stream, samples, sampleRate);
    }

    /// <summary>Writes 16-bit mono samples as a WAV file to a stream.</summary>
    /// <param name="stream">Where it goes.</param>
    /// <param name="samples">The samples.</param>
    /// <param name="sampleRate">Samples a second.</param>
    public static void WriteWav(Stream stream, ReadOnlySpan<short> samples, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var w = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        var bytes = samples.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(sampleRate); w.Write(sampleRate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (var sample in samples) w.Write(sample);
    }

    /// <summary>Writes <c>voices.json</c>, after checking the bank and its pronunciations.</summary>
    /// <param name="bank">The bank.</param>
    /// <param name="path">The file to write.</param>
    /// <exception cref="InvalidDataException">The bank is not valid.</exception>
    public static void WriteJson(VoiceBank bank, string path)
    {
        ArgumentNullException.ThrowIfNull(bank);
        bank.Validate(VoicesFile.FileName);
        BuildLexicon(bank);
        File.WriteAllText(path, VoicesFile.ToJson(bank));
    }

    /// <summary>Writes a pack: <c>voices.json</c>, a WAV of each voice's preview line and a README, in a zip.</summary>
    /// <param name="bank">The bank.</param>
    /// <param name="path">The <c>.vsyn</c> file to write.</param>
    /// <param name="name">The folder's name inside the zip.</param>
    /// <exception cref="InvalidDataException">The bank is not valid.</exception>
    public static void WritePack(VoiceBank bank, string path, string name)
    {
        ArgumentNullException.ThrowIfNull(bank);
        bank.Validate(VoicesFile.FileName);
        var lexicon = BuildLexicon(bank);
        var folder = FileSafe(name) + "/";
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void Add(string entry, Action<Stream> write)
        {
            using var s = zip.CreateEntry(folder + entry, CompressionLevel.Optimal).Open();
            write(s);
        }

        Add(VoicesFile.FileName, s => s.Write(Encoding.UTF8.GetBytes(VoicesFile.ToJson(bank))));
        foreach (var voice in bank.Voices.Where(v => v.PreviewText.Length > 0))
            Add($"previews/{FileSafe(voice.Name)}.wav", s => WriteWav(s, Speak(bank, voice.Profile, voice.PreviewText, lexicon), bank.SampleRate));
        Add("README.md", s => s.Write(Encoding.UTF8.GetBytes(Readme(bank))));
    }

    private static string Readme(VoiceBank bank) => $"""
        # Voice pack

        `voices.json` holds {bank.Voices.Count} voice(s) at {bank.SampleRate} Hz. Load it with your engine's JSON reader
        and speak a line with the babble or formant synthesizer (see the SHVLCHCK Voice Editor's docs/man/05-game-integration.md).
        The `previews` folder has one WAV per voice, spoken from its preview line, to check your engine against.

        Voices: {string.Join(", ", bank.Voices.Select(v => v.Name))}
        """;

    private static string FileSafe(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => bad.Contains(c) || c == ' ' ? '_' : c).ToArray());
        return safe.Length == 0 ? "voice" : safe;
    }
}
