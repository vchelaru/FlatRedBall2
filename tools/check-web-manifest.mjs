// Fails when a published web build would not start because a file its content manifest lists is
// missing. MonoGame's web host downloads every line of _monogame/content-manifest.txt (and of a
// staged _monogame/asset-packs/<name>.txt) before Main runs, and aborts startup on the first 404.
// Also fails on any .gitignore under the folder: the gh-pages deploy honors it, so files it names
// (or the .gitignore itself) would be listed but not shipped.
//
//   node tools/check-web-manifest.mjs <publish wwwroot>
//
// Run it on the exact folder that is deployed, after every step that changes that folder.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

/** Returns one message per problem; empty when every manifest entry exists. */
export function checkWebManifest(wwwroot) {
    const problems = [];
    const monogame = path.join(wwwroot, '_monogame');
    const manifests = [];
    const main = path.join(monogame, 'content-manifest.txt');
    if (fs.existsSync(main)) manifests.push(main);
    else problems.push(`missing _monogame/content-manifest.txt`);
    const packs = path.join(monogame, 'asset-packs');
    if (fs.existsSync(packs)) {
        for (const f of fs.readdirSync(packs)) if (f.endsWith('.txt')) manifests.push(path.join(packs, f));
    }

    for (const manifest of manifests) {
        const name = path.relative(wwwroot, manifest).replaceAll('\\', '/');
        const entries = fs.readFileSync(manifest, 'utf8').split(/\r?\n/).map(l => l.trim()).filter(l => l.length > 0);
        for (const entry of entries) {
            const full = path.join(wwwroot, entry);
            if (!fs.existsSync(full) || !fs.statSync(full).isFile()) problems.push(`${name} lists '${entry}', which is not in the folder`);
        }
    }

    for (const f of findGitignores(wwwroot)) {
        problems.push(`'${path.relative(wwwroot, f).replaceAll('\\', '/')}' would make the gh-pages deploy drop files; move the ignore rule outside wwwroot`);
    }
    return problems;
}

function findGitignores(dir) {
    const found = [];
    for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
        const full = path.join(dir, e.name);
        if (e.isDirectory()) found.push(...findGitignores(full));
        else if (e.name === '.gitignore') found.push(full);
    }
    return found;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const root = process.argv[2];
    if (!root) { console.error('usage: node check-web-manifest.mjs <publish wwwroot>'); process.exit(2); }
    const problems = checkWebManifest(path.resolve(root));
    for (const p of problems) console.error('::error::' + p);
    if (problems.length) process.exit(1);
    console.log('content manifest OK: every listed file exists in ' + root);
}
