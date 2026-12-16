// Spike-app UI only (not part of the library layer): shows the handshake code as a QR + text,
// reads the other side's code by camera or paste, and calls the C# [JSExport]s in SpikeSession.
(function () {
    const $ = id => document.getElementById(id);
    let api = null;
    let role = null;       // 'host' | 'guest'
    let scanStream = null;

    function status(text) { $('spikeStatus').textContent = text; }
    function show(id, visible) { $(id).classList.toggle('hidden', !visible); }

    // Called from C# (SpikeSession) on every connection/channel state change.
    window.spikeUiOnState = state => {
        status(state);
        if (state === 'open') { show('showCode', false); show('readCode', false); }
    };

    // C# calls this once WebRtcPeer's JS module is imported. Exports become callable earlier than
    // that, and a Host click before the import would kill the runtime.
    let markReady;
    const ready = new Promise(r => { markReady = r; });
    window.spikeUiReady = () => markReady();

    async function waitForExports() {
        await ready;
        for (;;) {
            const runtime = globalThis.getDotnetRuntime ? globalThis.getDotnetRuntime(0) : null;
            if (runtime && runtime.getAssemblyExports) {
                try {
                    const exports = await runtime.getAssemblyExports('WebRtcLanSpike.dll');
                    return exports.WebRtcLanSpike.SpikeSession;
                } catch { /* assembly not loaded yet */ }
            }
            await new Promise(r => setTimeout(r, 200));
        }
    }

    // The offer travels as a link, so the guest can scan it with the phone's own camera app and land
    // in guest mode with the offer loaded. The code is base64url, so it needs no escaping in a query.
    function offerLink(code) {
        return location.origin + location.pathname + '?offer=' + code;
    }

    // Accepts a bare code or a pasted/scanned offer link.
    function extractCode(text) {
        text = text.trim();
        const match = text.match(/[?&]offer=([^&#\s]+)/);
        return match ? match[1] : text;
    }

    async function showCode(label, code, qrText) {
        $('showCodeLabel').textContent = label;
        $('codeOut').value = qrText || code;
        try {
            const qr = qrcode(0, 'L');
            qr.addData(qrText || code);
            qr.make();
            console.log('[spike-ui] QR version', (qr.getModuleCount() - 17) / 4, 'chars', (qrText || code).length);
            $('qrImage').src = qr.createDataURL(4, 4);
            show('qrImage', true);
        } catch (e) {
            show('qrImage', false);
            $('showCodeLabel').textContent = label + ' (too long for a QR: ' + e + ')';
        }
        const peer = await import('./webrtc-peer.js');
        const s = peer.lastStats;
        $('codeStats').textContent = s ? `SDP ${s.sdpBytes} B, deflated ${s.compressedBytes} B, code ${s.codeChars} chars, ${s.candidates} ICE candidates` : '';
        show('showCode', true);
    }

    function askForCode(label) {
        $('readCodeLabel').textContent = label;
        $('codeIn').value = '';
        show('readCode', true);
    }

    async function onCodeRead(code) {
        stopScan();
        code = extractCode(code);
        if (!code) return;
        show('readCode', false);
        try {
            if (role === 'host') {
                status('completing...');
                await api.Complete(code);
            } else {
                status('creating answer...');
                const answer = await api.Join(code);
                await showCode('Show this answer to the host:', answer);
                status('waiting for host');
            }
        } catch (e) {
            status('error: ' + e);
            console.error(e);
        }
    }

    async function startScan() {
        try {
            scanStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
        } catch (e) {
            status('camera unavailable (' + e.name + '); needs https or localhost');
            return;
        }
        const video = $('scanVideo');
        video.srcObject = scanStream;
        show('scanVideo', true);
        await video.play();
        const canvas = document.createElement('canvas');
        const context = canvas.getContext('2d', { willReadFrequently: true });
        const tick = () => {
            if (!scanStream) return;
            if (video.readyState >= 2) {
                canvas.width = video.videoWidth;
                canvas.height = video.videoHeight;
                context.drawImage(video, 0, 0);
                const image = context.getImageData(0, 0, canvas.width, canvas.height);
                const found = jsQR(image.data, image.width, image.height, { inversionAttempts: 'dontInvert' });
                if (found && found.data) { onCodeRead(found.data); return; }
            }
            requestAnimationFrame(tick);
        };
        requestAnimationFrame(tick);
    }

    function stopScan() {
        if (scanStream) scanStream.getTracks().forEach(t => t.stop());
        scanStream = null;
        show('scanVideo', false);
    }

    window.addEventListener('DOMContentLoaded', async () => {
        $('hostButton').onclick = async () => {
            role = 'host';
            status('gathering ICE...');
            try {
                const offer = await api.Host();
                await showCode('Guest: scan this with your camera app (or paste the link):', offer, offerLink(offer));
                askForCode('Then read the guest\'s answer:');
                status('waiting for answer');
            } catch (e) { status('error: ' + e); console.error(e); }
        };
        $('guestButton').onclick = () => {
            role = 'guest';
            show('showCode', false);
            askForCode('Read the host\'s offer:');
            status('waiting for offer');
        };
        $('scanButton').onclick = startScan;
        $('submitButton').onclick = () => onCodeRead($('codeIn').value);
        $('copyButton').onclick = () => {
            $('codeOut').select();
            navigator.clipboard?.writeText($('codeOut').value).catch(() => document.execCommand('copy'));
        };
        $('toggleButton').onclick = () => {
            const hidden = $('toggleButton').textContent === 'Hide';
            for (const id of ['showCode', 'readCode']) $(id).style.display = hidden ? 'none' : '';
            $('toggleButton').textContent = hidden ? 'Show' : 'Hide';
        };

        api = await waitForExports();
        $('hostButton').disabled = false;
        $('guestButton').disabled = false;
        status('ready');

        // Opened from the host's offer link: join straight away. Drop the query so a reload
        // doesn't try to answer a stale offer.
        const offer = new URLSearchParams(location.search).get('offer');
        if (offer) {
            history.replaceState(null, '', location.pathname);
            role = 'guest';
            await onCodeRead(offer);
        }
    });
})();
