using Fe4.Extractor;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Fe4.Game;

/// <summary>Asks for the ROMs, and extracts what the game needs from them.</summary>
public partial class RomSetup : GameWindow
{
    private const int Width = 780;

    // What is left of the lowest screen, with some room around the window. A path can be very long.
    private const int MessageHeight = 160;
    private const int LineStep = 34;

    private readonly LineEdit _japanese = new();
    private readonly LineEdit _english = new();
    private readonly ProgressBar _progress = new();
    private readonly ScrollContainer _message;
    private readonly Label _status = Styled("", WindowStyle.SmallText, WindowStyle.Problem);
    private readonly Button _start = new() { Text = "Extract data" };
    // Only on a phone.
    private readonly List<PhoneRom>? _phoneRoms;

    /// <param name="onPhone">Whether the system chooses the files. It gives an address that only Godot can read, and not a path.</param>
    public RomSetup(bool onPhone = false)
    {
        ThemeTypeVariation = WindowStyle.Window;
        Theme = SetupStyle.Create(GameSettings.Load().Letters);
        // Only for the frame.
        TextureFilter = TextureFilterEnum.Nearest;
        Lines.TextureFilter = TextureFilterEnum.Linear;
        CustomMinimumSize = new Vector2(Width, 0);
        Lines.AddThemeConstantOverride("separation", 12);
        Lines.AddChild(Text("Prepare game data", WindowStyle.TitleText));
        Lines.AddChild(Styled("Choose your cartridge files (.smc, .sfc or .zip).", WindowStyle.SmallText, WindowStyle.Dim));
        const string japanese = "Japanese 1.0";
        const string english = "Project Naga · optional English text";
        if (onPhone)
        {
            _phoneRoms = [AddPhonePicker(japanese, _japanese, SupportedRoms.Japanese), AddPhonePicker(english, _english, SupportedRoms.English)];
        }
        else
        {
            AddPicker(japanese, _japanese);
            AddPicker(english, _english);
        }

        Lines.AddChild(_start);
        Lines.AddChild(_progress);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _message = Scrolling(_status);
        var place = new PanelContainer { ThemeTypeVariation = SetupStyle.Message };
        place.AddChild(_message);
        _message.FocusEntered += () => place.ThemeTypeVariation = SetupStyle.FocusedMessage;
        _message.FocusExited += () => place.ThemeTypeVariation = SetupStyle.Message;
        _message.GuiInput += ScrollMessage;
        Lines.AddChild(place);
        // As tall as what it says, while it fits.
        _status.MinimumSizeChanged += FitMessage;
        _status.Resized += FitMessage;
        FitMessage();
    }

    private void FitMessage()
    {
        var height = _status.GetCombinedMinimumSize().Y;
        _message.CustomMinimumSize = new Vector2(0, Math.Min(MessageHeight, height));
        // Only what has more to show has something to do with the keys.
        _message.FocusMode = height > MessageHeight ? FocusModeEnum.All : FocusModeEnum.None;
    }

    /// <summary>The mouse already does it by itself. At the ends, the keys go on to the next control.</summary>
    private void ScrollMessage(InputEvent input)
    {
        var step = input.IsActionPressed("ui_down", allowEcho: true) ? LineStep
            : input.IsActionPressed("ui_up", allowEcho: true) ? -LineStep
            : input.IsActionPressed("ui_page_down", allowEcho: true) ? MessageHeight - LineStep
            : input.IsActionPressed("ui_page_up", allowEcho: true) ? LineStep - MessageHeight
            : input.IsActionPressed("ui_end") ? (int)_status.Size.Y
            : input.IsActionPressed("ui_home") ? -(int)_status.Size.Y
            : 0;
        var before = _message.ScrollVertical;
        _message.ScrollVertical += step;
        if (_message.ScrollVertical != before)
        {
            _message.AcceptEvent();
        }
    }

    private Button AddRow(string title, LineEdit field)
    {
        Lines.AddChild(Text(title, WindowStyle.LargeText));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        Lines.AddChild(row);
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(field);
        var browse = new Button { Text = "Browse…" };
        row.AddChild(browse);
        return browse;
    }

    private PhoneRom AddPhonePicker(string title, LineEdit field, Func<Rom, string, Rom> check)
    {
        // It only shows if there is one. To write in it would bring the keyboard.
        field.Editable = false;
        field.FocusMode = FocusModeEnum.None;
        field.MouseFilter = MouseFilterEnum.Ignore;
        var rom = new PhoneRom(field, AddRow(title, field), check);
        rom.Browse.Pressed += () =>
        {
            // Godot only answers to the last one that opened, so the other has to wait.
            SetBusy(true);
            // Without a filter, because Android does not know the type of a ROM and would not let choose it.
            var error = DisplayServer.FileDialogShow(title, "", "", false, DisplayServer.FileDialogMode.OpenFile, [],
                Callable.From((bool chosen, string[] paths, int _) =>
                {
                    if (!IsInstanceValid(this))
                    {
                        return;
                    }

                    SetBusy(false);
                    if (chosen && paths.Length == 1)
                    {
                        Choose(rom, paths[0]);
                    }
                }));
            if (error != Error.Ok)
            {
                SetBusy(false);
                _status.SetGameText($"The files of the phone could not be opened ({error}). Retry.");
            }
        };
        return rom;
    }

    /// <summary>What the file of the first ROM, or of the optional one, does on a phone.</summary>
    internal void Choose(bool optional, string path) => Choose(_phoneRoms![optional ? 1 : 0], path);

    /// <summary>Reads the file at once, because the permission to do it can end with the game, and says if it is not the ROM.</summary>
    private void Choose(PhoneRom rom, string path)
    {
        try
        {
            rom.Set(null);
            rom.Set(rom.Check(Rom.Read(ReadFile(path)), "This file"));
            _status.SetGameText("");
        }
        catch (Exception error)
        {
            _status.SetGameText(error.Message);
        }
    }

    private static byte[] ReadFile(string path)
    {
        // In this thread, because one of .NET that uses Android has to say so before it ends.
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read)
            ?? throw new IOException($"The file could not be read ({FileAccess.GetOpenError()}). Copy it to the phone and choose it again.");
        var length = file.GetLength();
        if (length > Rom.MaxFileSize)
        {
            throw new RomException("This file is too large to be a SNES ROM.");
        }

        var bytes = file.GetBuffer((long)length);
        return bytes.Length > 0 && (ulong)bytes.Length == length
            ? bytes
            : throw new IOException("The file could not be read whole. Copy it to the phone and choose it again.");
    }

    private void AddPicker(string title, LineEdit field)
    {
        field.ClearButtonEnabled = true;
        var browse = AddRow(title, field);
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Title = title,
            Filters = ["*.smc,*.sfc,*.zip ; ROM files"]
        };
        // It has a dark background of its own. A node that is not a control keeps the colors of this window from it.
        var apart = new Node();
        AddChild(apart);
        apart.AddChild(dialog);
        browse.Pressed += () => dialog.PopupCenteredRatio();
        dialog.FileSelected += path => field.Text = path;
    }

    public void Configure(DataInstallation data, string message, Action<string> open)
    {
        _status.SetGameText(message);
        _start.Pressed += async () =>
        {
            var japanese = _japanese.Text;
            var english = _english.Text;
            if (_phoneRoms is null ? string.IsNullOrWhiteSpace(japanese) : _phoneRoms[0].Rom is null)
            {
                _status.SetGameText("Choose the Japanese 1.0 ROM to continue.");
                return;
            }

            SetBusy(true);
            _status.SetGameText("Extracting game data…");
            var progress = new Progress<int>(value =>
            {
                if (IsInstanceValid(this))
                {
                    _progress.Value = value;
                }
            });
            try
            {
                var folder = await Task.Run(() => data.Install(path =>
                {
                    if (_phoneRoms is [{ Rom: { } rom }, var optional])
                    {
                        Extraction.Run(rom, path, optional.Rom, progress);
                    }
                    else
                    {
                        Extraction.Run(japanese, path, string.IsNullOrWhiteSpace(english) ? null : english, progress);
                    }
                }));
                if (IsInstanceValid(this))
                {
                    _progress.Value = 100;
                    GetParent().GetParent().QueueFree();
                    open(folder);
                }
            }
            catch (Exception error)
            {
                if (IsInstanceValid(this))
                {
                    SetBusy(false);
                    _progress.Value = 0;
                    _status.SetGameText(_phoneRoms is null
                        ? $"Expected Japanese 1.0 and optional Project Naga. Check files and write access, then retry.\n{error.Message}"
                        : DataInstallation.IsDiskFull(error)
                        ? "There is not enough space on the phone. Free at least 200 MB and retry."
                        : $"The data could not be extracted. Retry.\n{error.Message}");
                }
            }
        };
    }

    private void SetBusy(bool busy)
    {
        _start.Disabled = busy;
        foreach (var rom in _phoneRoms ?? [])
        {
            rom.Browse.Disabled = busy;
        }
    }

    /// <summary>A ROM that is chosen on a phone. It stays in memory, so nothing has to be copied or deleted.</summary>
    private sealed class PhoneRom
    {
        private readonly LineEdit _field;

        public PhoneRom(LineEdit field, Button browse, Func<Rom, string, Rom> check)
        {
            (_field, Browse, Check) = (field, browse, check);
            Set(null);
        }

        public Button Browse { get; }

        public Func<Rom, string, Rom> Check { get; }

        public Rom? Rom { get; private set; }

        public void Set(Rom? rom)
        {
            Rom = rom;
            _field.Text = rom is null ? "Not chosen" : "Ready";
        }
    }
}
