using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>What the game says after the last chapter it has.</summary>
public static class EndingMenu
{
    /// <param name="leave">Goes back to the title.</param>
    public static ChoiceMenu Create(Action leave)
    {
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 10);
        Add("Thank you for playing!", WindowStyle.TitleText);
        Add("The prologue is as far as this version goes. The rest of the story is on its way.", WindowStyle.SmallText);
        Add("What did you like? What felt wrong? Did anything break?\nTell us here, and say which version you played:", WindowStyle.SmallText);
        Add(About.FeedbackPage["https://".Length..], WindowStyle.SmallText, WindowStyle.Problem);
        Add($"FE4 Rebirth {About.Version}", WindowStyle.SmallText, WindowStyle.Dim);
        // It takes its room from the beginning, so that nothing moves when it says something.
        var status = Add(" ", WindowStyle.SmallText, WindowStyle.Dim);
        return new ChoiceMenu([new Choice("Send feedback", OpenPage), new Choice("Return to title", leave)], selected: 1, above: lines);

        Label Add(string text, int size, string? style = null)
        {
            var label = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", size);
            label.SetGameText(text);
            label.ThemeTypeVariation = style ?? "";
            lines.AddChild(label);
            return label;
        }

        void OpenPage() => status.SetGameText(About.OpenPage(About.FeedbackPage) == Error.Ok
            ? "The page opens in your browser."
            : "The browser could not be opened. Write the address in it yourself.");
    }
}
