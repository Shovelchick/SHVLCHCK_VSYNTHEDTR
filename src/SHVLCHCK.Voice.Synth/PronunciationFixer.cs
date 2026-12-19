// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.Text.Json;

namespace SHVLCHCK.Voice.Synth;

/// <summary>What <see cref="PronunciationFixer.Fix"/> did with the words it was given.</summary>
/// <param name="Added">Words that were given a hand-tuned pronunciation, with what they were given.</param>
/// <param name="AlreadyHad">Words that the dictionary already had, which were left alone.</param>
/// <param name="Unknown">Words that no better pronunciation is known for. The spelling rules still speak them.</param>
public sealed record FixResult(IReadOnlyDictionary<string, string> Added, IReadOnlyList<string> AlreadyHad, IReadOnlyList<string> Unknown);

/// <summary>
/// Puts better pronunciations into a dictionary. It knows a built-in list of common words whose spelling the rules get wrong
/// (such as "the", "one" and "hello") and the plural of any of them. It cannot guess a word it does not know.
/// </summary>
public static class PronunciationFixer
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Known = new(Load);

    /// <summary>The built-in words and their pronunciations.</summary>
    public static IReadOnlyDictionary<string, string> CommonWords => Known.Value;

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(PronunciationFixer).Assembly.GetManifestResourceStream("CommonWords.json")
            ?? throw new FileNotFoundException("The common words are missing from the library.");
        using var json = JsonDocument.Parse(stream);
        var words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var word in json.RootElement.GetProperty("words").EnumerateObject()) words[word.Name] = word.Value.GetString()!;
        return words;
    }

    /// <summary>Splits text into its words: runs of letters, with apostrophes kept inside a word.</summary>
    /// <param name="text">The text, such as a highlighted part of a line.</param>
    /// <returns>The words, in order, without repeats.</returns>
    public static IReadOnlyList<string> WordsIn(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = new List<string>();
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var inside = i < text.Length && (char.IsLetter(text[i]) || (text[i] is '\'' or '’' && start >= 0));
            if (inside) { if (start < 0) start = i; }
            else if (start >= 0)
            {
                var word = text[start..i].TrimEnd('\'', '’');
                if (word.Length > 0 && !words.Contains(word, StringComparer.OrdinalIgnoreCase)) words.Add(word);
                start = -1;
            }
        }
        return words;
    }

    /// <summary>The better pronunciation of one word, or null when none is known.</summary>
    /// <param name="word">The word.</param>
    /// <returns>The sounds, such as <c>H AH0 L OW1</c>, or null.</returns>
    public static string? Find(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        if (CommonWords.TryGetValue(word, out var sounds)) return sounds;
        // A plural of a known word: add the sound the plural takes.
        if (word.Length > 2 && word.EndsWith("es", StringComparison.OrdinalIgnoreCase) && CommonWords.TryGetValue(word[..^2], out var es)
            && EndsHissing(es)) return es + " AH0 Z";
        if (word.Length > 1 && word.EndsWith('s') && CommonWords.TryGetValue(word[..^1], out var s)) return s + (EndsHissing(s) ? " AH0 Z" : EndsVoiceless(s) ? " S" : " Z");
        return null;
    }

    private static string Last(string sounds) => sounds.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1];

    private static bool EndsHissing(string sounds) => Last(sounds) is "S" or "Z" or "SH" or "ZH";

    private static bool EndsVoiceless(string sounds) => Last(sounds) is "P" or "T" or "K" or "F" or "TH";

    /// <summary>Gives each word its better pronunciation, if one is known and the dictionary does not already hold the word.</summary>
    /// <param name="words">The words, such as from <see cref="WordsIn"/>.</param>
    /// <param name="dictionary">The dictionary to add to. It keeps entries the person has already written.</param>
    /// <returns>What was added, left alone and not known.</returns>
    public static FixResult Fix(IEnumerable<string> words, IDictionary<string, string> dictionary)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(dictionary);
        var added = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        List<string> had = [], unknown = [];
        foreach (var word in words)
        {
            if (dictionary.Keys.Contains(word, StringComparer.OrdinalIgnoreCase)) had.Add(word);
            else if (Find(word) is { } sounds)
            {
                dictionary[word] = sounds;
                added[word] = sounds;
            }
            else unknown.Add(word);
        }
        return new FixResult(added, had, unknown);
    }
}
