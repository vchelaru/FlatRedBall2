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

    async function waitForExports() {
        for (;;) {
            const runtime = (window.Blazor && Blazor.runtime) || null;
            if (runtime && runtime.getAssemblyExports) {
                try {
                    const exports = await runtime.getAssemblyExports('WebRtcLanSpike.dll');
                    return exports.WebRtcLanSpike.SpikeSession;
                } catch { /* assembly not loaded yet */ }
            }
            await new Promise(r => setTimeout(r, 200));
        }
    }

    async function showCode(label, code) {
        $('showCodeLabel').textContent = label;
        $('codeOut').value = code;
        try {
            const qr = qrcode(0, 'L');
            qr.addData(code);
            qr.make();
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
        code = code.trim();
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
                await showCode('Show this offer to the guest:', offer);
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
    });
})();
