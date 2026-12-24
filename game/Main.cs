using Fe4.Core.Data;
using Godot;

namespace Fe4.Game;

/// <summary>A placeholder that shows the extracted data reaches the game.</summary>
public partial class Main : Control
{
    // Only valid when run from the repository. Exported builds will need a user folder.
    private const string DataFolder = "res://../extracted";

    public override void _Ready()
    {
        var status = GetNode<Label>("Status");
        try
        {
            var data = GameData.Load(ProjectSettings.GlobalizePath(DataFolder));
            var first = data.Characters[0];
            status.Text = $"{data.Characters.Count} characters, {data.Classes.Count} classes, "
                + $"{data.Items.Count} items\n{first.EnglishName ?? first.JapaneseName}, level {first.Level}";
            GD.Print(status.Text);
        }
        catch (IOException error)
        {
            status.Text = "No game data found. Run the extractor first.";
            GD.PushError(error.Message);
        }
    }
}
