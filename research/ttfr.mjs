// Time to first render of the Blazor WASM shell: headless Chrome, cold HTTP cache, logged-in session.
// Usage: node ttfr.mjs <baseUrl> <runs>
import { spawn } from 'node:child_process';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const base = process.argv[2] ?? 'http://localhost:5002';
const runs = Number(process.argv[3] ?? 5);
const port = 9333;
const profile = mkdtempSync(join(tmpdir(), 'ttfr-'));
const chrome = spawn('google-chrome-stable', ['--headless=new', `--remote-debugging-port=${port}`,
  `--user-data-dir=${profile}`, '--no-first-run', '--disable-extensions', 'about:blank'], { stdio: 'ignore' });
const sleep = ms => new Promise(r => setTimeout(r, ms));

let targets;
for (let i = 0; i < 50 && !targets; i++) {
  try { targets = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); } catch { await sleep(100); }
}
const ws = new WebSocket(targets.find(t => t.type === 'page').webSocketDebuggerUrl);
await new Promise(r => ws.onopen = r);
let id = 0; const pending = new Map(); const listeners = [];
ws.onmessage = e => {
  const m = JSON.parse(e.data);
  if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); }
  else listeners.forEach(l => l(m));
};
const send = (method, params = {}) => new Promise(r => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const evaluate = async expr => (await send('Runtime.evaluate', { expression: expr, returnByValue: true })).result?.result?.value;
const waitFor = async (expr, ms = 60000) => {
  for (const end = Date.now() + ms; Date.now() < end; await sleep(20)) { const v = await evaluate(expr); if (v) return v; }
  throw new Error(`timeout: ${expr}`);
};

await send('Page.enable'); await send('Network.enable'); await send('Runtime.enable');
await send('Page.addScriptToEvaluateOnNewDocument', { source: `
  new MutationObserver((_, o) => { if (document.querySelector('.mud-layout')) { window.__fr = performance.now(); o.disconnect(); } })
    .observe(document, { childList: true, subtree: true });` });

// Log in once through the mock OpenID Connect provider; the cookie stays for all runs.
await send('Page.navigate', { url: `${base}/login/company` });
await waitFor(`!!document.querySelector('input[name=username]')`);
await evaluate(`document.querySelector('input[name=username]').value='planner';
  document.querySelector('textarea[name=claims]').value=JSON.stringify({tid:'11111111-1111-1111-1111-111111111111',oid:'1',preferred_username:'planner@example.test',name:'Pat Planner'});
  document.querySelector('form').submit()`);
await waitFor(`location.origin === '${new URL(base).origin}' && !!window.__fr`);

let bytes = 0, requests = 0;
listeners.push(m => { if (m.method === 'Network.loadingFinished') { bytes += m.params.encodedDataLength; requests++; } });
await send('Network.setCacheDisabled', { cacheDisabled: true });
const times = [];
for (let i = 0; i < runs; i++) {
  await send('Network.clearBrowserCache');
  bytes = 0; requests = 0;
  await send('Page.navigate', { url: `${base}/` });
  await sleep(50);
  const t = await waitFor(`window.__fr`);
  await sleep(1500); // let late requests finish before counting bytes
  times.push(t);
  console.log(`run ${i + 1}: first render ${t.toFixed(0)} ms, ${requests} requests, ${(bytes / 1024).toFixed(0)} KiB transferred`);
}
const sorted = [...times].sort((a, b) => a - b);
console.log(`median ${sorted[Math.floor(sorted.length / 2)].toFixed(0)} ms, min ${sorted[0].toFixed(0)}, max ${sorted.at(-1).toFixed(0)}`);
ws.close(); chrome.kill();
