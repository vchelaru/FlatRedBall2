using FlatRedBall2;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>The field background between the walls.</summary>
public class Playfield : Entity
{
    internal PlayfieldGum Visual { get; private set; } = null!;

    public override void CustomInitialize()
    {
        Visual = new PlayfieldGum();
        Add(Visual);
    }
}
