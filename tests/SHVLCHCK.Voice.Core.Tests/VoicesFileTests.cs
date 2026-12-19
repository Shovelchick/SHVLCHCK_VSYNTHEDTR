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
        Assert.Throws<InvalidDataException>(() => VoicesFile.FromJson(json.Replace("\"hertz\": 120", "\"hertz\": 5")));
        Assert.Throws<InvalidDataException>(() => VoicesFile.FromJson("not json"));
    }

    [Fact]
    public void DuplicateNamesAreRefusedAndUniqueNamesAreMade()
    {
        var bank = VoiceBank.Starter();
        Assert.Equal("Formant 2", bank.UniqueName("Formant"));
        bank.Voices.Add(new NamedVoice { Name = "formant", Profile = bank.Voices[0].Profile });
        Assert.Throws<InvalidDataException>(() => bank.Validate("x"));
    }
}

public class VoiceFixesTests
{
    [Theory]
    [InlineData(VoiceFix.ReduceStatic)]
    [InlineData(VoiceFix.Smoother)]
    [InlineData(VoiceFix.Clearer)]
    [InlineData(VoiceFix.Slower)]
    [InlineData(VoiceFix.Faster)]
    public void EveryFixChangesTheVoiceAndKeepsItValid(VoiceFix fix)
    {
        foreach (var voice in VoiceBank.Starter().Voices)
        {
            var fixedVoice = VoiceFixes.Apply(voice.Profile, fix);
            Assert.NotEqual(voice.Profile, fixedVoice);
            // Pressed again and again, it never leaves the allowed ranges.
            for (var i = 0; i < 50; i++) fixedVoice = VoiceFixes.Apply(fixedVoice, fix);
            fixedVoice.Validate(voice.Name, "test");
        }
    }

    [Fact]
    public void ReduceStaticLowersBreathAndJitter()
    {
        var p = VoiceBank.DefaultProfile(VoiceEngine.Formant);
        var q = VoiceFixes.Apply(p, VoiceFix.ReduceStatic);
        Assert.True(q.NoiseFraction < p.NoiseFraction && q.Jitter < p.Jitter);
    }
}
