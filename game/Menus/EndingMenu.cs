using Fe4.Game.Play;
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
        Add("Thank you for playing!", 26, Colors.White);
        Add("The prologue is as far as this version goes. The rest of the story is on its way.", 18, Colors.White);
        Add("What did you like? What felt wrong? Did anything break?\nTell us here, and say which version you played:", 18, Colors.White);
        Add(About.FeedbackPage["https://".Length..], 20, new Color(0.98f, 0.8f, 0.4f));
        Add($"FE4 Rebirth {About.Version}", 18, new Color(0.76f, 0.78f, 0.85f));
        // It takes its room from the beginning, so that nothing moves when it says something.
        var status = Add(" ", 18, new Color(0.76f, 0.78f, 0.85f));
        return new ChoiceMenu([new Choice("Send feedback", OpenPage), new Choice("Return to title", leave)], selected: 1, above: lines);

        Label Add(string text, int size, Color color)
        {
            var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color);
            lines.AddChild(label);
            return label;
        }

        void OpenPage() => status.Text = About.OpenPage(About.FeedbackPage) == Error.Ok
            ? "The page opens in your browser."
            : "The browser could not be opened. Write the address in it yourself.";
    }
}
