using System.Runtime.Versioning;
using FlatRedBall2;
using FlatRedBall2.Collision;
using Gum.Forms.Controls;
using Gum.Wireframe;
using System.Numerics;
using Color = Microsoft.Xna.Framework.Color;

namespace WebRtcLanSpike;

/// <summary>
/// Shows the link from inside the engine: the local cursor is the blue circle, the peer's cursor
/// (sent every frame) is the orange one, and the label shows ping round-trip time.
/// </summary>
[SupportedOSPlatform("browser")]
public class SpikeScreen : Screen
{
    Circle localCircle = null!;
    Circle remoteCircle = null!;
    Label statusLabel = null!;
    double secondsUntilPing;

    public override void CustomInitialize()
    {
        localCircle = new Circle { Radius = 16, Color = new Color(80, 160, 255), IsFilled = true, IsVisible = true };
        Add(localCircle);
        remoteCircle = new Circle { Radius = 16, Color = new Color(255, 150, 40), IsFilled = true };
        Add(remoteCircle);

        statusLabel = new Label();
        statusLabel.Anchor(Anchor.BottomLeft);
        statusLabel.X = 10;
        statusLabel.Y = -10;
        Add(statusLabel);
    }

    public override void CustomActivity(FrameTime time)
    {
        var cursor = Engine.Input.Cursor.WorldPosition;
        localCircle.X = cursor.X;
        localCircle.Y = cursor.Y;

        if (SpikeSession.IsOpen)
        {
            SpikeSession.SendCursor(cursor);
            secondsUntilPing -= time.DeltaSeconds;
            if (secondsUntilPing <= 0)
            {
                SpikeSession.SendPing();
                secondsUntilPing = 0.5;
            }
        }

        if (SpikeSession.RemoteCursor is Vector2 remote)
        {
            remoteCircle.IsVisible = true;
            remoteCircle.X = remote.X;
            remoteCircle.Y = remote.Y;
        }

        statusLabel.Text = $"state: {SpikeSession.State}   " +
            $"rtt last {Format(SpikeSession.LastRttMs)}  min {Format(SpikeSession.MinRttMs)}  " +
            $"avg {Format(SpikeSession.AverageRttMs)} ms   pongs {SpikeSession.PingsAnswered}";
    }

    static string Format(double? ms) => ms is double v ? v.ToString("0.0") : "-";
}
