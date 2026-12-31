using Fe4.Core.Data;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The letters of the original in place of the game's own.</summary>
public partial class InputCheck
{
    // With which letters the game opens after DeleteSettings.
    private TextFont _font = TextFont.Modern;

    /// <summary>Runs the checks of other parts with the letters of the original. None of the texts that they show may lack a letter.</summary>
    private async Task WithOriginalLetters(params Func<Task>[] checks)
    {
        var lacking = new HashSet<string>();
        LabelText.Lacking += Add;
        _font = TextFont.Original;
        DeleteSettings();
        try
        {
            foreach (var check in checks)
            {
                await Run(check, check.Method.Name);
                CheckFonts(this, check.Method.Name);
            }
        }
        finally
        {
            LabelText.Lacking -= Add;
            _font = TextFont.Modern;
            DeleteSettings();
        }

        // The checks put Japanese names in English sentences, but the game only does it without the English ROM, where the letters of the
        // sentence are missing.
        lacking.RemoveWhere(text => text.Any(letter => letter > '\u3000') && text.Any(char.IsAsciiLetterLower));
        Check(lacking.Count == 0, $"The original lacks letters of: {string.Join(" | ", lacking)}");

        void Add(string text) => lacking.Add(text);
    }

    /// <summary>Every text goes through <see cref="LabelText"/>, so all of them have the letters that go with the option.</summary>
    private void CheckFonts(Node screen, string where)
    {
        foreach (var label in LabelsIn(screen))
        {
            var font = label.GetThemeFont("font");
            Check(
                font == LabelText.FontFor(label.Text, label.GetThemeFontSize("font_size")) && (label.HasMeta(LabelText.KeepsFilter) || label.TextureFilter == LabelText.FilterFor(font)),
                $"\"{label.Text}\" has other letters in {where}");
        }
    }

    /// <summary>The option changes at once all that is on the screen, and it is still there when the game opens again.</summary>
    private async Task CheckFontOption()
    {
        await OpenTitle();
        var keyboard = new Keyboard(this);
        await keyboard.ChooseInTitle("Options");
        var labels = LabelsIn(this).Count();
        Check(LabelText.Original is null && GameSettings.Load().Font == TextFont.Modern && !HasOriginal());
        await keyboard.ChooseInTitle("Font");
        Check(GameSettings.Load().Font == TextFont.Original && HasOriginal() && LabelsIn(this).Count() == labels);
        CheckFonts(this, "the title");
        await OpenGame();
        Check(HasOriginal());
        await keyboard.OpenMapMenu();
        await keyboard.ChooseOption("Options");
        CheckFonts(this, "the map");
        await keyboard.ChooseOption("Font");
        Check(GameSettings.Load().Font == TextFont.Modern && !HasOriginal());
        CheckFonts(this, "the map, again as before");
        DeleteSettings();

        bool HasOriginal() => LabelsIn(this).Where(label => label.Text.Length > 0).All(label => LabelText.IsOriginal(label.GetThemeFont("font")))
            || (LabelsIn(this).Any(label => LabelText.IsOriginal(label.GetThemeFont("font"))) ? throw new InvalidOperationException("Only some texts have the letters of the original.") : false);
    }

    /// <summary>Each pixel of the letters takes a whole number of the screen's, and a line measures what the original says.</summary>
    private async Task CheckLetterPixels()
    {
        await OpenTitle();
        var folder = Path.Combine(DataFolder, "letters");
        var data = LetterData.Load(folder);
        using var letters = new OriginalLetters(folder);
        var ascii = string.Concat(Enumerable.Range(' ', '~' - ' ' + 1).Select(code => (char)code));
        Check(letters.FontFor(ascii, WindowStyle.SmallText) is not null, "A path could have a letter that is missing");
        foreach (var size in StyleSizes.Append(new(640, 360)))
        {
            GetWindow().Size = size;
            await Frames(2);
            var toScreen = GetViewport().GetFinalTransform().Scale.X;
            letters.Fit(toScreen);
            foreach (var (text, sheet) in new[] { ("Sigurd 35/35", data.English!), ("いう", data.Japanese), ("シグルド", data.Japanese), ("神何会", data.Japanese) })
            {
                foreach (var (textSize, pixel) in new[] { (WindowStyle.SmallText, 2), (DialogueSide.FontSize, 3) })
                {
                    var font = letters.FontFor(text, textSize)!;
                    var width = font.GetStringSize(text, fontSize: textSize).X * toScreen;
                    var expected = text.Sum(letter => sheet.Widths[sheet.Letters.IndexOf(letter)]) - CloserIn(text, sheet);
                    var taken = width / expected;
                    var whole = Math.Round(taken);
                    Check(
                        // Godot rounds the size of a text up, and each letter to a part of a unit.
                        width - expected * whole >= -0.3 && width - expected * whole <= toScreen + 0.01 && (whole == 1 || (whole <= pixel * toScreen * 1.15 && whole > pixel * toScreen - 1)),
                        $"A pixel of \"{text}\" takes {taken} in {size}, for {pixel * toScreen}");
                }
            }
        }

        static int CloserIn(string text, LetterSheet sheet) =>
            text.Zip(text.Skip(1)).Count(pair => sheet.Closer.Any(closer => closer.Next == pair.Second && closer.Before.Contains(pair.First)));
    }
}
