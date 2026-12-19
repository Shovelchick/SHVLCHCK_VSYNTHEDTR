// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.Diagnostics;
using Microsoft.Xna.Framework.Audio;
using SHVLCHCK.Voice.Core;
using SHVLCHCK.Voice.Export;
using SHVLCHCK.Voice.Synth;

namespace SHVLCHCK.Voice.Editor;

/// <summary>
/// What the editor is editing: the voice bank, its undo history, the file it is saved in, and the line being spoken.
/// Every change goes through <see cref="Commit"/>, which keeps a snapshot of the whole bank as <c>voices.json</c> text.
/// </summary>
internal sealed class EditorModel(string projectFolder, string exportFolder, string autosaveFolder)
{
    /// <summary>The extension of a project file, with its dot. A project holds the same JSON as <c>voices.json</c>.</summary>
    public const string ProjectExtension = ".SHVLCHCK_VSYN_project";

    private const int MostHistory = 200;
    private readonly List<string> _history = [];
    private int _at, _savedAt;
    private SoundEffect? _effect;
    private SoundEffectInstance? _instance;
    private readonly Stopwatch _clock = new();
    private DateTime _lastAutosave = DateTime.UtcNow;

    /// <summary>The bank being edited.</summary>
    public VoiceBank Bank { get; private set; } = VoiceBank.Starter();

    /// <summary>Which voice is chosen, or -1 when the bank has none.</summary>
    public int Selected { get; set; }

    /// <summary>The project file, or null before the first save.</summary>
    public string? Path { get; private set; }

    /// <summary>The folder projects are saved in unless the person picks another.</summary>
    public string ProjectFolder { get; } = projectFolder;

    /// <summary>The folder exports go in unless the person picks another.</summary>
    public string ExportFolder { get; } = exportFolder;

    /// <summary>The recovery file, which holds the last autosave.</summary>
    public string RecoveryFile => System.IO.Path.Combine(autosaveFolder, "recovery" + ProjectExtension);

    /// <summary>True when there is work that is not saved.</summary>
    public bool Dirty => _at != _savedAt;

    /// <summary>True when undo has something to undo.</summary>
    public bool CanUndo => _at > 0;

    /// <summary>True when redo has something to redo.</summary>
    public bool CanRedo => _at < _history.Count - 1;

    /// <summary>The voice that is chosen, or null.</summary>
    public NamedVoice? Voice => Selected >= 0 && Selected < Bank.Voices.Count ? Bank.Voices[Selected] : null;

    /// <summary>The last thing worth telling the person.</summary>
    public string Message { get; private set; } = "";

    /// <summary>The samples of the line last spoken, for drawing.</summary>
    public short[] Spoken { get; private set; } = [];

    /// <summary>The text that explains why the pronunciations are not valid, or null when they are.</summary>
    public string? WordsProblem { get; private set; }

    /// <summary>True while the last line is still sounding.</summary>
    public bool Speaking => _instance is { State: SoundState.Playing };

    /// <summary>How far through the spoken line the sound is, from 0 to 1.</summary>
    public float Progress => Speaking && Spoken.Length > 0 ? (float)Math.Min(1, _clock.Elapsed.TotalSeconds * Bank.SampleRate / Spoken.Length) : 0;

    /// <summary>Starts a bank in the history.</summary>
    public void Start()
    {
        _history.Clear();
        _history.Add(VoicesFile.ToJson(Bank));
        _at = _savedAt = 0;
        Selected = Bank.Voices.Count > 0 ? 0 : -1;
        CheckWords();
    }

    /// <summary>Says something to the person.</summary>
    /// <param name="message">The words.</param>
    public void Tell(string message) => Message = message;

    /// <summary>Records the bank as it is now as one step of undo, if it differs from the last step.</summary>
    public void Commit()
    {
        var json = VoicesFile.ToJson(Bank);
        if (json == _history[_at]) return;
        _history.RemoveRange(_at + 1, _history.Count - _at - 1);
        _history.Add(json);
        if (_history.Count > MostHistory)
        {
            _history.RemoveAt(0);
            _savedAt--;
        }
        else _at++;
        _at = _history.Count - 1;
        CheckWords();
    }

    /// <summary>Changes the chosen voice's profile.</summary>
    /// <param name="change">Makes the new profile from the old.</param>
    public void Edit(Func<VoiceProfile, VoiceProfile> change)
    {
        if (Voice is { } voice) voice.Profile = change(voice.Profile);
    }

    /// <summary>Goes back one step.</summary>
    public void Undo() => Go(_at - 1);

    /// <summary>Goes forward one step.</summary>
    public void Redo() => Go(_at + 1);

    private void Go(int step)
    {
        if (step < 0 || step >= _history.Count) return;
        _at = step;
        Bank = VoicesFile.FromJson(_history[_at], "history");
        Selected = Math.Min(Selected, Bank.Voices.Count - 1);
        CheckWords();
    }

    /// <summary>Adds a voice and chooses it.</summary>
    /// <param name="engine">How it speaks.</param>
    public void AddVoice(VoiceEngine engine)
    {
        var seed = Random.Shared.Next(1, 10000);
        var profile = VoiceBank.DefaultProfile(engine, seed);
        Bank.Voices.Add(new NamedVoice { Name = Bank.UniqueName(engine.ToString()), Profile = profile });
        Selected = Bank.Voices.Count - 1;
        Commit();
    }

    /// <summary>Copies the chosen voice.</summary>
    public void Duplicate()
    {
        if (Voice is not { } voice) return;
        Bank.Voices.Insert(Selected + 1, new NamedVoice { Name = Bank.UniqueName(voice.Name), Profile = voice.Profile, PreviewText = voice.PreviewText });
        Selected++;
        Commit();
    }

    /// <summary>Removes the chosen voice.</summary>
    public void Delete()
    {
        if (Voice is null) return;
        Bank.Voices.RemoveAt(Selected);
        Selected = Math.Min(Selected, Bank.Voices.Count - 1);
        Commit();
    }

    /// <summary>Gives the chosen voice another name, if the name is free.</summary>
    /// <param name="name">The wanted name.</param>
    /// <returns>True if the name was taken up.</returns>
    public bool Rename(string name)
    {
        name = name.Trim();
        if (Voice is not { } voice || name.Length == 0) return false;
        if (Bank.Find(name) is { } other && other != voice) { Tell($"There is already a voice called {name}."); return false; }
        voice.Name = name;
        Commit();
        return true;
    }

    /// <summary>Moves the chosen voice up or down the list.</summary>
    /// <param name="by">-1 for up, 1 for down.</param>
    public void Move(int by)
    {
        var to = Selected + by;
        if (Voice is not { } voice || to < 0 || to >= Bank.Voices.Count) return;
        Bank.Voices.RemoveAt(Selected);
        Bank.Voices.Insert(to, voice);
        Selected = to;
        Commit();
    }

    /// <summary>Gives the chosen voice a new random character, within what its engine can make sound good.</summary>
    public void Randomize()
    {
        if (Voice is not { } voice) return;
        var r = Random.Shared;
        float Between(float low, float high) => low + (high - low) * (float)r.NextDouble();
        var p = voice.Profile;
        var pitch = MathF.Exp(Between(MathF.Log(85), MathF.Log(700)));
        voice.Profile = p.Engine == VoiceEngine.Formant
            ? p with
            {
                BasePitchHertz = pitch, PitchVariance = Between(0.04f, 0.2f), SyllableSeconds = Between(0.07f, 0.14f),
                WordGapSeconds = Between(0.08f, 0.25f), SentenceGapSeconds = Between(0.2f, 0.5f), NoiseFraction = Between(0.02f, 0.2f),
                Glide = Between(0.02f, 0.2f), FormantScale = Math.Clamp(MathF.Pow(180 / pitch, 0.35f) * Between(0.9f, 1.1f), 0.5f, 2),
                Declination = Between(0.05f, 0.3f), Accent = Between(0.04f, 0.25f), Jitter = Between(0, 0.025f), Seed = r.Next(1, 10000),
            }
            : p with
            {
                BasePitchHertz = pitch, PitchVariance = Between(0.1f, 0.5f), SyllableSeconds = Between(0.03f, 0.09f),
                WordGapSeconds = Between(0.03f, 0.12f), SentenceGapSeconds = Between(0.08f, 0.3f), VowelStrength = Between(0.2f, 0.9f),
                NoiseFraction = Between(0, 0.15f), Glide = Between(0.05f, 0.5f), Waveform = (VoiceWaveform)r.Next(4), Seed = r.Next(1, 10000),
            };
        Commit();
    }

    /// <summary>Starts again with the voices a new bank begins with.</summary>
    public void New()
    {
        Bank = VoiceBank.Starter();
        Path = null;
        Start();
        Tell("Started a new bank.");
    }

    /// <summary>Opens a project or a <c>voices.json</c>.</summary>
    /// <param name="path">The file.</param>
    public void OpenFrom(string path)
    {
        try
        {
            Bank = VoicesFile.FromJson(File.ReadAllText(path), System.IO.Path.GetFileName(path));
            Path = path.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase) ? path : null;
            Start();
            Tell($"Opened {System.IO.Path.GetFileName(path)}.");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Tell($"Could not open the file: {e.Message}");
        }
    }

    /// <summary>Saves the project.</summary>
    /// <param name="path">The file, which is created with its folder.</param>
    public void SaveTo(string path)
    {
        try
        {
            if (!path.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase)) path += ProjectExtension;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
            File.WriteAllText(path, VoicesFile.ToJson(Bank));
            Path = path;
            _savedAt = _at;
            DeleteRecovery();
            Tell($"Saved {System.IO.Path.GetFileName(path)}.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Tell($"Could not save: {e.Message}");
        }
    }

    /// <summary>Writes the recovery file when there is unsaved work and half a minute has passed since the last time.</summary>
    /// <param name="force">Write now, whatever the time.</param>
    public void Autosave(bool force = false)
    {
        if (!Dirty || (!force && DateTime.UtcNow - _lastAutosave < TimeSpan.FromSeconds(30))) return;
        _lastAutosave = DateTime.UtcNow;
        try
        {
            Directory.CreateDirectory(autosaveFolder);
            File.WriteAllText(RecoveryFile, VoicesFile.ToJson(Bank));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next try may work; the person's project is untouched.
        }
    }

    /// <summary>Removes the recovery file.</summary>
    public void DeleteRecovery()
    {
        try { File.Delete(RecoveryFile); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private Lexicon? Words()
    {
        try { return VoiceExport.BuildLexicon(Bank); }
        catch (InvalidDataException) { return null; }
    }

    private void CheckWords()
    {
        try
        {
            VoiceExport.BuildLexicon(Bank);
            WordsProblem = null;
        }
        catch (InvalidDataException e)
        {
            WordsProblem = e.Message;
        }
    }

    /// <summary>Speaks a line with the chosen voice. A babble voice ignores the pronunciations.</summary>
    /// <param name="text">The words, or null for the voice's own preview line.</param>
    public void Speak(string? text = null)
    {
        if (Voice is not { } voice) return;
        Stop();
        text = string.IsNullOrWhiteSpace(text) ? voice.PreviewText : text;
        if (string.IsNullOrWhiteSpace(text)) { Spoken = []; return; }
        Spoken = VoiceExport.Speak(Bank, voice.Profile, text, Words());
        if (Spoken.Length == 0) return;
        try
        {
            var bytes = new byte[Spoken.Length * 2];
            Buffer.BlockCopy(Spoken, 0, bytes, 0, bytes.Length);
            _effect = new SoundEffect(bytes, Bank.SampleRate, AudioChannels.Mono);
            _instance = _effect.CreateInstance();
            _instance.Play();
            _clock.Restart();
        }
        catch (Exception e) when (e is NoAudioHardwareException or InvalidOperationException)
        {
            Tell($"No sound could be played: {e.Message}");
        }
    }

    /// <summary>Gives the words of a text their better pronunciations, then speaks the line again.</summary>
    /// <param name="text">The words, such as the highlighted part of the preview line.</param>
    /// <param name="scope">What the text is, for the message: "the highlighted words" or "the preview line".</param>
    public void FixPronunciations(string text, string scope)
    {
        var words = PronunciationFixer.WordsIn(text);
        if (words.Count == 0) { Tell($"There are no words in {scope}."); return; }
        var result = PronunciationFixer.Fix(words, Bank.Pronunciations);
        if (result.Added.Count > 0) Commit();
        var parts = new List<string>();
        if (result.Added.Count > 0) parts.Add($"fixed {string.Join(", ", result.Added.Keys)}");
        if (result.AlreadyHad.Count > 0) parts.Add($"left {string.Join(", ", result.AlreadyHad)} as already written");
        if (result.Unknown.Count > 0) parts.Add($"{string.Join(", ", result.Unknown)} {(result.Unknown.Count == 1 ? "has" : "have")} no known better pronunciation, so write {(result.Unknown.Count == 1 ? "it" : "them")} on the WORDS tab");
        Tell($"Fix pronunciations in {scope}: {string.Join("; ", parts)}.");
        if (result.Added.Count > 0) Speak();
    }

    /// <summary>Stops the line that is sounding.</summary>
    public void Stop()
    {
        _instance?.Stop();
        _instance?.Dispose();
        _effect?.Dispose();
        (_instance, _effect) = (null, null);
    }

    /// <summary>Writes <c>voices.json</c>.</summary>
    /// <param name="path">The file.</param>
    public void ExportJson(string path) => Run(() => VoiceExport.WriteJson(Bank, path), $"Exported {System.IO.Path.GetFileName(path)}.");

    /// <summary>Writes a <c>.vsyn</c> pack.</summary>
    /// <param name="path">The file.</param>
    public void ExportPack(string path) => Run(() => VoiceExport.WritePack(Bank, path, System.IO.Path.GetFileNameWithoutExtension(path)),
        $"Exported {System.IO.Path.GetFileName(path)}.");

    /// <summary>Writes the last spoken line as a WAV file.</summary>
    /// <param name="path">The file.</param>
    public void ExportWav(string path) => Run(() =>
    {
        if (Spoken.Length == 0) Speak();
        VoiceExport.WriteWav(path, Spoken, Bank.SampleRate);
    }, $"Exported {System.IO.Path.GetFileName(path)}.");

    private void Run(Action action, string done)
    {
        try
        {
            Directory.CreateDirectory(ExportFolder);
            action();
            Tell(done);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Tell($"Could not export: {e.Message}");
        }
    }
}
