# Push privacy gate

Run the read-only working-tree review with Node.js 20 or later:

```text
node scripts/privacy-audit.mjs
node scripts/privacy-audit.mjs --full-history
```

The first command scans tracked worktree content and names, commit/tag messages and
author/committer identities, binary metadata and runtime-derived local identities.
The second additionally scans reachable historical text. The dedicated GitHub
workflow checks full history on pushes and pull requests.

Review the exact authorized index with `--staged`; the worktree scan does not include
new untracked files. Use `--candidate-list <file>` for explicit new-file content
review without staging. Neither mode establishes full-history or gameplay acceptance.
`--pre-push` adds clean-tree and configured-remote checks; the ordinary hook does not
require that mode.

## Choose the runtime per clone

An installed pre-push hook defaults to `pwsh -NoProfile -File scripts/privacy-audit.ps1 -FullHistory`
when its local runtime key is absent. It never inherits a global or system setting.
After an authorized owner confirms the hook is executable in the index and the clone
already uses `core.hooksPath=scripts/githooks`, run `node scripts/install-hooks.mjs`
to select Node in that clone. A failed audit blocks the push with the original exit
code; the hook does not retry on the other runtime. PowerShell 7-only clones can
continue to use `scripts/install-hooks.ps1`.

## What the historical exceptions cover

The 55 reviewed exceptions in `scripts/privacy-history-exceptions.json` apply only
to exact, case-sensitive historical blob + Git path + `personal-path` matches.
A different blob, path, case or pattern is not covered. Current-tree text,
credentials, identities, messages, metadata and runtime anonymity remain checked.
Only explicitly hosted runs skip the runtime-identity vector. Findings do not
authorize history rewriting.

Image pixels do not require manual privacy review (2026-11-07 decision).
Filename/path, credentials, messages/identities, reachable history, binary metadata
and payload gates still apply. Historical binary metadata and compressed or opaque
binary content are not fully covered by the source scan.

CI keeps raw verification logs runner-local and uploads only the independently
validated, closed public JSON projection. A successful source audit does not make
raw logs safe to publish.
