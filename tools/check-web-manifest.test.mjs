// node --test tools/check-web-manifest.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import test from 'node:test';
import { checkWebManifest } from './check-web-manifest.mjs';

function site(files) {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), 'manifest-test-'));
    for (const [rel, text] of Object.entries(files)) {
        fs.mkdirSync(path.dirname(path.join(root, rel)), { recursive: true });
        fs.writeFileSync(path.join(root, rel), text);
    }
    return root;
}

test('every listed file present passes', () => {
    const root = site({ '_monogame/content-manifest.txt': 'Content/a.png\r\nContent/b/c.json\n\n', 'Content/a.png': '', 'Content/b/c.json': '' });
    assert.deepEqual(checkWebManifest(root), []);
});

test('a listed file missing from the folder fails', () => {
    const root = site({ '_monogame/content-manifest.txt': 'Content/a.png\nContent/.gitignore\n', 'Content/a.png': '' });
    const problems = checkWebManifest(root);
    assert.equal(problems.length, 1);
    assert.match(problems[0], /Content\/\.gitignore/);
});

test('a missing asset-pack entry fails', () => {
    const root = site({ '_monogame/content-manifest.txt': '', '_monogame/asset-packs/level1.txt': 'Content/level1.tmx\n' });
    assert.match(checkWebManifest(root)[0], /asset-packs\/level1\.txt lists 'Content\/level1\.tmx'/);
});

test('no content manifest fails', () => {
    assert.match(checkWebManifest(site({ 'index.html': '' }))[0], /missing _monogame\/content-manifest\.txt/);
});

test('a .gitignore anywhere in the folder fails, even when listed and present', () => {
    const root = site({ '_monogame/content-manifest.txt': 'Content/.gitignore\n', 'Content/.gitignore': '*\n' });
    const problems = checkWebManifest(root);
    assert.equal(problems.length, 1);
    assert.match(problems[0], /Content\/\.gitignore/);
});
