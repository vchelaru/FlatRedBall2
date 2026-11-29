using System;
using System.Globalization;
using System.Numerics;
using AnimationEditor.Core.Input;
using AnimationEditor.Core.Logging;
using Avalonia.Controls;

namespace AnimationEditor.App.Services;

/// <summary>
/// The running OS's way of telling a touchpad scroll from a mouse wheel (#1237, #1238): macOS reads the
/// AppKit scroll event, Windows listens for the precision touchpad's raw HID reports, Linux guesses
/// from the delta. The decisions are the Core detectors; this just picks and wires the right one, so
/// the P/Invoke stays out of the shared controls. One instance serves every window.
/// <para>
/// Set <c>AE_LOG_CATEGORIES=Wheel</c> to log each wheel event's delta and classification
/// (<see cref="LogCategories.Wheel"/>), for tuning on machines the developers don't have.
/// </para>
/// </summary>
internal sealed class PlatformWheelInput
{
    private readonly Action<TopLevel>? _attach;

    private PlatformWheelInput(IWheelSourceDetector detector, Action<TopLevel>? attach)
    {
        Detector = LogCategories.Wheel.IsEnabled ? new LoggingDetector(detector) : detector;
        _attach = attach;
    }

    /// <summary>Classifies wheel events for this OS.</summary>
    public IWheelSourceDetector Detector { get; }

    /// <summary>
    /// Lets the detector hook the window if it needs to (only Windows does, to receive raw touchpad
    /// input). Safe to call repeatedly; call it when a window activates.
    /// </summary>
    public void Attach(TopLevel topLevel) => _attach?.Invoke(topLevel);

    /// <summary>Builds the detector for the OS this process runs on.</summary>
    public static PlatformWheelInput CreateForHost()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new PlatformWheelInput(new MacWheelSourceDetector(new MacScrollEvent()), null);
        }

        if (OperatingSystem.IsWindows())
        {
            var state = new WindowsTouchpadState();
            var listener = new WindowsTouchpadListener(state, () => Environment.TickCount64);
            return new PlatformWheelInput(
                new WindowsWheelSourceDetector(() => Environment.TickCount64, state),
                listener.EnsureListening);
        }

        if (OperatingSystem.IsLinux())
        {
            return new PlatformWheelInput(new LinuxWheelSourceDetector(() => Environment.TickCount64), null);
        }

        return new PlatformWheelInput(NullWheelSourceDetector.Instance, null);
    }

    private sealed class LoggingDetector(IWheelSourceDetector inner) : IWheelSourceDetector
    {
        public WheelReading Read(Vector2 delta, bool controlHeld)
        {
            WheelReading reading = inner.Read(delta, controlHeld);
            string pan = reading.TouchpadPan is { } p ? $"{p.X:R},{p.Y:R}" : "-";
            AppLog.Task(LogCategories.Wheel, string.Create(CultureInfo.InvariantCulture,
                $"{Environment.TickCount64}\t{delta.X:R}\t{delta.Y:R}\tctrl={controlHeld}\t{reading.Source}\tpan={pan}"));
            return reading;
        }
    }
}
