namespace IGB4.Logic;

/// <summary>Stacking for score popups, so awards in quick succession don't draw over each other.</summary>
public static class PopupSlots
{
    /// <summary>The lowest slot index not held by a live popup. Slot 0 sits nearest the score.</summary>
    public static int FirstFree(IEnumerable<int> usedSlots)
    {
        var used = usedSlots.ToHashSet();
        int slot = 0;
        while (used.Contains(slot)) slot++;
        return slot;
    }
}
