# WebRTC LAN spike (#2249)

Can two FRB2 web builds connect directly over WebRTC, with QR codes for the handshake and no server?
Yes, on one machine. Two real devices are not tested yet.

## Layout

- `WebRtcPeer.cs` + `wwwroot/webrtc-peer.js`: the library-shaped layer. Host `CreateOfferAsync()` → code,
  guest `AcceptOfferAsync(code)` → answer, host `CompleteAsync(answer)`, then `Send(byte[])`,
  `MessageReceived`, `StateChanged`. One connection per page, reliable ordered data channel,
  `iceServers: []` (host candidates only), non-trickle ICE (each code is made after gathering completes).
  Codes are the SDP, deflate-raw compressed (browser `CompressionStream`), base64url.
- `SpikeSession.cs`, `SpikeScreen.cs`, `wwwroot/spike-ui.js`: the test app. A DOM overlay shows the code
  as a QR (qrcode-generator) and text, and reads the other side's code by camera (jsQR) or paste. The
  screen sends pings every 0.5 s and the local cursor every frame; the peer's cursor is the orange circle.
  Both QR libraries load from CDNs, so a device needs internet to load the page (not to connect).

## Findings

- **Connects**: two tabs on localhost, dev server and Release publish, paste flow. State goes
  `connecting` → `open` → `connected`; cursor and pings flow both ways.
- **Code size**: SDP ~587 B → 427 B deflated → ~570 base64url chars, each direction. That is a version 16
  QR (81×81 modules) at error correction L, version 19 at M. Readable off a screen but dense. Chrome put
  one ICE candidate in the SDP, an mDNS `<uuid>.local` name in place of the IP. Real devices with several
  interfaces add candidates and grow the code.
- **Round trip (same machine, two tabs)**: min 1.7 ms, average 13–18 ms. The average includes waiting for
  the busy WASM main thread (the reply is handled between frames) and the guest tab running in the
  background, so it says little about a LAN.
- **Camera needs a secure context.** MDN (`getUserMedia`): in an insecure context `navigator.mediaDevices`
  is `undefined`. Secure means https, `file:`, or localhost/127.0.0.0/8 (MDN, Secure Contexts); a LAN IP
  over http is not. So a phone opening `http://192.168.x.x:5199` has no camera. MDN marks no secure-context
  requirement on `RTCPeerConnection`, so the paste flow should still work there (not tested).
- **Unverified risk: mDNS candidates across devices.** The `.local` names must resolve on the other
  device. Networks that block multicast (guest Wi-Fi, AP isolation) would break this. The known
  workaround (from browser docs and reports, not tested here): Chrome and Safari put real IPs in the SDP once the page holds camera permission, so the
  host could request the camera before creating its offer.

## Try it on one machine

```
pwsh tools/serve-web.ps1 -Project diagnostics/WebRtcLanSpike/WebRtcLanSpike.BlazorGL -RunSeconds 1800
```

Open `http://127.0.0.1:5199/` in two tabs. Tab 1: Host, copy the code. Tab 2: Guest, paste it, Use pasted
code, copy the answer. Tab 1: paste the answer, Use pasted code. Status reads `open`, and the label at the
bottom shows round-trip times.

## Try it on two devices (both on the same Wi-Fi)

Both devices need the page over https for the camera. The simplest route is GitHub Pages, which the
existing `Samples` workflow deploys to:

1. `gh workflow run deploy-sample.yml --ref <branch> -f sample=WebRtcLanSpike` (or Actions → Samples →
   Run workflow, pick the branch and `WebRtcLanSpike`). Wait for it to finish, plus a minute for Pages.
2. On both devices open `https://vchelaru.github.io/FlatRedBall2/WebRtcLanSpike/`.
3. Device A: Host. Device B: Guest → Scan with camera, point it at A's QR, allow the camera.
4. Device B now shows the answer QR. Device A: Scan with camera, point at B's QR.
5. Status reads `open`. Move the mouse or a finger on one device; the orange circle follows on the other.
   The bottom label shows round-trip time.

Only the page loads from the internet; the connection itself uses host candidates on the LAN. To confirm
no internet path is used, turn off the router's WAN after loading the page and connect again.

Without a deploy: Android Chrome can treat a LAN http origin as secure through
`chrome://flags/#unsafely-treat-insecure-origin-as-secure` (enter `http://<pc-ip>:<port>`, relaunch), with
the dev server listening on the LAN (`dotnet run --project diagnostics/WebRtcLanSpike/WebRtcLanSpike.BlazorGL
--no-launch-profile -- --urls http://0.0.0.0:5199`, and allow the port through the Windows firewall). iOS
has no such switch.

## Next step

Test on two real devices. If the QR scans poorly or the code grows past ~1000 chars, replace the
compressed SDP with a minimal codec (ice-ufrag, ice-pwd, DTLS fingerprint, candidates; the rest of the
data-channel SDP is boilerplate the receiver can rebuild). My estimate, not measured: about 150
chars per code, a version 7 QR.
