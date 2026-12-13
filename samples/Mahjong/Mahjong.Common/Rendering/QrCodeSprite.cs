using Gum.GueDeriving;
using Mahjong.Logic;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong.Rendering;

/// <summary>
/// Shows a <see cref="QrCode"/> in a Gum sprite, drawn at whole pixels per module so a phone camera reads
/// it cleanly. The sprite's authored width is the largest size it may take; call <see cref="Update"/>
/// every frame it shows and it re-renders the texture when the window scale changes. The code is built on the
/// first <see cref="Update"/>, not at construction, so a screen that never shows it never pays for it.
/// </summary>
public sealed class QrCodeSprite : IDisposable
{
    // Near-black on white: scanners want the strongest contrast, and dark-on-light (not inverted).
    private static readonly Color Dark = new(0x12, 0x18, 0x30);
    private static readonly Color Light = Color.White;

    private readonly string _text;
    private QrCode? _code;
    private readonly SpriteRuntime _sprite;
    private readonly float _maxSize;
    private Texture2D? _texture;
    private float _renderedPixelsPerUnit;

    public QrCodeSprite(SpriteRuntime sprite, string text)
    {
        _text = text;
        _sprite = sprite;
        _maxSize = sprite.Width;
    }

    /// <param name="pixelsPerUnit">Screen pixels per Gum unit for the sprite's root (the HUD scale for a screen-space layer).</param>
    public void Update(GraphicsDevice device, float pixelsPerUnit)
    {
        if (pixelsPerUnit == _renderedPixelsPerUnit || pixelsPerUnit <= 0) return;
        _renderedPixelsPerUnit = pixelsPerUnit;
        _code ??= new QrCode(_text);

        int pixelsPerModule = _code.PixelsPerModule(_maxSize * pixelsPerUnit);
        int side = _code.Size * pixelsPerModule;
        _texture?.Dispose();
        _texture = new Texture2D(device, side, side);
        _texture.SetData(_code.Rasterize(pixelsPerModule, Dark, Light));
        _sprite.Texture = _texture;
        _sprite.Width = side / pixelsPerUnit;
        _sprite.Height = side / pixelsPerUnit;
    }

    public void Dispose() => _texture?.Dispose();
}
