// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.Numerics;
using Hexa.NET.ImGui;
using SHVLCHCK.Voice.Core;
using SHVLCHCK.Voice.Synth;

namespace SHVLCHCK.Voice.Editor;

internal sealed partial class EditorGame
{
    private const float StripPadding = 12;
    private const float ListWidth = 250;

    private static readonly (VoiceFix Fix, string Label, string Tip)[] Fixes =
    [
        (VoiceFix.ReduceStatic, "Reduce static", "Less hiss, breath and roughness."),
        (VoiceFix.Smoother, "Smoother", "Less jumpy pitch, so the voice flows."),
        (VoiceFix.Clearer, "Clearer", "Slower with more room between words and less noise, so the words come through."),
        (VoiceFix.Slower, "Slower", "Speak more slowly."),
        (VoiceFix.Faster, "Faster", "Speak more quickly."),
    ];

    private static readonly int[] SampleRates = [8000, 11025, 16000, 22050, 32000, 44100, 48000];

    private bool _playOnChange = true;
    private NamedVoice? _renameFor;
    private string _renameText = "";
    private string _testWord = "hello";
    private readonly List<(string Word, string Sounds)> _rows = [];
    private string _rowsSignature = "\0";
    private static bool _tooltips = true;

    // A tooltip for the item just drawn. It also shows on disabled items, so the person can learn why.
    private static void Tip(string text)
    {
        if (!_tooltips || !ImGui.IsItemHovered(ImGuiHoveredFlags.ForTooltip | ImGuiHoveredFlags.AllowWhenDisabled)) return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    // A heading in capitals, centered over the column it is in.
    private static void Section(string text)
    {
        text = text.ToUpperInvariant();
        ImGui.Spacing();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, (ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(text).X) / 2));
        ImGui.Text(text);
        ImGui.Spacing();
    }

    private static void Heading(string text)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.Text(text);
    }

    private void TopBar()
    {
        const string Name = "SHVLCHCK", Rest = "_VSYNTHEDTR";
        var rowTop = ImGui.GetCursorPosY();
        var rowHeight = ImGui.GetFrameHeight();
        var size = ImGui.GetStyle().FontSizeBase * 1.25f;
        ImGui.PushFont(Theme.Bold, size);
        var nameWidth = ImGui.CalcTextSize(Name).X;
        ImGui.PopFont();
        ImGui.PushFont(ImGui.GetFont(), size);
        var titleWidth = nameWidth + ImGui.CalcTextSize(Rest).X;
        ImGui.SetCursorPos(new Vector2(
            ImGui.GetStyle().WindowPadding.X + (_contentWidth - titleWidth) / 2,
            rowTop + (rowHeight - ImGui.GetFontSize()) / 2));
        ImGui.PushFont(Theme.Bold, size);
        ImGui.Text(Name);
        ImGui.PopFont();
        ImGui.SameLine(0, 0);
        ImGui.Text(Rest);
        ImGui.PopFont();

        // Undo, redo and the tooltips switch, on the right.
        var right = ImGui.GetStyle().WindowPadding.X + _contentWidth;
        var width = ImGui.CalcTextSize("Redo").X + ImGui.GetStyle().FramePadding.X * 2;
        ImGui.SetCursorPos(new Vector2(right - width * 2 - ImGui.GetStyle().ItemSpacing.X, rowTop));
        ImGui.BeginDisabled(!_model.CanUndo);
        if (ImGui.Button("Undo")) Undo();
        ImGui.EndDisabled();
        Tip($"Undo the last change ({Modifier}+Z).");
        ImGui.SameLine();
        ImGui.BeginDisabled(!_model.CanRedo);
        if (ImGui.Button("Redo")) Redo();
        ImGui.EndDisabled();
        Tip($"Redo ({Modifier}+Y).");
    }

    private float StripHeight(int width) => StripPadding * 2 + ImGui.GetFrameHeight() * 1.25f + 8;

    private void BottomStrip(Vector2 position, Vector2 size)
    {
        var padding = new Vector2(ImGui.GetStyle().WindowPadding.X, 0);
        ImGui.SetNextWindowPos(position);
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, padding);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.Begin("status", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus);
        ImGui.PopStyleVar(2);
        ImGui.GetWindowDrawList().AddLine(position + new Vector2(padding.X, 0.5f),
            position + new Vector2(size.X - padding.X, 0.5f), ImGui.GetColorU32(ImGuiCol.Separator));

        ImGui.PushFont(ImGui.GetFont(), ImGui.GetStyle().FontSizeBase * 1.25f);
        var row = ImGui.GetFrameHeight();
        var gap = ImGui.GetStyle().ItemSpacing.X;
        var button = ImGui.CalcTextSize("Speak").X + ImGui.GetStyle().FramePadding.X * 2 + 10;

        // In the middle: speak and stop.
        ImGui.SetCursorPos(new Vector2((size.X - (button * 2 + gap)) / 2, StripPadding));
        ImGui.BeginDisabled(_model.Voice is null);
        if (ImGui.Button(_model.Speaking ? "Again" : "Speak", new Vector2(button, row))) _model.Speak();
        ImGui.EndDisabled();
        Tip("Speak the voice's preview line (F5).");
        ImGui.SameLine();
        ImGui.BeginDisabled(!_model.Speaking);
        if (ImGui.Button("Stop", new Vector2(button, row))) _model.Stop();
        ImGui.EndDisabled();
        Tip("Stop speaking (F6).");

        // On the left, what just happened.
        ImGui.PushTextWrapPos(padding.X + (size.X - button * 2 - gap) / 2 - padding.X - gap);
        ImGui.SetCursorPos(new Vector2(padding.X, StripPadding + (row - ImGui.GetTextLineHeight()) / 2));
        ImGui.TextUnformatted(_model.Message);
        ImGui.PopTextWrapPos();
        ImGui.PopFont();
        ImGui.End();
    }

    // ---- The VOICE tab -------------------------------------------------------------------------------------------

    private void VoicePanel()
    {
        var below = ImGui.GetFrameHeightWithSpacing() * 2 + 150;
        var height = Math.Max(300, ImGui.GetContentRegionAvail().Y - below);
        ImGui.BeginChild("list", new Vector2(ListWidth, height), ImGuiChildFlags.Borders, ImGuiWindowFlags.None);
        VoiceList();
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("controls", new Vector2(0, height), ImGuiChildFlags.Borders, ImGuiWindowFlags.None);
        if (_model.Voice is { } voice) Controls(voice);
        else ImGui.TextWrapped("There are no voices. Add one on the left.");
        ImGui.EndChild();
        PreviewPanel();
    }

    private void VoiceList()
    {
        Section("Voices");
        for (var i = 0; i < _model.Bank.Voices.Count; i++)
        {
            var voice = _model.Bank.Voices[i];
            var engine = voice.Profile.Engine == VoiceEngine.Formant ? "formant" : "babble";
            if (ImGui.Selectable($"{voice.Name}  ({engine})###voice{i}", i == _model.Selected))
            {
                _model.Selected = i;
                _renameFor = null;
                if (_playOnChange) _model.Speak();
            }
        }

        ImGui.Spacing();
        var half = (ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X) / 2;
        if (ImGui.Button("+ Formant", new Vector2(half, 0))) _model.AddVoice(VoiceEngine.Formant);
        Tip("Add a voice that speaks real, if robotic, words.");
        ImGui.SameLine();
        if (ImGui.Button("+ Babble", new Vector2(half, 0))) _model.AddVoice(VoiceEngine.Babble);
        Tip("Add a voice that makes one short sound for each letter, as in many role-playing games.");
        ImGui.BeginDisabled(_model.Voice is null);
        if (ImGui.Button("Copy", new Vector2(half, 0))) _model.Duplicate();
        Tip("Make a copy of the chosen voice to tweak.");
        ImGui.SameLine();
        if (ImGui.Button("Delete", new Vector2(half, 0))) _model.Delete();
        Tip("Remove the chosen voice. Undo brings it back.");
        if (ImGui.Button("Up", new Vector2(half, 0))) _model.Move(-1);
        ImGui.SameLine();
        if (ImGui.Button("Down", new Vector2(half, 0))) _model.Move(1);
        ImGui.EndDisabled();
    }

    // A slider that changes one number of the chosen voice. Letting go of it is one step of undo and, if wanted, speaks the line.
    private void Slider(string label, float value, float min, float max, string format, string tip,
        Func<VoiceProfile, float, VoiceProfile> set, bool logarithmic = false, bool active = true)
    {
        ImGui.BeginDisabled(!active);
        var shown = value;
        ImGui.SetNextItemWidth(380);
        if (ImGui.SliderFloat(label, ref shown, min, max, format, logarithmic ? ImGuiSliderFlags.Logarithmic : ImGuiSliderFlags.None))
            _model.Edit(p => set(p, shown));
        var done = ImGui.IsItemDeactivatedAfterEdit();
        Tip(tip + (active ? "" : " This voice's engine does not use it."));
        ImGui.EndDisabled();
        if (done) Changed();
    }

    private void Changed()
    {
        _model.Commit();
        if (_playOnChange) _model.Speak();
    }

    private void Controls(NamedVoice voice)
    {
        var p = voice.Profile;
        var formant = p.Engine == VoiceEngine.Formant;

        Section("Voice");
        if (_renameFor != voice) (_renameFor, _renameText) = (voice, voice.Name);
        Heading("Name");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(260);
        ImGui.InputText("##name", ref _renameText, 60);
        if (ImGui.IsItemDeactivatedAfterEdit() && !_model.Rename(_renameText)) _renameText = voice.Name;
        Tip("What the game calls this voice. It must be different from every other voice's name.");
        ImGui.SameLine();
        Heading("Engine");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(160);
        if (ImGui.BeginCombo("##engine", formant ? "Formant" : "Babble"))
        {
            if (ImGui.Selectable("Formant", formant)) { _model.Edit(v => v with { Engine = VoiceEngine.Formant }); Changed(); }
            if (ImGui.Selectable("Babble", !formant)) { _model.Edit(v => v with { Engine = VoiceEngine.Babble }); Changed(); }
            ImGui.EndCombo();
        }
        Tip("Formant speaks real words in a robotic voice. Babble makes one short sound per letter, so the words cannot be made out.");

        Section("Quick fixes");
        foreach (var (fix, label, tip) in Fixes)
        {
            if (ImGui.Button(label))
            {
                _model.Edit(v => VoiceFixes.Apply(v, fix));
                var now = _model.Voice!.Profile;
                _model.Tell(fix == VoiceFix.ReduceStatic
                    ? $"Reduce static: consonant hiss {now.ConsonantHiss:F2}, breath {now.NoiseFraction:F2}, jitter {now.Jitter:F3}."
                    : $"{label} applied.");
                Changed();
            }
            Tip(tip + " Press again for more. Undo takes it back.");
            ImGui.SameLine();
        }
        ImGui.NewLine();
        Slider("Consonant hiss", p.ConsonantHiss, 0, 1, "%.2f", "How much of the rushing and bursting noise of consonants (h, th, s, t, d) is heard. Lower is smoother; 0 removes it.",
            (v, x) => v with { ConsonantHiss = x });

        Section("Pitch");
        Slider("Base pitch", p.BasePitchHertz, 40, 2000, "%.0f Hz", "The voice's middle pitch. A low growl is near 90, a child near 400.",
            (v, x) => v with { BasePitchHertz = x }, logarithmic: true);
        Slider("Pitch variance", p.PitchVariance, 0, 1, "%.2f", "How far each letter's (babble) or word's (formant) pitch strays from the middle. 0 is a monotone.",
            (v, x) => v with { PitchVariance = x });
        Slider(formant ? "Question rise" : "Glide", p.Glide, 0, 1, "%.2f",
            formant ? "How far the pitch rises at the end of a question." : "How far the pitch bends within a letter. Higher is more sing-song.",
            (v, x) => v with { Glide = x });

        Section("Timing");
        Slider("Syllable length", p.SyllableSeconds, 0.02f, 1, "%.3f s", "How long each letter or speech sound lasts. Shorter is a faster talker.",
            (v, x) => v with { SyllableSeconds = x }, logarithmic: true);
        Slider("Word gap", p.WordGapSeconds, 0, 2, "%.2f s", "The silence for a space.", (v, x) => v with { WordGapSeconds = x });
        Slider("Sentence gap", p.SentenceGapSeconds, 0, 2, "%.2f s", "The silence for a full stop, comma, colon, semicolon, exclamation or question mark.",
            (v, x) => v with { SentenceGapSeconds = x });

        Section("Tone");
        Heading("Waveform");
        ImGui.SameLine();
        ImGui.BeginDisabled(formant);
        ImGui.SetNextItemWidth(160);
        if (ImGui.BeginCombo("##wave", p.Waveform.ToString()))
        {
            foreach (var wave in Enum.GetValues<VoiceWaveform>())
                if (ImGui.Selectable(wave.ToString(), wave == p.Waveform)) { _model.Edit(v => v with { Waveform = wave }); Changed(); }
            ImGui.EndCombo();
        }
        Tip("The shape of wave a babble voice is built from." + (formant ? " Formant voices use a human glottal pulse instead." : ""));
        ImGui.EndDisabled();
        Slider("Vowel strength", p.VowelStrength, 0, 1, "%.2f", "How much of the sound is coloured into a vowel. Higher sounds more like speech and less like a beep.",
            (v, x) => v with { VowelStrength = x }, active: !formant);
        Slider("Throat size", p.FormantScale, 0.5f, 2, "%.2f", "1 is average. Below 1 is a bigger, deeper robot; above 1 a smaller, squeakier one.",
            (v, x) => v with { FormantScale = x }, active: formant);
        Slider("Breath", p.NoiseFraction, 0, 1, "%.2f", "How much breath is mixed in. Higher sounds hoarse or whispery.", (v, x) => v with { NoiseFraction = x });
        Slider("Jitter", p.Jitter, 0, 0.05f, "%.3f", "How unevenly each cycle of the voice is timed. 0 is a machine buzz, 0.008 a healthy voice, 0.03 hoarse.",
            (v, x) => v with { Jitter = x }, active: formant);
        Slider("Volume", p.Volume, 0, 1, "%.2f", "How loud this voice is, before the bank's overall volume.", (v, x) => v with { Volume = x });

        Section("Phrasing");
        Slider("Declination", p.Declination, 0, 0.6f, "%.2f", "How far the pitch drifts down over a phrase. 0.2 is a natural fall; more is a weary voice.",
            (v, x) => v with { Declination = x }, active: formant);
        Slider("Accent", p.Accent, 0, 0.5f, "%.2f", "How far the pitch lifts on a stressed syllable. 0.12 is natural; more is excited.",
            (v, x) => v with { Accent = x }, active: formant);

        Section("Variety");
        Heading("Seed");
        ImGui.SameLine();
        var seed = p.Seed;
        ImGui.SetNextItemWidth(160);
        if (ImGui.InputInt("##seed", ref seed, 1, 10)) _model.Edit(v => v with { Seed = Math.Max(0, seed) });
        if (ImGui.IsItemDeactivatedAfterEdit()) Changed();
        Tip("Changes which letter or word gets which pitch, so two voices with the same numbers do not sound the same.");
        ImGui.SameLine();
        if (ImGui.Button("New seed")) { _model.Edit(v => v with { Seed = Random.Shared.Next(1, 10000) }); Changed(); }
        Tip("Pick another seed at random.");
        ImGui.SameLine();
        if (ImGui.Button("Randomize")) { _model.Randomize(); if (_playOnChange) _model.Speak(); }
        Tip("Roll a whole new character for this voice. Undo brings the old one back.");
    }

    private void PreviewPanel()
    {
        if (_model.Voice is not { } voice)
            return;
        Heading("Preview line");
        ImGui.SameLine();
        var text = voice.PreviewText;
        ImGui.SetNextItemWidth(Math.Max(200, ImGui.GetContentRegionAvail().X - 190));
        unsafe
        {
            // While the box has focus, note which part of it is highlighted, so the button can act on it after the box loses focus.
            if (ImGui.InputText("##preview", ref text, 400, ImGuiInputTextFlags.CallbackAlways, NoteSelection)) voice.PreviewText = text;
        }
        if (ImGui.IsItemDeactivatedAfterEdit()) { _model.Commit(); _model.Speak(); }
        Tip("The words spoken when you press Speak. It is saved with the voice, so a game can show it as a sample.");
        ImGui.SameLine();
        ImGui.Checkbox("Speak on change", ref _playOnChange);
        Tip("Speak the line again each time you let go of a slider or choose a voice.");
        if (ImGui.Button("Fix pronunciations")) FixPronunciations(voice);
        Tip("Highlight words in the preview line first. They are given better pronunciations from a built-in list of common words (and their plurals), and the line is spoken again. With nothing highlighted, every word in the line is fixed. Words with no known pronunciation are listed so you can write them on the WORDS tab. Undo takes it back.");
        Waveform(new Vector2(ImGui.GetContentRegionAvail().X, 110));
    }

    // The highlighted part of the preview line, as byte offsets into its UTF-8 text, noted by the input box's callback.
    private int _selectionStart, _selectionEnd;

    private unsafe int NoteSelection(ImGuiInputTextCallbackData* data)
    {
        (_selectionStart, _selectionEnd) = (data->SelectionStart, data->SelectionEnd);
        return 0;
    }

    private void FixPronunciations(NamedVoice voice)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(voice.PreviewText);
        var (from, to) = (Math.Min(_selectionStart, _selectionEnd), Math.Max(_selectionStart, _selectionEnd));
        var highlighted = from < to && to <= bytes.Length;
        if (highlighted) _model.FixPronunciations(System.Text.Encoding.UTF8.GetString(bytes, from, to - from), "the highlighted words");
        else _model.FixPronunciations(voice.PreviewText, "the preview line");
        _selectionStart = _selectionEnd = 0;
    }

    private void Waveform(Vector2 size)
    {
        var origin = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##wave", size);
        var draw = ImGui.GetWindowDrawList();
        var white = ImGui.GetColorU32(Vector4.One);
        draw.AddRect(origin, origin + size, white);
        var samples = _model.Spoken;
        var middle = origin.Y + size.Y / 2;
        draw.AddLine(new Vector2(origin.X, middle), new Vector2(origin.X + size.X, middle), ImGui.GetColorU32(new Vector4(1, 1, 1, 0.25f)));
        if (samples.Length == 0) return;
        var columns = (int)size.X - 2;
        for (var x = 0; x < columns; x++)
        {
            int from = (int)((long)x * samples.Length / columns), to = Math.Max(from + 1, (int)((long)(x + 1) * samples.Length / columns));
            short low = 0, high = 0;
            for (var i = from; i < Math.Min(to, samples.Length); i++)
            {
                low = Math.Min(low, samples[i]);
                high = Math.Max(high, samples[i]);
            }
            var top = middle - high / 32768f * (size.Y / 2 - 3);
            var bottom = middle - low / 32768f * (size.Y / 2 - 3);
            draw.AddLine(new Vector2(origin.X + 1 + x, top), new Vector2(origin.X + 1 + x, Math.Max(bottom, top + 1)), white);
        }
        if (_model.Speaking)
        {
            var at = origin.X + 1 + _model.Progress * columns;
            draw.AddLine(new Vector2(at, origin.Y + 1), new Vector2(at, origin.Y + size.Y - 1), ImGui.GetColorU32(Theme.Legible), 2);
        }
        var seconds = samples.Length / (float)_model.Bank.SampleRate;
        draw.AddText(origin + new Vector2(8, 4), ImGui.GetColorU32(new Vector4(1, 1, 1, 0.6f)), $"{seconds:F2} s");
    }

    // ---- The WORDS tab -------------------------------------------------------------------------------------------

    private void SyncRows()
    {
        var signature = string.Join('\n', _model.Bank.Pronunciations.OrderBy(w => w.Key, StringComparer.OrdinalIgnoreCase).Select(w => w.Key + "=" + w.Value));
        if (signature == _rowsSignature || ImGui.IsAnyItemActive()) return;
        _rowsSignature = signature;
        _rows.Clear();
        foreach (var (word, sounds) in _model.Bank.Pronunciations.OrderBy(w => w.Key, StringComparer.OrdinalIgnoreCase)) _rows.Add((word, sounds));
    }

    private void CommitRows()
    {
        var pronunciations = _model.Bank.Pronunciations;
        pronunciations.Clear();
        foreach (var (word, sounds) in _rows)
            if (word.Trim().Length > 0) pronunciations[word.Trim()] = sounds.Trim();
        _rowsSignature = string.Join('\n', pronunciations.OrderBy(w => w.Key, StringComparer.OrdinalIgnoreCase).Select(w => w.Key + "=" + w.Value));
        _model.Commit();
    }

    // The sounds the spelling rules give a word, such as "K AE T".
    private static string RuleSounds(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var units = new SpeechUnit[LetterToSound.MostUnits(text.Length)];
        var count = LetterToSound.Translate(text, units);
        return string.Join(' ', units.Take(count).Where(u => u.Kind == UnitKind.Sound).Select(u => u.Phoneme.ToString()));
    }

    private void WordsPanel()
    {
        SyncRows();
        ImGui.TextWrapped("Formant voices spell words out with rules, which get some wrong. Write the sounds of a word here and every voice in the bank says it that way. " +
            "A vowel may end in a digit for its stress: 1 is the main stress, 0 is a weak syllable.");
        if (_model.WordsProblem is { } problem)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1, 0.5f, 0.4f, 1));
            ImGui.TextWrapped(problem);
            ImGui.PopStyleColor();
        }

        Section("Try a word");
        ImGui.SetNextItemWidth(220);
        ImGui.InputText("##test", ref _testWord, 60);
        Tip("Type a word to see how the spelling rules say it.");
        ImGui.SameLine();
        ImGui.Text("rules say:  " + RuleSounds(_testWord));
        ImGui.SameLine();
        if (ImGui.Button("Add this word") && _testWord.Trim().Length > 0)
        {
            _rows.Add((_testWord.Trim(), RuleSounds(_testWord)));
            CommitRows();
        }
        Tip("Add the word with the rules' sounds as a starting point to edit.");
        ImGui.SameLine();
        if (ImGui.Button("Speak word")) _model.Speak(_testWord);
        Tip("Say the word with the chosen voice and the dictionary below.");

        Section("Dictionary");
        var remove = -1;
        var changed = false;
        for (var i = 0; i < _rows.Count; i++)
        {
            var (word, sounds) = _rows[i];
            ImGui.SetNextItemWidth(220);
            if (ImGui.InputText($"##word{i}", ref word, 60)) _rows[i] = (word, sounds);
            changed |= ImGui.IsItemDeactivatedAfterEdit();
            ImGui.SameLine();
            ImGui.SetNextItemWidth(420);
            if (ImGui.InputText($"##sounds{i}", ref sounds, 120)) _rows[i] = (word, sounds);
            changed |= ImGui.IsItemDeactivatedAfterEdit();
            ImGui.SameLine();
            if (ImGui.Button($"Remove##{i}")) remove = i;
        }
        if (_rows.Count == 0) ImGui.TextDisabled("No words yet. Every word follows the spelling rules.");
        if (remove >= 0) { _rows.RemoveAt(remove); changed = true; }
        if (changed) CommitRows();

        Section("Sounds");
        ImGui.PushTextWrapPos();
        ImGui.TextUnformatted(string.Join("  ", Enum.GetNames<Phoneme>()));
        ImGui.PopTextWrapPos();
    }

    // ---- The FILES tab -------------------------------------------------------------------------------------------

    private void FilesPanel()
    {
        Section("Project");
        ImGui.TextWrapped(_model.Path is null ? "Not saved yet." : _model.Path);
        if (ImGui.Button("New")) _model.New();
        Tip("Start again with a default Formant and a default Babble voice. Save first if you want to keep this bank.");
        ImGui.SameLine();
        if (ImGui.Button("Open...")) OpenProject();
        Tip("Open a project, or a voices.json from an earlier export.");
        ImGui.SameLine();
        if (ImGui.Button("Save")) SaveProject();
        Tip($"Save the project ({Modifier}+S).");
        ImGui.SameLine();
        if (ImGui.Button("Save as...")) SaveProjectAs();
        Tip("Save the project under another name.");

        Section("Bank");
        ImGui.SetNextItemWidth(160);
        if (ImGui.BeginCombo("Sample rate", $"{_model.Bank.SampleRate} Hz"))
        {
            foreach (var rate in SampleRates)
                if (ImGui.Selectable($"{rate} Hz", rate == _model.Bank.SampleRate)) { _model.Bank.SampleRate = rate; _model.Commit(); }
            ImGui.EndCombo();
        }
        Tip("How many samples a second every voice is made at. 22050 is plenty for speech and keeps buffers small.");
        var volume = _model.Bank.Volume;
        ImGui.SetNextItemWidth(380);
        if (ImGui.SliderFloat("Overall volume", ref volume, 0, 1, "%.2f")) _model.Bank.Volume = volume;
        if (ImGui.IsItemDeactivatedAfterEdit()) _model.Commit();
        Tip("The loudness of all voices together, applied to every line the game speaks.");

        Section("Export");
        ImGui.TextWrapped($"Exports go to {_model.ExportFolder} unless you choose another place.");
        if (ImGui.Button("voices.json...")) ExportAs("Export voices.json", "voices.json", ".json", "Voice bank", _model.ExportJson);
        Tip("The file a game loads: every voice, the sample rate, the volume and the pronunciations. See docs/man/05-game-integration.md.");
        ImGui.SameLine();
        if (ImGui.Button(".vsyn pack...")) ExportAs("Export pack", "voices.vsyn", ".vsyn", "Voice pack", _model.ExportPack);
        Tip("A zip with voices.json, a WAV of each voice's preview line to check your engine against, and a README.");
        ImGui.SameLine();
        ImGui.BeginDisabled(_model.Voice is null);
        if (ImGui.Button("WAV of preview...")) ExportAs("Export WAV", (_model.Voice?.Name ?? "voice") + ".wav", ".wav", "WAV audio", _model.ExportWav);
        ImGui.EndDisabled();
        Tip("The chosen voice speaking its preview line, as a 16-bit mono WAV file.");
    }

    private void ExportAs(string title, string suggested, string extension, string kind, Action<string> write) =>
        Ask(() => FileDialogs.Save(title, _model.ExportFolder, suggested, extension, kind), result =>
        {
            if (result.Path is { } path) write(path);
            else if (result.Error is { } error) _model.Tell(error);
        });

    private void SaveProject()
    {
        if (_model.Path is { } path) _model.SaveTo(path);
        else SaveProjectAs();
    }

    private void SaveProjectAs() =>
        Ask(() => FileDialogs.Save("Save project", _model.ProjectFolder, "voices" + EditorModel.ProjectExtension, EditorModel.ProjectExtension, "Voice project"),
            result =>
            {
                if (result.Path is { } path) _model.SaveTo(path);
                else if (result.Error is { } error) _model.Tell(error);
            });

    private void OpenProject() =>
        Ask(() => FileDialogs.Open("Open project", _model.ProjectFolder, EditorModel.ProjectExtension, "Voice project", ".json"),
            result =>
            {
                if (result.Path is { } path) _model.OpenFrom(path);
                else if (result.Error is { } error) _model.Tell(error);
            });

    // Shown on start-up when the last session left unsaved work.
    private void RecoveryPopup()
    {
        if (_recoverable)
        {
            ImGui.OpenPopup("Recover work");
            _recoverable = false;
        }
        var viewport = ImGui.GetMainViewport();
        var center = viewport.Pos + viewport.Size / 2;
        ImGui.SetNextWindowPos(center, ImGuiCond.Appearing, new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal("Recover work", ImGuiWindowFlags.AlwaysAutoResize)) return;
        ImGui.TextWrapped("The editor closed with work that was not saved. Do you want it back?");
        if (ImGui.Button("Recover"))
        {
            _model.OpenFrom(_model.RecoveryFile);
            _model.Commit();
            _model.DeleteRecovery();
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Discard"))
        {
            _model.DeleteRecovery();
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }
}
