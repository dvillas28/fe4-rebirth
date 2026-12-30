using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedOpening(OpeningData Data, IReadOnlyDictionary<string, Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Pictures)
        {
            PngWriter.Write(image, OpeningData.PictureFile(folder, name));
        }
    }
}

/// <summary>Reads what the original shows before and after the narration of the prologue. The narration is in <see cref="NarrationExtractor"/>.</summary>
public sealed class OpeningExtractor(Rom japanese, Rom? english = null)
{
    private const int Prologue = 0;

    public ExtractedOpening Extract()
    {
        var (history, historyPictures) = new HistoryExtractor(japanese, english).Extract();
        // Those of the other chapters are read in the same way.
        var (card, cardPictures) = new CardExtractor(japanese, english).Extract(Prologue);
        var pictures = historyPictures.Concat(cardPictures).ToDictionary();
        return new ExtractedOpening(new OpeningData([.. pictures.Keys], history, card), pictures);
    }
}
