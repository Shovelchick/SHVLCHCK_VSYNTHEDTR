// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using SHVLCHCK.Voice.Synth;

namespace SHVLCHCK.Voice.Synth.Tests;

public class PronunciationFixerTests
{
    [Fact]
    public void WordsAreSplitOutOfText()
    {
        Assert.Equal(["Hello", "there", "don't"], PronunciationFixer.WordsIn("Hello, there! Hello... don't"));
        Assert.Empty(PronunciationFixer.WordsIn("  123 ... "));
    }

    [Fact]
    public void KnownWordsAndTheirPluralsAreFixedAndEveryAddedPronunciationIsValid()
    {
        var dictionary = new Dictionary<string, string>();
        var result = PronunciationFixer.Fix(["hello", "Zombies", "lights", "xylophone"], dictionary);
        Assert.Equal("H AH0 L OW1", dictionary["hello"]);
        Assert.Equal("L AA1 IY T S", dictionary["lights"]);
        Assert.Equal(["xylophone"], result.Unknown);
        Assert.Equal(3, result.Added.Count);
        // The dictionary the editor would export must load.
        Lexicon.From(dictionary, "test");
        Lexicon.From(PronunciationFixer.CommonWords, "common");
    }

    [Fact]
    public void WordsThePersonWroteAreNotOverwritten()
    {
        var dictionary = new Dictionary<string, string> { ["Hello"] = "H EH L OW" };
        var result = PronunciationFixer.Fix(["hello"], dictionary);
        Assert.Equal(["hello"], result.AlreadyHad);
        Assert.Equal("H EH L OW", dictionary["Hello"]);
    }
}
