using FlatRedBall2.AnimationEditorCommon;
using AnimationEditor.Core.Keyframes;

namespace AnimationEditor.Core.ViewModels;

/// <summary>One keyframe lane under the timeline cells: one per keyframe group. A <c>null</c> lane is hidden.</summary>
/// <param name="Key">The group's name (<c>Offset</c>, <c>Scale</c>, <c>Size</c>, ...), the same for every selection of the same kind.</param>
public sealed record TimelineLaneRow(string Key, string Label, KeyframeLane? Lane);

/// <summary>The keyframe lanes under the timeline cells, top to bottom.</summary>
public sealed record TimelineLanePlan(IReadOnlyList<TimelineLaneRow> Rows)
{
    /// <summary>No lanes.</summary>
    public static readonly TimelineLanePlan None = new(Array.Empty<TimelineLaneRow>());

    /// <summary>The lane in row <paramref name="index"/>, or <c>null</c> when it is hidden or there is no such row.</summary>
    public KeyframeLane? LaneAt(int index) => index < Rows.Count ? Rows[index].Lane : null;

    /// <summary>The label of row <paramref name="index"/>, or empty when there is no such row.</summary>
    public string LabelAt(int index) => index < Rows.Count ? Rows[index].Label : "";

    /// <summary>How many lanes show.</summary>
    public int VisibleCount => Rows.Count(r => r.Lane is not null);
}

/// <summary>
/// Decides which keyframe lanes the single-chain timeline shows for the current selection (#1489). Every keyframe
/// group gets its own row, in enum order, so a new group needs no change here: a chain or frame shows one row per
/// <see cref="KeyframeGroup"/>, a single shape one per <see cref="ShapeKeyframeGroup"/> it has (labeled with its
/// name) in their place, and several shapes show none.
/// </summary>
public static class TimelineLanePlanner
{
    /// <param name="chain">The chain on the strip, or <c>null</c>.</param>
    /// <param name="selectedShapes">The selected shapes (<c>ISelectedState.SelectedShapes</c>).</param>
    /// <param name="cellWidths">The strip's cell widths, one per frame.</param>
    public static TimelineLanePlan Build(
        AnimationChainSave? chain, IReadOnlyList<object> selectedShapes, IReadOnlyList<double> cellWidths)
    {
        if (chain is null || selectedShapes.Count > 1) return TimelineLanePlan.None;

        if (selectedShapes.Count == 1)
        {
            if (selectedShapes[0] is not ShapeSave shape) return TimelineLanePlan.None;
            return new TimelineLanePlan(Enum.GetValues<ShapeKeyframeGroup>()
                .Where(group => KeyframeInspectorState.HasGroup(group, shape))
                .Select(group => new TimelineLaneRow(group.ToString(), $"{shape.Name} {group}",
                    KeyframeLaneBuilder.BuildShape(chain, shape, group, cellWidths)))
                .ToList());
        }

        return new TimelineLanePlan(Enum.GetValues<KeyframeGroup>()
            .Select(group => new TimelineLaneRow(group.ToString(), group.ToString(), KeyframeLaneBuilder.Build(chain, group, cellWidths)))
            .ToList());
    }
}
