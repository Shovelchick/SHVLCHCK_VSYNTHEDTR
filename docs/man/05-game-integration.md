# Game integration: voices.json

`voices.json` is versioned. `version` is 1; it goes up only when a field changes meaning or is removed, so a loader should refuse a version it does not know and ignore fields it does not know.

```json
{
  "version": 1,
  "sampleRate": 22050,
  "volume": 0.6,
  "voices": [
    {
      "name": "Zombie",
      "engine": "formant",
      "seed": 7,
      "pitch":   { "hertz": 95, "variance": 0.1, "glide": 0.05 },
      "timing":  { "syllable": 0.11, "wordGap": 0.18, "sentenceGap": 0.4 },
      "tone":    { "waveform": "sawtooth", "vowelStrength": 0.85, "breath": 0.12, "formantScale": 0.85, "jitter": 0.008, "consonantHiss": 1, "volume": 0.8 },
      "prosody": { "declination": 0.2, "accent": 0.12 },
      "preview": "Brains. We want brains."
    }
  ],
  "pronunciations": { "zombie": "Z AA M B IY0" }
}
```

| Field | Meaning | Range |
|---|---|---|
| `engine` | `babble` or `formant` | |
| `pitch.hertz` | middle pitch | 40 to 2000 |
| `pitch.variance` | how far each letter (babble) or word (formant) strays from the middle | 0 to 1 |
| `pitch.glide` | babble: bend within a letter. Formant: rise of a question | 0 to 1 |
| `timing.*` | seconds per letter or sound, per space, per sentence mark | 0.02 to 1, 0 to 2, 0 to 2 |
| `tone.waveform` | babble wave: `sine`, `triangle`, `square`, `sawtooth` | |
| `tone.vowelStrength` | babble only | 0 to 1 |
| `tone.breath` | noise mixed in | 0 to 1 |
| `tone.formantScale` | formant only; throat size | 0.5 to 2 |
| `tone.consonantHiss` | how much of the noise of consonants (h, th, s, t, d) is heard; optional, 1 if left out | 0 to 1 |
| `tone.jitter` | formant only | 0 to 0.05 |
| `tone.volume` | this voice's loudness before the bank volume | 0 to 1 |
| `prosody.*` | formant only; pitch fall over a phrase, lift on a stressed syllable | 0 to 0.6, 0 to 0.5 |
| `pronunciations` | word to space-separated sounds; a vowel may end in a stress digit (1 main, 0 weak) | |

The sounds are the names of the `Phoneme` enum in `SHVLCHCK.Voice.Synth` (also listed on the WORDS tab).

To speak a line, add a reference to `SHVLCHCK.Voice.Core` and `SHVLCHCK.Voice.Synth`, then:

```csharp
var bank = VoicesFile.FromJson(File.ReadAllText("voices.json"));
var voice = bank.Find("Zombie")!.Profile;
var lexicon = Lexicon.From(bank.Pronunciations, "voices.json");
var samples = new short[VoiceSynthesizer.SampleCount(text, voice, bank.SampleRate, lexicon)];
VoiceSynthesizer.Render(text, voice, bank.SampleRate, bank.Volume, samples, lexicon);
// samples: 16-bit mono at bank.SampleRate
```

A `.vsyn` pack also holds a WAV of each voice's preview line; compare your engine's output with it to check a port.
