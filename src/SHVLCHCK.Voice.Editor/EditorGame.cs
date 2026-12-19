// SHVLCHCK_VSYNTHEDTR
// Copyright 2026 A Pretty Cool Program: https://github.com/APrettyCoolProgram
// Distributed under the Apache 2.0 License: https://www.apache.org/licenses/LICENSE-2.0

using System.Numerics;
using Hexa.NET.ImGui;
using Microsoft.Xna.Framework.Input;
using Xna = Microsoft.Xna.Framework;

namespace SHVLCHCK.Voice.Editor;

/// <summary>The editor window: choose a voice, shape it, hear it and export the bank.</summary>
internal sealed partial class EditorGame : Xna.Game
{
    private const int ContentWidth = 1100;
    private const float FontSize = 17;

    private static readonly (ImGuiKey Key, Keys Source)[] EditKeys =
    [
        (ImGuiKey.Backspace, Keys.Back), (ImGuiKey.Delete, Keys.Delete), (ImGuiKey.Enter, Keys.Enter),
        (ImGuiKey.LeftArrow, Keys.Left), (ImGuiKey.RightArrow, Keys.Right), (ImGuiKey.Tab, Keys.Tab),
        (ImGuiKey.Escape, Keys.Escape), (ImGuiKey.A, Keys.A), (ImGuiKey.Z, Keys.Z), (ImGuiKey.Y, Keys.Y),
        (ImGuiKey.UpArrow, Keys.Up), (ImGuiKey.DownArrow, Keys.Down), (ImGuiKey.S, Keys.S),
        (ImGuiKey.F5, Keys.F5), (ImGuiKey.F6, Keys.F6), (ImGuiKey.C, Keys.C), (ImGuiKey.V, Keys.V),
        (ImGuiKey.X, Keys.X), (ImGuiKey.Home, Keys.Home), (ImGuiKey.End, Keys.End),
    ];

    // The key held for shortcuts: ImGui takes the Command key for it on a Mac.
    private static readonly string Modifier = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";

    // Beside the program, so the editor is portable.
    private static string Beside(string name) => Path.Combine(AppContext.BaseDirectory, name);

    private readonly EditorModel _model;
    private readonly string? _smokeScreenshot;
    private readonly EditorSettings _settings;
    private ImGuiRenderer _renderer = null!;
    private Page _page = Page.Voice;
    private Page? _wantedPage;
    private int _wheel, _frame;
    private float _contentWidth = ContentWidth;
    private Task<DialogResult>? _dialog;
    private Action<DialogResult>? _dialogDone;
    private readonly List<Xna.Color[]> _captures = [];

    // The tabs along the top.
    private enum Page { Voice, Words, Files }

    private static readonly Page[] TourPages = [Page.Voice, Page.Words, Page.Files];

    /// <param name="smokeScreenshot">When given, the editor shows each tab, saves screenshots next to this path and exits.</param>
    /// <param name="look">The appearance, or null for the usual.</param>
    public EditorGame(string? smokeScreenshot = null, EditorSettings? look = null)
    {
        _smokeScreenshot = smokeScreenshot;
        _settings = look ?? new EditorSettings();
        // The unattended check must not touch the person's projects or recovery file.
        var scratch = smokeScreenshot is null ? null : Directory.CreateTempSubdirectory("shvlchck-voice").FullName;
        _model = new EditorModel(
            scratch ?? Beside("projects"), scratch is null ? Beside("exports") : Path.Combine(scratch, "exports"),
            scratch ?? Beside("autosave"));
        _model.Start();
        _ = new Xna.GraphicsDeviceManager(this) { PreferredBackBufferWidth = ContentWidth + 60, PreferredBackBufferHeight = 820 };
        var version = typeof(EditorGame).Assembly.GetName().Version;
        Window.Title = version is null ? "SHVLCHCK_VSYNTHEDTR" : $"SHVLCHCK_VSYNTHEDTR v{version.Major}.{version.Minor}.{version.Build}";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        if (smokeScreenshot is null && File.Exists(_model.RecoveryFile)) _recoverable = true;
    }

    private bool _recoverable;

    protected override unsafe void LoadContent()
    {
        ImGui.CreateContext();
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset | ImGuiBackendFlags.RendererHasTextures;
        AddFont(io, "Roboto-Regular.ttf", FontSize);
        Theme.Bold = AddFont(io, "Roboto-Bold.ttf", FontSize);
        Theme.Apply();
        MacClipboard.Attach();
        MacClipboard.SetMinimumSize(Window.Handle, ContentWidth, 1);
        Window.TextInput += (_, e) => { if (!char.IsControl(e.Character)) ImGui.GetIO().AddInputCharacter(e.Character); };
        _renderer = new ImGuiRenderer(GraphicsDevice);
    }

    // Adds a font stored in the program. Dear ImGui takes the memory and frees it itself, so it comes from its allocator.
    private static unsafe ImFontPtr AddFont(ImGuiIOPtr io, string name, float size)
    {
        using var stream = typeof(EditorGame).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"The font {name} is missing from the program.");
        var length = checked((int)stream.Length);
        var memory = ImGui.MemAlloc((nuint)length);
        stream.ReadExactly(new Span<byte>(memory, length));
        return io.Fonts.AddFontFromMemoryTTF(memory, length, size);
    }

    protected override void Update(Xna.GameTime gameTime)
    {
        _model.Autosave();
        FinishDialog();
        base.Update(gameTime);
    }

    protected override void Draw(Xna.GameTime gameTime)
    {
        var density = HighResolution.Prepare(GraphicsDevice, Window.ClientBounds);
        var width = GraphicsDevice.PresentationParameters.BackBufferWidth;
        var height = GraphicsDevice.PresentationParameters.BackBufferHeight;
        var io = ImGui.GetIO();
        var scale = _settings.Scale * density;
        io.DisplaySize = new Vector2(width / scale, height / scale);
        io.DisplayFramebufferScale = new Vector2(scale, scale);
        io.DeltaTime = Math.Max((float)gameTime.ElapsedGameTime.TotalSeconds, 1f / 240);
        ReadInput(io);

        ImGui.NewFrame();
        Layout((int)(width / scale), (int)(height / scale));
        ImGui.Render();

        GraphicsDevice.Clear(Xna.Color.Black);
        _renderer.Render(ImGui.GetDrawData(), width, height, scale);
        _frame++;
        if (_smokeScreenshot is not null) Tour(width, height);
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        _model.Stop();
        if (_model.Dirty) _model.Autosave(force: true);
        else _model.DeleteRecovery();
    }

    private void ReadInput(ImGuiIOPtr io)
    {
        var mouse = Mouse.GetState();
        var keyboard = Keyboard.GetState();
        var position = new Vector2(mouse.X, mouse.Y) / _settings.Scale;
        io.AddMousePosEvent(position.X, position.Y);
        io.AddMouseButtonEvent(0, IsActive && mouse.LeftButton == ButtonState.Pressed);
        io.AddMouseWheelEvent(0, (mouse.ScrollWheelValue - _wheel) / 120f);
        _wheel = mouse.ScrollWheelValue;
        foreach (var (key, source) in EditKeys) io.AddKeyEvent(key, IsActive && keyboard.IsKeyDown(source));
        io.AddKeyEvent(ImGuiKey.ModCtrl, IsActive && (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl)));
        // The Command key on a Mac, which ImGui uses there for copy, paste, undo and the like.
        io.AddKeyEvent(ImGuiKey.ModSuper, IsActive && (keyboard.IsKeyDown(Keys.LeftWindows) || keyboard.IsKeyDown(Keys.RightWindows)));
        io.AddKeyEvent(ImGuiKey.ModShift, IsActive && (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift)));
    }

    private void Layout(int width, int height)
    {
        Shortcuts();
        // The editor is never wider than ContentWidth. A wider window shows black bars on either side of it.
        var shown = Math.Min(width, ContentWidth);
        var left = (width - shown) / 2;
        var strip = StripHeight(shown);
        _contentWidth = shown - ImGui.GetStyle().WindowPadding.X * 2;
        ImGui.SetNextWindowPos(new Vector2(left, 0));
        ImGui.SetNextWindowSize(new Vector2(shown, height - strip));
        ImGui.Begin("editor", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse
            | ImGuiWindowFlags.NoMove);
        RecoveryPopup();
        TopBar();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 6);
        if (ImGui.BeginTabBar("tabs"))
        {
            if (Tab(Page.Voice, "Choose a voice, shape it with the sliders and hear it speak."))
            {
                VoicePanel();
                ImGui.EndTabItem();
            }
            if (Tab(Page.Words, "Write out how particular words are pronounced, for formant voices."))
            {
                WordsPanel();
                ImGui.EndTabItem();
            }
            if (Tab(Page.Files, "Save and open projects, and export voices.json, a .vsyn pack or a WAV."))
            {
                FilesPanel();
                ImGui.EndTabItem();
            }
            ImGui.EndTabBar();
        }
        ImGui.End();
        BottomStrip(new Vector2(left, height - strip), new Vector2(shown, strip));
    }

    private void Shortcuts()
    {
        var io = ImGui.GetIO();
        if (ImGui.IsKeyPressed(ImGuiKey.F5, false)) _model.Speak();
        if (ImGui.IsKeyPressed(ImGuiKey.F6, false)) _model.Stop();
        if (!io.KeyCtrl && !io.KeySuper) return;
        if (ImGui.IsKeyPressed(ImGuiKey.S, false)) SaveProject();
        // While typing, undo belongs to the text box.
        if (io.WantTextInput) return;
        if (ImGui.IsKeyPressed(ImGuiKey.Z, false)) Undo();
        if (ImGui.IsKeyPressed(ImGuiKey.Y, false)) Redo();
    }

    private void Undo()
    {
        _model.Undo();
        _renameFor = null;
    }

    private void Redo()
    {
        _model.Redo();
        _renameFor = null;
    }

    private bool Tab(Page page, string tip)
    {
        var flags = _wantedPage == page ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        var open = ImGui.BeginTabItem(page.ToString().ToUpperInvariant() + "###" + page, flags);
        Tip(tip);
        if (open) _page = page;
        return open;
    }

    // Opens a native dialog off the UI thread, and calls back on the next update after it closes.
    private void Ask(Func<DialogResult> show, Action<DialogResult> done)
    {
        if (_dialog is not null) return;
        _dialogDone = done;
        _dialog = Task.Run(() =>
        {
            try { return show(); }
            catch (Exception e) { return new DialogResult(null, e.Message); }
        });
    }

    private void FinishDialog()
    {
        if (_dialog is not { IsCompleted: true } finished) return;
        var done = _dialogDone;
        (_dialog, _dialogDone) = (null, null);
        done?.Invoke(finished.Result);
    }

    private Xna.Color[] Capture(int width, int height)
    {
        var pixels = new Xna.Color[width * height];
        GraphicsDevice.GetBackBufferData(pixels);
        return pixels;
    }

    // Visits each tab in turn, takes a screenshot of each and exits.
    private void Tour(int width, int height)
    {
        const int Settle = 12;
        var step = _frame / Settle;
        if (_frame == 6) _model.Speak("Brains. We want brains.");
        if (_frame % Settle == 0 && step >= 1 && step <= TourPages.Length)
        {
            _captures.Add(Capture(width, height));
            
        }
        if (step < TourPages.Length) _wantedPage = TourPages[step];
        if (step <= TourPages.Length) return;
        string[] names = [".png", ".words.png", ".files.png"];
        for (var i = 0; i < names.Length; i++)
        {
            using var image = new Xna.Graphics.Texture2D(GraphicsDevice, width, height);
            image.SetData(_captures[i]);
            using var file = File.Create(Path.ChangeExtension(_smokeScreenshot!, names[i]));
            image.SaveAsPng(file, width, height);
        }
        Console.WriteLine($"voices={_model.Bank.Voices.Count} spoken={_model.Spoken.Length} tab={_page} message={_model.Message}");
        Exit();
    }
}
