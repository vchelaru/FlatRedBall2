# WebRTC LAN spike (#2249)

Can two FRB2 web builds connect directly over WebRTC, with QR codes for the handshake and no server?
Yes, on one machine. Two real devices are not tested yet.

## Layout

- `WebRtcPeer.cs` + `wwwroot/webrtc-peer.js`: the library-shaped layer. Host `CreateOfferAsync()` → code,
  guest `AcceptOfferAsync(code)` → answer, host `CompleteAsync(answer)`, then `Send(byte[])`,
  `MessageReceived`, `StateChanged`. One connection per page, reliable ordered data channel,
  `iceServers: []` (host candidates only), non-trickle ICE (each code is made after gathering completes).
  Codes are the SDP, deflate-raw compressed (browser `CompressionStream`), base64url.
- `SpikeSession.cs`, `SpikeScreen.cs`, `wwwroot/spike-ui.js`: the test app. The host's QR is a link,
  `<page>?offer=<code>`, so the guest scans it with the phone's camera app and the page opens in guest mode
  with the offer loaded. The guest's answer QR is the bare code, read by the host's in-page camera (jsQR).
  Paste works for both. The screen sends pings every 0.5 s and the local cursor every frame; the peer's
  cursor is the orange circle. Both QR libraries load from CDNs, so a device needs internet to load the
  page (not to connect).

## Findings

- **Connects**: two tabs on localhost, dev server and Release publish (paste), and on the dev server with
  the guest tab opened from the offer link. State goes `connecting` → `open` → `connected`; cursor and pings flow both ways.
- **Code size**: SDP ~587 B → 427 B deflated → ~570 base64url chars, each direction. The offer link is
  ~593 chars on localhost and ~626 on the GitHub Pages URL: a version 17 QR (85×85 modules) at error
  correction L, 19 at M. The bare answer is version 16 at L. Readable off a screen but dense. Chrome put
  one ICE candidate in the SDP, an mDNS `<uuid>.local` name in place of the IP. Real devices with several
  interfaces add candidates and grow the code.
- **Round trip (same machine, two tabs)**: min 1.7 ms, average 13–18 ms. The average includes waiting for
  the busy WASM main thread (the reply is handled between frames) and the guest tab running in the
  background, so it says little about a LAN.
- **Camera needs a secure context.** MDN (`getUserMedia`): in an insecure context `navigator.mediaDevices`
  is `undefined`. Secure means https, `file:`, or localhost/127.0.0.0/8 (MDN, Secure Contexts); a LAN IP
  over http is not. With the offer link only the host uses the in-page camera. MDN marks no secure-context
  requirement on `RTCPeerConnection`, so a guest over plain http should still connect (not tested).
- **Unverified risk: mDNS candidates across devices.** The `.local` names must resolve on the other
  device. Networks that block multicast (guest Wi-Fi, AP isolation) would break this. The known
  workaround (from browser docs and reports, not tested here): Chrome and Safari put real IPs in the SDP
  once the page holds camera permission, so the host could request the camera before creating its offer.

## Try it on one machine

```
pwsh tools/serve-web.ps1 -Project diagnostics/WebRtcLanSpike/WebRtcLanSpike.BlazorGL -RunSeconds 1800
```

Open `http://127.0.0.1:5199/` and click Host. Copy the link it shows and open it in a second tab: that tab
joins as guest and shows an answer. Copy the answer into the first tab's box, Use pasted code. Status reads
`open`, and the label at the bottom shows round-trip times.

## Try it on two devices (both on the same Wi-Fi)

The deployed site is on GitHub Pages, which is https, so the host's in-page camera works there:

1. `gh workflow run deploy-sample.yml --ref webrtc-lan-spike -f sample=WebRtcLanSpike` (or Actions →
   Samples → Run workflow, pick the branch and `WebRtcLanSpike`). Wait for it to finish, plus a minute for
   Pages.
2. Device A opens `https://vchelaru.github.io/FlatRedBall2/WebRtcLanSpike/` and clicks Host.
3. Device B scans A's QR with its normal camera app and opens the link. The page loads in guest mode and
   shows the answer QR. B never uses the in-page camera.
4. Device A: Scan with camera, allow the camera, point it at B's QR.
5. Status reads `open`. Move the mouse or a finger on one device; the orange circle follows on the other.
   The bottom label shows round-trip time.

Only the page comes from the internet; the connection uses LAN host candidates (no STUN/TURN configured).

Two devices against a local dev server instead still need https on the host device for its in-page scan.
The quickest workaround is Android Chrome's `chrome://flags/#unsafely-treat-insecure-origin-as-secure` on
the host device (enter `http://<pc-ip>:5199`, relaunch), with the server listening on the LAN (`dotnet run
--project diagnostics/WebRtcLanSpike/WebRtcLanSpike.BlazorGL --no-launch-profile -- --urls
http://0.0.0.0:5199`, port allowed through the Windows firewall). iOS has no such switch, so an iPhone host
needs the deployed site. Pasting the answer by hand works anywhere.

## Next step

Test on two real devices. If the QR scans poorly or the code grows past ~1000 chars, replace the
compressed SDP with a minimal codec (ice-ufrag, ice-pwd, DTLS fingerprint, candidates; the rest of the
data-channel SDP is boilerplate the receiver can rebuild). My estimate, not measured: about 150 chars per
code, a version 7 QR.
