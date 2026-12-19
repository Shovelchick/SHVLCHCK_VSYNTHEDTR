// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

namespace SHVLCHCK.Voice.Editor;

/// <summary>How the editor looks. Only the scale for now; the smoke run uses it to render at a known size.</summary>
/// <param name="Scale">How much larger than normal everything is drawn.</param>
internal sealed record EditorSettings(float Scale = 1);
