using System;
using System.Collections.Generic;
using AnimationEditor.Core.Export.Gif;
using AnimationEditor.Core.Export.Webp;

namespace AnimationEditor.Core.Export;

/// <summary>An animated image export target: what its dialog and save picker need. The encoder lives in the Views assembly.</summary>
public sealed class AnimatedImageFormat
{
    private AnimatedImageFormat(
        string name, string extension, string fileTypeDescription, IReadOnlyList<int> frameRates,
        string? frameRateHint, string transparentHint, bool offersQuality, int ticksPerSecond, int minDelayTicks)
    {
        TicksPerSecond = ticksPerSecond;
        MinDelayTicks = minDelayTicks;
        Name = name;
        Extension = extension;
        FileTypeDescription = fileTypeDescription;
        FrameRates = frameRates;
        FrameRateHint = frameRateHint;
        TransparentHint = transparentHint;
        OffersQuality = offersQuality;
    }

    /// <summary>Display name, as in the menu and dialog title.</summary>
    public string Name { get; }

    /// <summary>File extension without the dot.</summary>
    public string Extension { get; }

    public string FileTypeDescription { get; }

    /// <summary>The frame rates the dialog offers, fastest first; the first is the default.</summary>
    public IReadOnlyList<int> FrameRates { get; }

    public string? FrameRateHint { get; }

    public string TransparentHint { get; }

    /// <summary>Whether the dialog shows the lossless and quality choices.</summary>
    public bool OffersQuality { get; }

    /// <summary>The unit frame delays are stored in (GIF: centiseconds, WebP: milliseconds).</summary>
    public int TicksPerSecond { get; }

    /// <summary>The shortest delay, in <see cref="TicksPerSecond"/> ticks, that players honor.</summary>
    public int MinDelayTicks { get; }

    /// <summary>The composed frames of the selected animations at <paramref name="frameRate"/>, with this format's delays.</summary>
    public IReadOnlyList<ExportTimelineFrame> Plan(IReadOnlyList<ExportSourceChain> sources, int frameRate) =>
        ExportTimelinePlanner.Plan(sources, frameRate, TicksPerSecond, MinDelayTicks);

    /// <summary>The composed frames of <paramref name="layersAt"/> over <paramref name="duration"/> seconds, with this format's delays.</summary>
    public IReadOnlyList<ExportTimelineFrame> Plan(double duration, Func<double, IReadOnlyList<ExportLayer>> layersAt, int frameRate) =>
        ExportTimelinePlanner.Plan(duration, layersAt, frameRate, TicksPerSecond, MinDelayTicks);

    public static AnimatedImageFormat Gif { get; } = new(
        "GIF", "gif", "GIF image (*.gif)", GifTiming.SupportedFrameRates,
        frameRateHint: "GIF can't play faster than 50 fps, so 60 isn't offered.",
        transparentHint: "Each pixel is fully on or off. Soft edges get a jagged fringe; fine for pixel art.",
        offersQuality: false, GifTiming.TicksPerSecond, GifTiming.MinDelayCentiseconds);

    public static AnimatedImageFormat Webp { get; } = new(
        "WebP", "webp", "WebP image (*.webp)", WebpTiming.SupportedFrameRates,
        frameRateHint: null,
        transparentHint: "Keeps soft edges, with full alpha.",
        offersQuality: true, WebpTiming.TicksPerSecond, WebpTiming.MinDelayMilliseconds);
}
