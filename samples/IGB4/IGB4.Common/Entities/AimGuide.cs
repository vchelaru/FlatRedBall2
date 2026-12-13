using System.Numerics;
using FlatRedBall2;
using Gum.GueDeriving;
using IGB4.Components;

namespace IGB4.Entities;

/// <summary>Dotted aim line. Dots live in one container on the entity so each can be placed on its own.</summary>
public class AimGuide : Entity
{
    private readonly ContainerRuntime _container = new();
    private readonly List<AimDotGum> _dots = new();

    /// <summary>Dots created so far (shown or hidden); read by the frame-stats diagnostic.</summary>
    public int DotCount => _dots.Count;

    public override void CustomInitialize()
    {
        Add(_container);
    }

    /// <summary>Shows a dot at each world point; dots beyond the list are hidden.</summary>
    public void SetPoints(IReadOnlyList<Vector2> worldPoints)
    {
        while (_dots.Count < worldPoints.Count)
        {
            var dot = new AimDotGum();
            _container.AddChild(dot.Visual);
            _dots.Add(dot);
        }

        for (int i = 0; i < _dots.Count; i++)
        {
            var visual = _dots[i].Visual;
            visual.Visible = i < worldPoints.Count;
            if (!visual.Visible) continue;
            // Container children are in Gum units: X right, Y down from the entity.
            visual.X = worldPoints[i].X - X;
            visual.Y = -(worldPoints[i].Y - Y);
        }
    }
}
