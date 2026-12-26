namespace AnimationEditor.Editing;

/// <summary>Frame indices the way a frame selector writes them: <c>0-3,6</c>.</summary>
public static class FrameRanges
{
    /// <param name="indices">In ascending order, each once.</param>
    public static string Text(IReadOnlyList<int> indices)
    {
        var ranges = new List<string>();
        for (int i = 0, end; i < indices.Count; i = end + 1)
        {
            for (end = i; end + 1 < indices.Count && indices[end + 1] == indices[end] + 1; end++) { }
            ranges.Add(end == i ? $"{indices[i]}" : $"{indices[i]}-{indices[end]}");
        }
        return string.Join(",", ranges);
    }
}
