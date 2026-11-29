using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Numerics;

namespace WebRtcLanSpike;

/// <summary>
/// Spike-app glue, not part of the library layer: exposes the handshake to the DOM overlay
/// (spike-ui.js) via [JSExport], and runs the ping/cursor protocol the screen displays.
/// </summary>
[SupportedOSPlatform("browser")]
public static partial class SpikeSession
{
    const byte Ping = 1;
    const byte Pong = 2;
    const byte CursorPosition = 3;

    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static readonly List<double> RecentRtts = new();
    static WebRtcPeer? peer;

    public static string State { get; private set; } = "idle";
    public static double? LastRttMs { get; private set; }
    public static double? MinRttMs => RecentRtts.Count == 0 ? null : RecentRtts.Min();
    public static double? AverageRttMs => RecentRtts.Count == 0 ? null : RecentRtts.Average();
    public static int PingsAnswered { get; private set; }
    public static Vector2? RemoteCursor { get; private set; }
    public static bool IsOpen => peer?.IsOpen == true;

    static WebRtcPeer Peer
    {
        get
        {
            if (peer == null)
            {
                peer = new WebRtcPeer();
                peer.StateChanged += OnStateChanged;
                peer.MessageReceived += OnMessage;
            }
            return peer;
        }
    }

    [JSExport]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static Task<string> Host() => Peer.CreateOfferAsync();

    [JSExport]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    public static Task<string> Join(string offerCode) => Peer.AcceptOfferAsync(offerCode);

    [JSExport]
    [return: JSMarshalAs<JSType.Promise<JSType.Void>>]
    public static Task Complete(string answerCode) => Peer.CompleteAsync(answerCode);

    public static void SendPing()
    {
        var message = new byte[9];
        message[0] = Ping;
        BinaryPrimitives.WriteDoubleLittleEndian(message.AsSpan(1), Clock.Elapsed.TotalMilliseconds);
        Peer.Send(message);
    }

    public static void SendCursor(Vector2 position)
    {
        var message = new byte[9];
        message[0] = CursorPosition;
        BinaryPrimitives.WriteSingleLittleEndian(message.AsSpan(1), position.X);
        BinaryPrimitives.WriteSingleLittleEndian(message.AsSpan(5), position.Y);
        Peer.Send(message);
    }

    static void OnStateChanged(string state)
    {
        State = state;
        Console.WriteLine($"[SpikeSession] state: {state}");
        JsNotifyState(state);
    }

    static void OnMessage(byte[] message)
    {
        switch (message[0])
        {
            case Ping:
                message[0] = Pong;
                Peer.Send(message);
                break;
            case Pong:
                var rtt = Clock.Elapsed.TotalMilliseconds - BinaryPrimitives.ReadDoubleLittleEndian(message.AsSpan(1));
                LastRttMs = rtt;
                PingsAnswered++;
                RecentRtts.Add(rtt);
                if (RecentRtts.Count > 50) RecentRtts.RemoveAt(0);
                break;
            case CursorPosition:
                RemoteCursor = new Vector2(
                    BinaryPrimitives.ReadSingleLittleEndian(message.AsSpan(1)),
                    BinaryPrimitives.ReadSingleLittleEndian(message.AsSpan(5)));
                break;
        }
    }

    /// <summary>Enables the overlay's buttons; call after <see cref="WebRtcPeer.ImportAsync"/>.</summary>
    public static void NotifyUiReady() => JsNotifyReady();

    [JSImport("globalThis.spikeUiReady")]
    private static partial void JsNotifyReady();

    [JSImport("globalThis.spikeUiOnState")]
    private static partial void JsNotifyState(string state);
}
