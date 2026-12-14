using Gum.DataTypes;
using Gum.GueDeriving;

namespace Mahjong.Components;

partial class TileGum
{
    /// <summary>The block's silhouette as one shape, so the face and slab show no notch where their rounded corners meet.</summary>
    public const string BodySourceFile = "Tiles/tile-body.svg";

    /// <summary>
    /// <see cref="BodySourceFile"/> stretched over the whole tile, drawn over the Band (which stays for its drop
    /// shadow) and under the Face. Every TileGum gets it, so the board atlas and the title tiles draw the same body.
    /// </summary>
    public SvgRuntime Body { get; private set; } = null!;

    partial void CustomInitialize()
    {
        Body = new SvgRuntime
        {
            SourceFile = BodySourceFile,
            WidthUnits = DimensionUnitType.RelativeToParent,
            Width = 0,
            HeightUnits = DimensionUnitType.RelativeToParent,
            Height = 0,
        };
        Visual.Children.Insert(Visual.Children.IndexOf(Band) + 1, Body);
    }
}
