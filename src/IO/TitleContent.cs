using System;
using System.IO;
using XnaTitleContainer = Microsoft.Xna.Framework.TitleContainer;

namespace FlatRedBall2.IO;

/// <summary>
/// Opens a content file the way every engine loader does. Use it instead of
/// <c>TitleContainer.OpenStream</c> for game data such as JSON tuning files.
/// </summary>
public static class TitleContent
{
    /// <summary>
    /// Opens <paramref name="path"/> (relative to the executable folder, e.g.
    /// <c>"Content/tuning.json"</c>) through <c>TitleContainer</c>, so it works on desktop and as an
    /// HTTP fetch on the web. Unlike calling <c>TitleContainer.OpenStream</c> directly, a Debug run
    /// launched with <c>--frb-content-override &lt;path&gt;=&lt;file&gt;</c> reads that file instead.
    /// </summary>
    public static Stream OpenStream(string path) =>
        OpenStream(path, FlatRedBallService.Default.ContentOverrides, XnaTitleContainer.OpenStream);

    internal static Stream OpenStream(string path, ContentOverrides overrides, Func<string, Stream> openTitle) =>
        overrides.TryResolve(path, out var overrideFile) ? File.OpenRead(overrideFile) : openTitle(path);
}
