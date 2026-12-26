using Fe4.Core.Data;
using Fe4.Extractor;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game;

public partial class RomSetup : GameWindow
{
    private readonly LineEdit _japanese = new();
    private readonly LineEdit _english = new();
    private readonly ProgressBar _progress = new();
    private readonly Label _status = Text("", SmallText, ProblemColor);
    private readonly Button _start = new() { Text = "Extract data" };

    public RomSetup() : base(Allegiance.Own)
    {
        CustomMinimumSize = new Vector2(740, 0);
        Lines.AddThemeConstantOverride("separation", 12);
        Lines.AddChild(Text("Prepare game data", LargeText));
        Lines.AddChild(Text("Choose your cartridge files (.smc, .sfc or .zip).", SmallText, Dim));
        AddPicker("Japanese 1.0", _japanese);
        AddPicker("Project Naga · optional English text", _english);
        _start.AddThemeFontSizeOverride("font_size", MediumText);
        var style = new StyleBoxFlat { BgColor = Highlight };
        style.SetContentMarginAll(10);
        _start.AddThemeStyleboxOverride("normal", style);
        Lines.AddChild(_start);
        Lines.AddChild(_progress);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Lines.AddChild(_status);
    }

    private void AddPicker(string title, LineEdit field)
    {
        Lines.AddChild(Text(title, MediumText));
        var row = new HBoxContainer();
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
        AddChild(dialog);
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
                    GetParent().QueueFree();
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
