using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace WebRtcLanSpike;

/// <summary>
/// Library-shaped layer of the spike: connects to one peer over a WebRTC data channel and moves bytes.
/// Host: <see cref="CreateOfferAsync"/> → show the code; guest: <see cref="AcceptOfferAsync"/> → show the
/// answer; host: <see cref="CompleteAsync"/>. Call <see cref="ImportAsync"/> once before anything else.
/// </summary>
/// <remarks>
/// One connection per page: the JS module holds a single RTCPeerConnection. Events are raised on the
/// browser's main thread between frames, not inside the game's update.
/// </remarks>
[SupportedOSPlatform("browser")]
public sealed partial class WebRtcPeer
{
    const string ModuleName = "webrtcPeer";

    public event Action<byte[]>? MessageReceived;

    /// <summary>
    /// Raised with the RTCPeerConnection state ("connecting", "connected", "disconnected", "failed",
    /// "closed") and the data channel's "open"/"closed". Bytes can be sent once "open" arrives.
    /// </summary>
    public event Action<string>? StateChanged;

    public bool IsOpen { get; private set; }

    /// <summary>Loads the JS module. <c>JSHost.ImportAsync</c> resolves relative to <c>_framework/</c>.</summary>
    public static Task ImportAsync() => JSHost.ImportAsync(ModuleName, "../webrtc-peer.js");

    public WebRtcPeer()
    {
        JsSetCallbacks(OnJsMessage, OnJsState);
    }

    public Task<string> CreateOfferAsync() => JsCreateOffer();

    public Task<string> AcceptOfferAsync(string offerCode) => JsAcceptOffer(offerCode);

    public Task CompleteAsync(string answerCode) => JsComplete(answerCode);

    /// <summary>Sends reliably and in order. Dropped silently if the channel is not open.</summary>
    public void Send(byte[] data) => JsSend(Convert.ToBase64String(data));

    public void Close() => JsClose();

    void OnJsMessage(string base64) => MessageReceived?.Invoke(Convert.FromBase64String(base64));

    void OnJsState(string state)
    {
        if (state == "open") IsOpen = true;
        else if (state is "closed" or "failed" or "disconnected") IsOpen = false;
        StateChanged?.Invoke(state);
    }

    // Byte arrays cross the interop boundary as base64 strings: string marshalling is cheap and
    // Task<byte[]> is not supported (SYSLIB1072).
    [JSImport("setCallbacks", ModuleName)]
    private static partial void JsSetCallbacks(
        [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> onMessage,
        [JSMarshalAs<JSType.Function<JSType.String>>] Action<string> onState);

    [JSImport("createOffer", ModuleName)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    private static partial Task<string> JsCreateOffer();

    [JSImport("acceptOffer", ModuleName)]
    [return: JSMarshalAs<JSType.Promise<JSType.String>>]
    private static partial Task<string> JsAcceptOffer(string code);

    [JSImport("complete", ModuleName)]
    [return: JSMarshalAs<JSType.Promise<JSType.Void>>]
    private static partial Task JsComplete(string answerCode);

    [JSImport("send", ModuleName)]
    private static partial void JsSend(string base64);

    [JSImport("close", ModuleName)]
    private static partial void JsClose();
}
