using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Style;

/// <summary>The signs that the game writes and the original does not have. The project draws them, in the line of its letters.</summary>
public static class SignLetters
{
    // The line of the first row of each one, and its strokes. What surrounds them is put around later.
    private static readonly Dictionary<char, (int Top, string[] Rows)> Signs = new()
    {
        ['‹'] = (6, ["..#", ".#.", "#..", ".#.", "..#"]),
        ['›'] = (6, ["#..", ".#.", "..#", ".#.", "#.."]),
        ['<'] = (5, ["...#", "..#.", ".#..", "#...", ".#..", "..#.", "...#"]),
        ['>'] = (5, ["#...", ".#..", "..#.", "...#", "..#.", ".#..", "#..."]),
        ['_'] = (12, ["#####"]),
        ['\\'] = (4, ["#...", "#...", ".#..", ".#..", "..#.", "..#.", "...#", "...#"]),
        ['|'] = (3, ["#", "#", "#", "#", "#", "#", "#", "#", "#", "#"]),
        ['#'] = (5, [".#.#.", ".#.#.", "#####", ".#.#.", "#####", ".#.#.", ".#.#."]),
        ['@'] = (4, [".####.", "#....#", "#.##.#", "#.##.#", "#.####", "#.....", ".####."]),
        ['^'] = (3, [".#.", "#.#"]),
        ['`'] = (3, ["#.", ".#"]),
        ['{'] = (3, ["..#", ".#.", ".#.", ".#.", "#..", ".#.", ".#.", ".#.", "..#"]),
        ['}'] = (3, ["#..", ".#.", ".#.", ".#.", "..#", ".#.", ".#.", ".#.", "#.."]),
        ['→'] = (6, ["....#..", ".....#.", "#######", ".....#.", "....#.."]),
        ['▲'] = (6, ["...#...", "..###..", ".#####.", "#######"]),
        ['▼'] = (6, ["#######", ".#####.", "..###..", "...#..."]),
        ['×'] = (6, ["#...#", ".#.#.", "..#..", ".#.#.", "#...#"]),
        ['…'] = (11, ["#..#..#"]),
        ['−'] = (8, ["#####"]),
        ['–'] = (8, ["#####"]),
        ['—'] = (8, ["##########"]),
    };

    /// <summary>Adds to the letters of the original the signs that they lack, below in the picture.</summary>
    /// <returns>The new ones. Whoever asks has to free the picture.</returns>
    public static (LetterSheet Sheet, Image Picture) AddTo(LetterSheet sheet, Image picture)
    {
        var missing = Signs.Where(sign => !sheet.Letters.Contains(sign.Key)).ToArray();
        var whole = sheet with
        {
            Letters = sheet.Letters + string.Concat(missing.Select(sign => sign.Key)),
            // The edge of a letter is shared with the next one.
            Widths = [.. sheet.Widths, .. missing.Select(sign => sign.Value.Rows[0].Length + 1)],
        };
        var larger = Image.CreateEmpty(picture.GetWidth(), whole.Rows * LetterSheet.Size, false, picture.GetFormat());
        larger.BlitRect(picture, new Rect2I(Vector2I.Zero, picture.GetSize()), Vector2I.Zero);
        for (var i = 0; i < missing.Length; i++)
        {
            var (row, column) = Math.DivRem(sheet.Letters.Length + i, LetterSheet.Columns);
            Draw(larger, new Vector2I(column, row) * LetterSheet.Size + new Vector2I(1, missing[i].Value.Top), missing[i].Value.Rows);
        }

        return (whole, larger);
    }

    private static void Draw(Image picture, Vector2I place, string[] rows)
    {
        for (var y = -1; y <= rows.Length; y++)
        {
            for (var x = -1; x <= rows[0].Length; x++)
            {
                var isStroke = IsStroke(x, y);
                if (isStroke || Enumerable.Range(0, 9).Any(i => IsStroke(x + i % 3 - 1, y + i / 3 - 1)))
                {
                    picture.SetPixelv(place + new Vector2I(x, y), isStroke ? Colors.White : Colors.Black);
                }
            }
        }

        bool IsStroke(int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length && rows[y][x] == '#';
    }
}
