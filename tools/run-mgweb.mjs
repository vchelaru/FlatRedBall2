// Loads a published MonoGame web build (mgweb template) in headless Chrome on the real GPU
// (ANGLE d3d11), prints its console output, and saves screenshots with a label drawn over the page.
//   node tools/run-mgweb.mjs <publish wwwroot> <screenshot dir> "<label>" [seconds]
// Takes one shot after load, holds Right for a second (gameplay input), then takes a second shot.
// One server and one browser, below-normal priority, 120 s hard cap, lock file against a second copy;
// kills only what it started.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const [rootArg, outArg, label = 'MonoGame web', secondsArg = '8'] = process.argv.slice(2);
if (!rootArg || !outArg) { console.error('usage: node run-mgweb.mjs <wwwroot> <outdir> "<label>" [seconds]'); process.exit(2); }
const root = path.resolve(rootArg), outDir = path.resolve(outArg);
const port = 5197, debugPort = 9334;
const chrome = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const lock = path.join(os.tmpdir(), 'frb-run-mgweb.lock');
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'mgweb-profile-'));
const children = [];

if (fs.existsSync(lock)) { console.error('another run holds ' + lock); process.exit(2); }
fs.writeFileSync(lock, String(process.pid));
process.on('exit', () => {
    for (const c of children) { try { spawn('taskkill', ['/PID', String(c.pid), '/T', '/F'], { stdio: 'ignore' }); } catch { } }
    try { fs.unlinkSync(lock); } catch { }
});
process.on('SIGINT', () => process.exit(130));
setTimeout(() => { console.error('hard cap reached'); process.exit(3); }, 120_000).unref();

function start(cmd, args) {
    const c = spawn(cmd, args, { stdio: 'ignore' });
    children.push(c);
    try { os.setPriority(c.pid, os.constants.priority.PRIORITY_BELOW_NORMAL); } catch { }
    return c;
}
const sleep = ms => new Promise(r => setTimeout(r, ms));

start('pwsh', ['-NoProfile', '-File', path.join(here, 'serve-static.ps1'), '-Root', root, '-Port', String(port)]);
for (let i = 0; ; i++) {
    try { await fetch(`http://127.0.0.1:${port}/index.html`); break; } catch { if (i > 50) throw new Error('server did not start'); await sleep(200); }
}
start(chrome, ['--headless=new', `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check',
    '--disable-extensions', '--disable-background-networking', '--window-size=1280,720',
    '--use-gl=angle', '--use-angle=d3d11', `--remote-debugging-port=${debugPort}`, 'about:blank']);

let wsUrl;
for (let i = 0; !wsUrl; i++) {
    try { wsUrl = (await (await fetch(`http://127.0.0.1:${debugPort}/json/list`)).json()).find(t => t.type === 'page')?.webSocketDebuggerUrl; } catch { }
    if (!wsUrl) { if (i > 50) throw new Error('chrome did not start'); await sleep(200); }
}
const ws = new WebSocket(wsUrl);
await new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
let nextId = 1;
const pending = new Map();
ws.onmessage = ev => {
    const msg = JSON.parse(ev.data);
    if (msg.id && pending.has(msg.id)) { pending.get(msg.id)(msg); pending.delete(msg.id); return; }
    if (msg.method === 'Runtime.consoleAPICalled')
        console.log(`[${msg.params.type}] ` + msg.params.args.map(a => a.value ?? a.description ?? '').join(' ').slice(0, 3000));
    if (msg.method === 'Runtime.exceptionThrown') console.log('[page-exception] ' + JSON.stringify(msg.params.exceptionDetails).slice(0, 3000));
};
const send = (method, params = {}) => new Promise(res => { const id = nextId++; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });

async function shot(name) {
    await send('Runtime.evaluate', { expression: `(() => { let d = document.getElementById('frb-shot-label'); if (!d) { d = document.createElement('div'); d.id = 'frb-shot-label'; d.style.cssText = 'position:fixed;left:8px;bottom:8px;z-index:9999;font:bold 16px sans-serif;color:#fff;background:rgba(0,0,0,.7);padding:4px 8px'; document.body.appendChild(d); } d.textContent = ${JSON.stringify(label)}; })()` });
    const r = await send('Page.captureScreenshot', { format: 'png' });
    const file = path.join(outDir, name);
    fs.writeFileSync(file, Buffer.from(r.result.data, 'base64'));
    console.log('[driver] screenshot ' + file);
}

await send('Runtime.enable');
await send('Page.enable');
await send('Page.navigate', { url: `http://127.0.0.1:${port}/index.html` });
await sleep(Number(secondsArg) * 1000);
await shot('mgweb-1.png');

// Focus the canvas, then hold Right for a second.
await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: 640, y: 360, button: 'left', clickCount: 1 });
await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: 640, y: 360, button: 'left', clickCount: 1 });
await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'ArrowRight', code: 'ArrowRight', windowsVirtualKeyCode: 39 });
await sleep(1000);
await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'ArrowRight', code: 'ArrowRight', windowsVirtualKeyCode: 39 });
await sleep(300);
await shot('mgweb-2.png');
process.exit(0);
