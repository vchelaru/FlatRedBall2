using FlatRedBall2;
using FlatRedBall2.Rendering;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>
/// The field fill, drawn behind the balls, and its frame, drawn in front of them so balls at the walls
/// or scrolling past the bottom are hidden under it.
/// </summary>
public class Playfield : Entity
{
    internal PlayfieldGum Field { get; private set; } = null!;
    internal PlayfieldFrameGum Frame { get; private set; } = null!;

    /// <summary>Set through <c>Create</c>'s configure callback: a layer drawn above the balls.</summary>
    public Layer FrameLayer { get; set; } = null!;

    public override void CustomInitialize()
    {
        Field = new PlayfieldGum();
        Add(Field);
        Frame = new PlayfieldFrameGum();
        Add(Frame, FrameLayer);
    }

    /// <summary>Sizes the fill and frame together; both are centered on the entity.</summary>
    public void SetSize(float width, float height)
    {
        Field.Visual.Width = width;
        Field.Visual.Height = height;
        Frame.Visual.Width = width;
        Frame.Visual.Height = height;
    }
}
