// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using SHVLCHCK.Voice.Core;

namespace SHVLCHCK.Voice.Core.Tests;

public class VoicesFileTests
{
    [Fact]
    public void RoundTripKeepsEveryVoice()
    {
        var bank = VoiceBank.Starter();
        bank.Pronunciations["zombie"] = "Z AA M B IY0";
        var back = VoicesFile.FromJson(VoicesFile.ToJson(bank));
        Assert.Equal(bank.Voices.Select(v => (v.Name, v.Profile, v.PreviewText)), back.Voices.Select(v => (v.Name, v.Profile, v.PreviewText)));
        Assert.Equal("Z AA M B IY0", back.Pronunciations["zombie"]);
        Assert.Equal(bank.SampleRate, back.SampleRate);
    }

    [Fact]
    public void JsonUsesReadableNames()
    {
        var json = VoicesFile.ToJson(VoiceBank.Starter());
        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"engine\": \"formant\"", json);
        Assert.Contains("\"waveform\": \"sawtooth\"", json);
    }

    [Fact]
    public void NewerVersionAndBadNumbersAreRefused()
    {
        var json = VoicesFile.ToJson(VoiceBank.Starter());
        Assert.Throws<InvalidDataException>(() => VoicesFile.FromJson(json.Replace("\"version\": 1", "\"version\": 99")));
        Assert.Throws<InvalidDataException>(() => VoicesFile.FromJson(json.Replace("\"hertz\": 95", "\"hertz\": 5")));
        Assert.Throws<InvalidDataException>(() => VoicesFile.FromJson("not json"));
    }

    [Fact]
    public void DuplicateNamesAreRefusedAndUniqueNamesAreMade()
    {
        var bank = VoiceBank.Starter();
        Assert.Equal("Zombie 2", bank.UniqueName("Zombie"));
        bank.Voices.Add(new NamedVoice { Name = "zombie", Profile = bank.Voices[0].Profile });
        Assert.Throws<InvalidDataException>(() => bank.Validate("x"));
    }
}
