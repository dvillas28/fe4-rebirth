using Fe4.Core.Data;
using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Opening;

/// <summary>
/// One of the screens before a chapter. It paints each frame of the original by itself, pixel by pixel, and puts it on those of the
/// screen. It goes from black to black, so that whatever comes before or after does not matter.
/// </summary>
public abstract partial class OpeningScreen : Control
{
    private const float TicksPerSecond = 60;

    // Only C# has them. See _ExitTree.
    private Image? _image;
    private ImageTexture? _texture;
    private byte[] _pixels = [];

    private double _time;
    private int _ticks;
    private bool _hasStarted;

    protected OpeningScreen()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>What plays from its first frame, or null if the music does not change.</summary>
    public abstract string? Song { get; }

    /// <summary>What else is heard in it.</summary>
    public virtual IEnumerable<string> Effects => [];

    /// <summary>Whether it is black again and there is nothing else to see.</summary>
    public abstract bool IsOver { get; }

    /// <summary>Whether the player can skip it now.</summary>
    public abstract bool CanSkip { get; }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the pictures are not usable.</summary>
    /// <param name="folder">Where the extractor left what it shows.</param>
    public abstract void Load(string folder);

    /// <summary>The player goes on with what it says, if it waits for that.</summary>
    public virtual void Accept()
    {
    }

    /// <summary>Starts to leave, if <see cref="CanSkip"/>.</summary>
    public abstract void Skip();

    public override void _EnterTree()
    {
        GetViewport().SizeChanged += QueueRedraw;
        Resized += QueueRedraw;
    }

    public override void _ExitTree()
    {
        GetViewport().SizeChanged -= QueueRedraw;
        Resized -= QueueRedraw;
        // As in HealGlow, so that the collector of C# does not free them in another thread.
        _texture?.Dispose();
        _image?.Dispose();
        (_texture, _image) = (null, null);
    }

    public override void _Process(double delta)
    {
        if (!_hasStarted)
        {
            // Opening the game's files may have taken some time, which does not count.
            _hasStarted = true;
            if (Song is not null)
            {
                this.Audio()?.Theme(Song);
            }

            return;
        }

        _time += delta * TicksPerSecond;
        // What is lost by adding the frames must not take one away.
        for (; _ticks < (int)(_time + 0.001) && !IsOver; _ticks++)
        {
            Tick();
            QueueRedraw();
        }
    }

    /// <summary>Lets one frame of the original pass.</summary>
    protected abstract void Tick();

    /// <summary>Puts on the screen what the original would show, with the grid that says how large its pixels are.</summary>
    protected void DrawPainted(PixelGrid grid, Vector2I size, Vector2 place, PaintPixels paint)
    {
        if (size.X <= 0 || size.Y <= 0)
        {
            return;
        }

        var length = size.X * size.Y * ConsolePicture.Channels;
        if (_pixels.Length != length)
        {
            _pixels = new byte[length];
        }

        paint(_pixels);
        if (_image is null || _texture is null || _image.GetSize() != size)
        {
            _image ??= new Image();
            _image.SetData(size.X, size.Y, false, Image.Format.Rgba8, _pixels);
            _texture ??= new ImageTexture();
            _texture.SetImage(_image);
        }
        else
        {
            _image.SetData(size.X, size.Y, false, Image.Format.Rgba8, _pixels);
            _texture.Update(_image);
        }

        grid.Draw(this, _texture, new Rect2(Vector2.Zero, size), place);
    }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the file is not usable.</summary>
    /// <param name="folder">Where the extractor left the pictures of the opening.</param>
    /// <param name="size">What it has to measure, or null if it can be any.</param>
    protected static ConsolePicture LoadPicture(string folder, string name, Vector2I? size = null) =>
        LoadPictureAt(OpeningData.PictureFile(folder, name), size);

    /// <summary>The same for a picture that is somewhere else.</summary>
    protected static ConsolePicture LoadPictureAt(string path, Vector2I? size = null)
    {
        using var image = size is { } expected ? PictureFile.LoadImage(path, expected) : PictureFile.LoadImage(path);
        image.Convert(Image.Format.Rgba8);
        return new ConsolePicture(image.GetWidth(), image.GetData());
    }

    protected delegate void PaintPixels(Span<byte> pixels);
}
