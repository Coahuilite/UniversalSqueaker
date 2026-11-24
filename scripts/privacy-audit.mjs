import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { runPrivacyAudit } from './engine/privacy-core.mjs';
import { batchByUtf16Budget, spawnGitStreaming } from './engine/runtime.mjs';
import { args, cli, config, git, hosted, repoRoot } from './us-script-support.mjs';

function validateLedger() {
  const ledger = JSON.parse(fs.readFileSync(path.join(repoRoot, config.privacy.historyExceptionsFile), 'utf8'));
  if (!Array.isArray(ledger.exceptions) || ledger.count !== ledger.exceptions.length) throw new Error('Malformed history exception ledger.');
  const keys = new Set();
  for (const e of ledger.exceptions) {
    if (!e || !/^[0-9a-f]{40}$/.test(e.blob) || typeof e.path !== 'string' ||
        e.path.split('/').some((part) => !part || part === '.' || part === '..') || /[\\:\x00-\x1f]/.test(e.path) ||
        e.pattern !== 'personal-path') throw new Error('Malformed US history exception.');
    const key = [e.blob, e.path, e.pattern].join('\0');
    if (keys.has(key)) throw new Error('Duplicate US history exception.');
    keys.add(key);
  }
}

// Keep the US legacy runtime-identity contract even for short values or local environment
// overrides that the shared profile does not scan. Report paths, never identity strings.
async function checkUsIdentityRemainder(flags) {
  if (hosted || process.env.TF_BUILD === 'True') return true;
  let username = '';
  try { username = os.userInfo().username; } catch {}
  const host = os.hostname();
  const all = new Set([process.env.USERNAME?.trim() || username, process.env.COMPUTERNAME?.trim() || host].filter(Boolean));
  if (all.size === 0) throw new Error('Privacy identity source is unavailable.');
  const ignoredByCore = new Set(['runner', 'admin', 'administrator', 'user', 'root', 'localhost', 'desktop', 'laptop', 'workstation']);
  const covered = new Set([username, host].filter((x) => x.length >= 4 && !ignoredByCore.has(x.toLowerCase())));
  const candidates = flags['candidate-list'] && fs.readFileSync(flags['candidate-list'], 'utf8').split(/\r?\n/).map((x) => x.trim()).filter(Boolean);
  const hits = new Set();
  for (const token of all) {
    if (covered.has(token)) continue;
    const base = ['grep', ...(candidates ? ['--no-index'] : flags.staged ? ['--cached'] : []), '-l', '-z', '-I', '-F', '-e', token, '--'];
    const needle = token.replace(/[.*+?^$|()[\]{}\\]/g, '\\$&');
    const boundary = new RegExp('(?<![A-Za-z0-9])' + needle + '(?![A-Za-z0-9])');
    for (const fileArgs of candidates ? batchByUtf16Budget(base, candidates) : [[]]) {
      const result = await spawnGitStreaming(repoRoot, [...base, ...fileArgs]);
      if (result.exitCode !== 0 && result.exitCode !== 1) throw new Error('Runtime identity grep failed.');
      for (const file of String(result.stdout).split('\0').filter(Boolean)) {
        const content = flags.staged ? git(repoRoot, ['show', ':' + file]) : fs.readFileSync(path.join(repoRoot, file), 'utf8');
        if (boundary.test(content)) hits.add(file);
      }
    }
  }
  if (hits.size) console.error('[FAIL] Runtime identity matched in ' + hits.size + ' file(s): ' + [...hits].join(', '));
  return hits.size === 0;
}

cli(import.meta.url, async (argv) => {
  const f = args(argv, ['candidate-list'], ['full-history', 'pre-push', 'staged']);
  validateLedger();
  if (f['pre-push']) git(repoRoot, ['rev-parse', '--verify', '--quiet', 'refs/heads/main']);
  const result = await runPrivacyAudit({
    repoRoot, policy: config.privacy, fullHistory: f['full-history'] || f['pre-push'],
    prePush: f['pre-push'], staged: f.staged, candidateList: f['candidate-list'],
    log: hosted ? () => {} : (line) => { if (line !== 'PRIVACY AUDIT CLEAN') console.log(line); },
  });
  const ok = await checkUsIdentityRemainder(f) && result.ok;
  console.log(ok ? 'PRIVACY AUDIT CLEAN' : 'PRIVACY AUDIT FAILED');
  if (!ok) process.exitCode = 1;
});
