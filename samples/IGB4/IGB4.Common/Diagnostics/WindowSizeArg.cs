namespace IGB4.Diagnostics;

/// <summary>Desktop <c>--window WxH</c>: opens the window at that size, for screenshots of phone-shaped layouts.</summary>
public static class WindowSizeArg
{
    /// <summary>The size after <c>--window</c>, or null when absent or malformed.</summary>
    public static (int Width, int Height)? Parse(string[] args)
    {
        int i = Array.IndexOf(args, "--window");
        if (i < 0 || i + 1 >= args.Length) return null;
        var parts = args[i + 1].Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w > 0 && h > 0
            ? (w, h)
            : null;
    }
}
