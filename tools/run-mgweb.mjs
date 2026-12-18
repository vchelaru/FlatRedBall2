// Loads a FlatRedBall2 web build (MonoGame WebGL2) in headless Chrome, prints its console output,
// runs a list of steps, and saves screenshots with a label drawn over the page.
//
//   node tools/run-mgweb.mjs <publish wwwroot | https URL> <screenshot dir> [options]
//     --width N --height N   viewport in CSS pixels (default 1280x720)
//     --dpr N                device pixel ratio (default 1); --mobile also emulates touch
//     --query "?a=b"         appended to the page URL
//     --label "text"         default screenshot label
//     --steps file.json      steps to run (default: wait 8 s, then one shot "mgweb-1.png")
//     --seconds N            hard cap for the whole run (default 120)
//     --port N               static server port (default 5291); DevTools uses N+4000
//     --base path            serve the wwwroot under this URL path (default /), e.g.
//                            FlatRedBall2/Solitaire for the subpath the site is deployed to. Leave
//                            off the leading slash: Git Bash rewrites "/x" arguments into Windows paths
//     --angle NAME           ANGLE backend (default d3d11 on Windows, swiftshader elsewhere);
//                            swiftshader renders on the CPU, for machines without a GPU
//     --chrome PATH          Chrome executable (default: CHROME_PATH, else the usual install path)
//     --boot-check           pass/fail check that the game starts: loads the page with
//                            ?diag=perf&frames=30, waits for the engine to report those frames
//                            (window.__frbDiag), saves "boot.png", and exits 1 on an [frb-error]
//                            line, a page exception, or no frames within --boot-timeout seconds
//                            (default 90)
//
// A URL instead of a wwwroot loads that page directly (no local server); --base and --port's
// server do not apply.
//
// Steps (JSON array, run in order):
//   { "wait": 1000 }                         milliseconds
//   { "waitFor": "js expression", "timeout": 30000 }   until the expression is truthy
//   { "shot": "name.png", "label": "..." }   label defaults to --label
//   { "click": [x, y] }                      mouse click, CSS pixels
//   { "tap": [x, y] }                        touch tap (needs --mobile)
//   { "wheel": [x, y], "deltaY": -3, "ctrl": true }   one wheel event in pixels; ctrl is how
//                                            browsers report a trackpad pinch
//   { "key": "ArrowRight", "code": "ArrowRight", "keyCode": 39, "holdMs": 100 }
//   { "eval": "js expression" }              result is printed
//   { "reload": true }                       reload the page (storage persists)
//   { "resize": [w, h] }                     change the viewport (CSS pixels)
//
// One server and one browser, below-normal priority, a hard cap, a lock file against a second copy;
// kills only what it started.
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';

const argv = process.argv.slice(2);
const positional = [];
const opt = {};
for (let i = 0; i < argv.length; i++) {
    if (argv[i].startsWith('--')) {
        const key = argv[i].slice(2);
        if (key === 'mobile' || key === 'boot-check') opt[key] = true; else opt[key] = argv[++i];
    }
    else positional.push(argv[i]);
}
const [rootArg, outArg] = positional;
if (!rootArg || !outArg) { console.error('usage: node run-mgweb.mjs <wwwroot | URL> <outdir> [options]'); process.exit(2); }
const liveUrl = /^https?:\/\//.test(rootArg) ? rootArg : null;
const root = liveUrl ? null : path.resolve(rootArg), outDir = path.resolve(outArg);
fs.mkdirSync(outDir, { recursive: true });
const isWindows = process.platform === 'win32';
const width = Number(opt.width ?? 1280), height = Number(opt.height ?? 720), dpr = Number(opt.dpr ?? 1);
const bootCheck = !!opt['boot-check'];
const defaultLabel = opt.label ?? 'MonoGame web';
const steps = opt.steps ? JSON.parse(fs.readFileSync(opt.steps, 'utf8'))
    : bootCheck ? [{ waitFor: 'globalThis.__frbDiag', timeout: Number(opt['boot-timeout'] ?? 90) * 1000 }, { shot: 'boot.png' }]
    : [{ wait: 8000 }, { shot: 'mgweb-1.png' }];
const query = opt.query ?? (bootCheck ? '?diag=perf&frames=30' : '');
const port = Number(opt.port ?? 5291), debugPort = port + 4000;
const base = ('/' + (opt.base ?? '/').replace(/^\/+|\/+$/g, '') + '/').replace('//', '/');
const angle = opt.angle ?? (isWindows ? 'd3d11' : 'swiftshader');
const chrome = opt.chrome ?? process.env.CHROME_PATH
    ?? (isWindows ? 'C:/Program Files/Google/Chrome/Application/chrome.exe' : 'google-chrome');
const lock = path.join(os.tmpdir(), 'frb-run-mgweb.lock');
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'mgweb-profile-'));
const children = [];
let server;

if (fs.existsSync(lock)) { console.error('another run holds ' + lock); process.exit(2); }
fs.writeFileSync(lock, String(process.pid));
process.on('exit', () => {
    // Synchronous: an async kill would not run before the process exits, orphaning children.
    for (const c of children) {
        try {
            if (isWindows) spawnSync('taskkill', ['/PID', String(c.pid), '/T', '/F'], { stdio: 'ignore' });
            else process.kill(-c.pid, 'SIGKILL');
        } catch { }
    }
    try { fs.unlinkSync(lock); } catch { }
    try { fs.rmSync(profile, { recursive: true, force: true }); } catch { }
});
process.on('SIGINT', () => process.exit(130));
setTimeout(() => { console.error('hard cap reached'); process.exit(3); }, Number(opt.seconds ?? 120) * 1000).unref();

function start(cmd, args) {
    // detached on Linux/macOS gives the child its own process group, so exit can kill the whole tree.
    const c = spawn(cmd, args, { stdio: 'ignore', detached: !isWindows });
    children.push(c);
    try { os.setPriority(c.pid, os.constants.priority.PRIORITY_BELOW_NORMAL); } catch { }
    return c;
}
const sleep = ms => new Promise(r => setTimeout(r, ms));

const contentTypes = {
    '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.mjs': 'text/javascript; charset=utf-8',
    '.css': 'text/css; charset=utf-8', '.json': 'application/json; charset=utf-8', '.wasm': 'application/wasm',
    '.png': 'image/png', '.jpg': 'image/jpeg', '.svg': 'image/svg+xml', '.wav': 'audio/wav', '.ogg': 'audio/ogg',
    '.mp3': 'audio/mpeg', '.webmanifest': 'application/manifest+json', '.txt': 'text/plain; charset=utf-8',
};

// Static server for the wwwroot, mounted at --base like the deployed site. Anything outside --base
// is a 404, so a URL that only works at the site root fails here as it would on GitHub Pages.
function serve() {
    server = http.createServer((req, res) => {
        let urlPath;
        try { urlPath = decodeURIComponent(new URL(req.url, 'http://x').pathname); } catch { res.writeHead(400).end(); return; }
        if (!urlPath.startsWith(base)) { res.writeHead(404).end(); return; }
        let rel = urlPath.slice(base.length);
        if (rel === '' || rel.endsWith('/')) rel += 'index.html';
        const full = path.resolve(root, rel);
        if (!full.startsWith(root + path.sep) || !fs.existsSync(full) || !fs.statSync(full).isFile()) {
            console.log('[server] 404 ' + urlPath);
            res.writeHead(404).end();
            return;
        }
        res.writeHead(200, { 'Content-Type': contentTypes[path.extname(full).toLowerCase()] ?? 'application/octet-stream' });
        fs.createReadStream(full).pipe(res);
    });
    return new Promise((res, rej) => { server.once('error', rej); server.listen(port, '127.0.0.1', res); });
}

let pageUrl;
if (liveUrl) pageUrl = liveUrl + query;
else {
    // A server already on the port would serve some other build.
    try { await serve(); } catch { console.error(`port ${port} is already in use; pass --port`); process.exit(2); }
    server.unref();
    pageUrl = `http://127.0.0.1:${port}${base}${query}`;
}

const angleArgs = angle === 'swiftshader' ? ['--use-angle=swiftshader', '--enable-unsafe-swiftshader'] : [`--use-angle=${angle}`];
// Ubuntu 24.04 (GitHub's runner image) blocks the unprivileged user namespaces Chrome's sandbox needs.
const sandboxArgs = isWindows ? [] : ['--no-sandbox'];
start(chrome, ['--headless=new', ...sandboxArgs, `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check',
    '--disable-extensions', '--disable-background-networking', `--window-size=${width},${height}`,
    // A real device scale factor: under Emulation's deviceScaleFactor alone, ResizeObserver's
    // devicePixelContentBoxSize still reports CSS pixels, so MonoGame would size the buffer at 1x.
    `--force-device-scale-factor=${dpr}`,
    '--use-gl=angle', ...angleArgs, `--remote-debugging-port=${debugPort}`, 'about:blank']);

let wsUrl;
for (let i = 0; !wsUrl; i++) {
    try { wsUrl = (await (await fetch(`http://127.0.0.1:${debugPort}/json/list`)).json()).find(t => t.type === 'page')?.webSocketDebuggerUrl; } catch { }
    if (!wsUrl) { if (i > 100) throw new Error('chrome did not start'); await sleep(200); }
}
const ws = new WebSocket(wsUrl);
await new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
let nextId = 1;
const pending = new Map();
const failures = [];
ws.onmessage = ev => {
    const msg = JSON.parse(ev.data);
    if (msg.id && pending.has(msg.id)) { pending.get(msg.id)(msg); pending.delete(msg.id); return; }
    if (msg.method === 'Runtime.consoleAPICalled') {
        const text = msg.params.args.map(a => a.value ?? a.description ?? '').join(' ');
        console.log(`[${msg.params.type}] ` + text.slice(0, 3000));
        if (text.includes('[frb-error]')) failures.push(text.slice(0, 500));
    }
    if (msg.method === 'Runtime.exceptionThrown') {
        const details = JSON.stringify(msg.params.exceptionDetails).slice(0, 3000);
        console.log('[page-exception] ' + details);
        failures.push('page exception: ' + details.slice(0, 500));
    }
};
const send = (method, params = {}) => new Promise(res => { const id = nextId++; pending.set(id, res); ws.send(JSON.stringify({ id, method, params })); });
const evaluate = async expression => (await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true })).result?.result?.value;

async function shot(name, label) {
    await evaluate(`(() => { let d = document.getElementById('frb-shot-label'); if (!d) { d = document.createElement('div'); d.id = 'frb-shot-label'; d.style.cssText = 'position:fixed;left:6px;bottom:6px;z-index:9999;font:bold 14px sans-serif;color:#fff;background:rgba(0,0,0,.75);padding:3px 7px;pointer-events:none'; document.body.appendChild(d); } d.textContent = ${JSON.stringify(label)}; })()`);
    const r = await send('Page.captureScreenshot', { format: 'png' });
    const file = path.join(outDir, name);
    fs.writeFileSync(file, Buffer.from(r.result.data, 'base64'));
    console.log('[driver] screenshot ' + file);
}

await send('Runtime.enable');
await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: dpr, mobile: !!opt.mobile });
if (opt.mobile) await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
console.log('[driver] loading ' + pageUrl);
await send('Page.navigate', { url: pageUrl });

let waitTimedOut = false;
for (const s of steps) {
    if (bootCheck && failures.length) break;
    if (s.wait !== undefined) await sleep(s.wait);
    else if (s.waitFor !== undefined) {
        const end = Date.now() + (s.timeout ?? 30000);
        while (!(await evaluate(s.waitFor))) {
            if (bootCheck && failures.length) break;
            if (Date.now() > end) { console.log('[driver] waitFor timed out: ' + s.waitFor); waitTimedOut = true; break; }
            await sleep(250);
        }
    }
    else if (s.shot !== undefined) await shot(s.shot, s.label ?? defaultLabel);
    else if (s.click !== undefined) {
        const [x, y] = s.click;
        await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y });
        await send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: 1 });
        await sleep(s.holdMs ?? 50);
        await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', clickCount: 1 });
    }
    else if (s.wheel !== undefined) {
        const [x, y] = s.wheel;
        await send('Input.dispatchMouseEvent', { type: 'mouseWheel', x, y, deltaX: 0, deltaY: s.deltaY ?? 0, modifiers: s.ctrl ? 2 : 0 });
    }
    else if (s.tap !== undefined) {
        const [x, y] = s.tap;
        await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] });
        await sleep(s.holdMs ?? 50);
        await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    }
    else if (s.key !== undefined) {
        const k = { key: s.key, code: s.code ?? s.key, windowsVirtualKeyCode: s.keyCode ?? 0 };
        await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', ...k });
        await sleep(s.holdMs ?? 100);
        await send('Input.dispatchKeyEvent', { type: 'keyUp', ...k });
    }
    else if (s.eval !== undefined) console.log('[driver] eval ' + JSON.stringify(await evaluate(s.eval)));
    else if (s.reload) await send('Page.reload', {});
    else if (s.resize !== undefined) await send('Emulation.setDeviceMetricsOverride', { width: s.resize[0], height: s.resize[1], deviceScaleFactor: dpr, mobile: !!opt.mobile });
}

if (bootCheck) {
    if (waitTimedOut) failures.push('the game did not report running frames in time');
    if (failures.length) {
        try { await shot('boot-failed.png', 'BOOT FAILED'); } catch { }
        for (const f of failures) console.error('::error::boot check failed: ' + f);
        process.exit(1);
    }
    console.log('[driver] boot check passed: ' + JSON.stringify(await evaluate('globalThis.__frbDiag')).slice(0, 300));
}
process.exit(0);
