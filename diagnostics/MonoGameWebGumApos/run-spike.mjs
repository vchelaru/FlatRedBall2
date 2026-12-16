// Serves the Debug publish, loads it in headless Chrome on the real GPU (ANGLE d3d11), prints the
// page's "[spike]" console lines, screenshots before and after clicking the Gum button through
// real CDP mouse events, then the KernSmith oversampling view (Z) with oversampling on and off (O),
// then kills everything it started.
//   dotnet publish -c Debug
//   node run-spike.mjs <screenshot-dir>
// One server and one browser, below-normal priority, 90 s hard cap, lock file against a second copy.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const outDir = path.resolve(process.argv[2] ?? os.tmpdir());
const root = path.join(here, 'bin', 'Debug', 'net10.0', 'publish', 'wwwroot');
const port = 5198, debugPort = 9333;
const chrome = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const lock = path.join(os.tmpdir(), 'frb-mg-gum-apos-spike.lock');
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'mg-spike-profile-'));
const children = [];

if (fs.existsSync(lock)) { console.error('another run holds ' + lock); process.exit(2); }
fs.writeFileSync(lock, String(process.pid));

function cleanup() {
    for (const c of children) {
        try { spawn('taskkill', ['/PID', String(c.pid), '/T', '/F'], { stdio: 'ignore' }); } catch { }
    }
    try { fs.unlinkSync(lock); } catch { }
    setTimeout(() => { try { fs.rmSync(profile, { recursive: true, force: true }); } catch { } }, 1500);
}
process.on('exit', cleanup);
process.on('SIGINT', () => process.exit(130));
setTimeout(() => { console.error('hard cap reached'); process.exit(3); }, 90_000).unref();

function start(cmd, args) {
    const c = spawn(cmd, args, { stdio: 'ignore' });
    children.push(c);
    try { os.setPriority(c.pid, os.constants.priority.PRIORITY_BELOW_NORMAL); } catch { }
    return c;
}
const sleep = ms => new Promise(r => setTimeout(r, ms));

start('pwsh', ['-NoProfile', '-File', path.join(here, '..', '..', 'tools', 'serve-static.ps1'), '-Root', root, '-Port', String(port)]);
for (let i = 0; ; i++) {
    try { await fetch(`http://127.0.0.1:${port}/index.html`); break; } catch { if (i > 50) throw new Error('server did not start'); await sleep(200); }
}

start(chrome, ['--headless=new', `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check',
    '--disable-extensions', '--disable-background-networking', '--window-size=1280,720',
    '--use-gl=angle', '--use-angle=d3d11', `--remote-debugging-port=${debugPort}`, 'about:blank']);

let wsUrl;
for (let i = 0; !wsUrl; i++) {
    try {
        const targets = await (await fetch(`http://127.0.0.1:${debugPort}/json/list`)).json();
        wsUrl = targets.find(t => t.type === 'page')?.webSocketDebuggerUrl;
    } catch { }
    if (!wsUrl) { if (i > 50) throw new Error('chrome did not start'); await sleep(200); }
}

const ws = new WebSocket(wsUrl);
await new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
let nextId = 1;
const pending = new Map();
const consoleLines = [];
ws.onmessage = ev => {
    const msg = JSON.parse(ev.data);
    if (msg.id && pending.has(msg.id)) { pending.get(msg.id)(msg); pending.delete(msg.id); return; }
    if (msg.method === 'Runtime.consoleAPICalled') {
        const text = msg.params.args.map(a => a.value ?? a.description ?? '').join(' ');
        consoleLines.push(text);
        if (text.includes('[spike') || msg.params.type === 'error') console.log(text);
    }
    if (msg.method === 'Runtime.exceptionThrown') console.log('[page-exception] ' + JSON.stringify(msg.params.exceptionDetails).slice(0, 2000));
};
const send = (method, params = {}) => new Promise(res => { const id = nextId++; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });

async function shot(name) {
    const r = await send('Page.captureScreenshot', { format: 'png' });
    const file = path.join(outDir, name);
    fs.writeFileSync(file, Buffer.from(r.result.data, 'base64'));
    console.log('[driver] screenshot ' + file);
}
async function waitFor(re, ms) {
    const end = Date.now() + ms;
    while (Date.now() < end) { const l = consoleLines.find(x => re.test(x)); if (l) return l; await sleep(100); }
    return null;
}

await send('Runtime.enable');
await send('Page.enable');
await send('Page.navigate', { url: `http://127.0.0.1:${port}/index.html` });

const renderer = await send('Runtime.evaluate', {
    expression: `(() => { const gl = document.createElement('canvas').getContext('webgl2'); const e = gl && gl.getExtension('WEBGL_debug_renderer_info'); return gl ? (e ? gl.getParameter(e.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER)) : 'no webgl2'; })()`,
    returnByValue: true
});
console.log('[driver] renderer ' + renderer.result?.result?.value);

const ready = await waitFor(/\[spike\] ready /, 45_000);
if (!ready) { console.log('[driver] no ready line'); await shot('spike-noready.png'); process.exit(1); }
await sleep(500);
await shot('spike-before.png');

// Back buffer and CSS pixels match at device scale 1; convert anyway in case they differ.
const m = /button=([\d.]+),([\d.]+) backbuffer=(\d+)x(\d+)/.exec(ready);
const size = (await send('Runtime.evaluate', { expression: `(() => { const c = document.getElementById('canvas').getBoundingClientRect(); return [c.left, c.top, c.width, c.height]; })()`, returnByValue: true })).result.result.value;
const x = size[0] + Number(m[1]) * size[2] / Number(m[3]);
const y = size[1] + Number(m[2]) * size[3] / Number(m[4]);
console.log(`[driver] clicking ${x.toFixed(0)},${y.toFixed(0)} (canvas ${size.join(',')})`);
for (let i = 0; i < 2; i++) {
    await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y });
    await sleep(150);
    await send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: 1 });
    await sleep(150);
    await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', clickCount: 1 });
    await sleep(400);
}
// Leave the cursor over the button so the hover state shows in the screenshot.
await sleep(300);
await shot('spike-after.png');
console.log('[driver] clicks logged: ' + consoleLines.filter(l => l.includes('button clicked')).length);

// Oversampling view: Z zooms the Gum camera 3x; O turns oversampling off for the contrast shot.
async function press(key, code, keyCode) {
    await send('Input.dispatchKeyEvent', { type: 'keyDown', key, code, windowsVirtualKeyCode: keyCode });
    await sleep(150);
    await send('Input.dispatchKeyEvent', { type: 'keyUp', key, code, windowsVirtualKeyCode: keyCode });
}
await press('z', 'KeyZ', 90);
if (!await waitFor(/zoom view=True/, 3000)) console.log('[driver] Z press not seen');
await sleep(800);
await shot('spike-zoom-oversampled.png');
await press('o', 'KeyO', 79);
if (!await waitFor(/oversampling=False/, 3000)) console.log('[driver] O press not seen');
await sleep(800);
await shot('spike-zoom-not-oversampled.png');
process.exit(0);
