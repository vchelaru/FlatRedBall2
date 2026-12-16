// Transport half of the spike: one RTCPeerConnection + one data channel per page, driven from
// C# (WebRtcPeer.cs) through [JSImport]. No STUN/TURN: host candidates only, so it works on a LAN
// with no internet. Non-trickle: each code is produced after ICE gathering completes, so a single
// code per side carries every candidate.

let pc = null;
let channel = null;
let onMessage = null;
let onState = null;

export let lastStats = null;

export function setCallbacks(messageCallback, stateCallback) {
    onMessage = messageCallback;
    onState = stateCallback;
}

function reportState(state) {
    if (onState) onState(state);
}

function newConnection() {
    if (pc) pc.close();
    channel = null;
    pc = new RTCPeerConnection({ iceServers: [] });
    pc.onconnectionstatechange = () => reportState(pc.connectionState);
    return pc;
}

function wireChannel(ch) {
    channel = ch;
    ch.binaryType = 'arraybuffer';
    ch.onopen = () => reportState('open');
    ch.onclose = () => reportState('closed');
    ch.onmessage = e => { if (onMessage) onMessage(bytesToBase64(new Uint8Array(e.data))); };
}

function waitForIceGathering(connection, timeoutMs) {
    return new Promise(resolve => {
        if (connection.iceGatheringState === 'complete') { resolve(); return; }
        const timer = setTimeout(resolve, timeoutMs);
        connection.addEventListener('icegatheringstatechange', () => {
            if (connection.iceGatheringState === 'complete') { clearTimeout(timer); resolve(); }
        });
    });
}

export async function createOffer() {
    const connection = newConnection();
    wireChannel(connection.createDataChannel('frb'));
    await connection.setLocalDescription(await connection.createOffer());
    await waitForIceGathering(connection, 5000);
    return await encode(connection.localDescription.sdp, 'offer');
}

export async function acceptOffer(code) {
    const connection = newConnection();
    connection.ondatachannel = e => wireChannel(e.channel);
    await connection.setRemoteDescription({ type: 'offer', sdp: await decode(code) });
    await connection.setLocalDescription(await connection.createAnswer());
    await waitForIceGathering(connection, 5000);
    return await encode(connection.localDescription.sdp, 'answer');
}

export async function complete(answerCode) {
    await pc.setRemoteDescription({ type: 'answer', sdp: await decode(answerCode) });
}

export function send(base64) {
    if (channel && channel.readyState === 'open') channel.send(base64ToBytes(base64));
}

export function close() {
    if (pc) pc.close();
    pc = null;
    channel = null;
}

// --- code encoding: SDP -> deflate-raw -> base64url ---

async function encode(sdp, kind) {
    const raw = new TextEncoder().encode(sdp);
    const compressed = await pipeThrough(raw, new CompressionStream('deflate-raw'));
    const code = bytesToBase64(compressed).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    lastStats = { kind, sdpBytes: raw.length, compressedBytes: compressed.length, codeChars: code.length,
        candidates: (sdp.match(/^a=candidate:/gm) || []).length };
    console.log('[webrtc-peer] code stats', JSON.stringify(lastStats));
    return code;
}

async function decode(code) {
    let b64 = code.trim().replace(/-/g, '+').replace(/_/g, '/');
    while (b64.length % 4) b64 += '=';
    const bytes = await pipeThrough(base64ToBytes(b64), new DecompressionStream('deflate-raw'));
    return new TextDecoder().decode(bytes);
}

async function pipeThrough(bytes, transform) {
    const stream = new Blob([bytes]).stream().pipeThrough(transform);
    return new Uint8Array(await new Response(stream).arrayBuffer());
}

function bytesToBase64(bytes) {
    let s = '';
    for (let i = 0; i < bytes.length; i++) s += String.fromCharCode(bytes[i]);
    return btoa(s);
}

function base64ToBytes(b64) {
    const s = atob(b64);
    const bytes = new Uint8Array(s.length);
    for (let i = 0; i < s.length; i++) bytes[i] = s.charCodeAt(i);
    return bytes;
}
