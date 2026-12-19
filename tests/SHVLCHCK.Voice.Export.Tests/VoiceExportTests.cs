// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.IO.Compression;
using SHVLCHCK.Voice.Core;
using SHVLCHCK.Voice.Export;

namespace SHVLCHCK.Voice.Export.Tests;

public class VoiceExportTests
{
    [Fact]
    public void SpeakMakesSoundAndIsRepeatable()
    {
        var bank = VoiceBank.Starter();
        foreach (var voice in bank.Voices)
        {
            var a = VoiceExport.Speak(bank, voice.Profile, voice.PreviewText);
            Assert.Contains(a, s => Math.Abs((int)s) > 500);
            Assert.Equal(a, VoiceExport.Speak(bank, voice.Profile, voice.PreviewText));
        }
    }

    [Fact]
    public void WavHasAHeaderThatMatchesItsData()
    {
        using var stream = new MemoryStream();
        VoiceExport.WriteWav(stream, new short[] { 1, -2, 3 }, 22050);
        var bytes = stream.ToArray();
        Assert.Equal(44 + 6, bytes.Length);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal(22050, BitConverter.ToInt32(bytes, 24));
        Assert.Equal(6, BitConverter.ToInt32(bytes, 40));
    }

    [Fact]
    public void PackHoldsJsonPreviewsAndReadme()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + VoiceExport.ArchiveExtension);
        try
        {
            VoiceExport.WritePack(VoiceBank.Starter(), path, "Test Pack");
            using var zip = ZipFile.OpenRead(path);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("Test_Pack/voices.json", names);
            Assert.Contains("Test_Pack/README.md", names);
            Assert.Contains("Test_Pack/previews/Formant.wav", names);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void BadPronunciationStopsTheExport()
    {
        var bank = VoiceBank.Starter();
        bank.Pronunciations["cat"] = "K QQ T";
        Assert.Throws<InvalidDataException>(() => VoiceExport.WriteJson(bank, Path.GetTempFileName()));
    }
}
