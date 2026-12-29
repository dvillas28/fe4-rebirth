using Fe4.Extractor;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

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

    public RomSetup()
    {
        RemoveThemeStyleboxOverride("panel");
        ThemeTypeVariation = WindowStyle.Window;
        Theme = SetupStyle.Create(GameSettings.Load().Letters);
        // Only for the frame.
        TextureFilter = TextureFilterEnum.Nearest;
        Lines.TextureFilter = TextureFilterEnum.Linear;
        CustomMinimumSize = new Vector2(Width, 0);
        Lines.AddThemeConstantOverride("separation", 12);
        Lines.AddChild(Text("Prepare game data", WindowStyle.TitleText));
        Lines.AddChild(Styled("Choose your cartridge files (.smc, .sfc or .zip).", WindowStyle.SmallText, WindowStyle.Dim));
        AddPicker("Japanese 1.0", _japanese);
        AddPicker("Project Naga · optional English text", _english);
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

    private void AddPicker(string title, LineEdit field)
    {
        Lines.AddChild(Text(title, WindowStyle.LargeText));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        Lines.AddChild(row);
        field.ClearButtonEnabled = true;
        field.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(field);
        var browse = new Button { Text = "Browse…" };
        row.AddChild(browse);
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
            if (string.IsNullOrWhiteSpace(japanese))
            {
                _status.SetGameText("Choose the Japanese 1.0 ROM to continue.");
                return;
            }

            _start.Disabled = true;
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
                    Extraction.Run(japanese, path, string.IsNullOrWhiteSpace(english) ? null : english, progress)));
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
                    _start.Disabled = false;
                    _progress.Value = 0;
                    _status.SetGameText($"Expected Japanese 1.0 and optional Project Naga. Check files and write access, then retry.\n{error.Message}");
                }
            }
        };
    }
}
