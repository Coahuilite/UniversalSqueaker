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
Manual `--pre-push` (PowerShell `-PrePush`) checks public Markdown changed in commits
ahead of the configured upstream and adds the existing mechanical checks. The ordinary
hook does not require that mode or an upstream.

## What the installed hook checks before sending

The hook requires complete local history: a shallow clone is rejected before the
audit because its outgoing range cannot be determined. Run `git fetch --unshallow`
first. In a complete clone, the hook runs the full-history audit and checks changed
public Markdown in every outgoing commit, even when a later commit removes the
offending content. It reads each ref update supplied by Git on standard input:

- An existing ref: commits reachable from the local SHA but not the remote SHA.
- A new ref: commits reachable from the local SHA but not from any locally known
  remote-tracking ref for the destination remote. This exclusion is allowed only
  for a configured named remote with exactly one push URL, matching both the URL
  supplied by Git to the hook and the remote's fetch URL. Comparison removes
  trailing slashes and the `.git` suffix and lowercases only the scheme and host.
  Direct URL pushes and other unproven destinations are rejected. Use a named
  remote with matching fetch and push addresses; after correcting the destination,
  run `git fetch <remote>` and retry.
- A deleted ref: no outgoing commits to check. The existing full-history audit
  still runs.

All records in a multi-ref push are checked. An invalid record or a range that
cannot be determined locally blocks the push with a diagnostic. The hook uses the
actual destination, not the current branch's upstream. The CI full-history scan
continues to check the existing historical vectors and current-tree Markdown;
it does not replace the hook's review of the outgoing commits before transmission.

### Known boundary

The hook does not contact the remote to check whether its tracking refs are still
current. If a remote branch was deleted after the last fetch, excluded commits
were previously public on that remote. Run `git fetch --prune` before pushing to
refresh the known refs.

## One implementation, two command entry points

Node.js 20 or later is required for the audit and the installed hook. Existing
PowerShell 7 callers may continue to invoke `scripts/privacy-audit.ps1` with
`-FullHistory`, `-PrePush`, `-Staged` or `-CandidateList`; the wrapper forwards
these options to Node and returns its output and exit code. All modes now use the
Node audit, including its full-history behavior in manual `--pre-push` mode and
its selected-content vectors for staged and candidate-list reviews.

The hook always runs `scripts/privacy-audit.mjs` with `--full-history`, the remote
name and URL, and Git's original standard input. It ignores the former clone-local
runtime selection. A missing Node executable or failed audit blocks the push.
An authorized owner can install the hook with `scripts/install-hooks.ps1` after
confirming it is executable in the index; clones already using
`core.hooksPath=scripts/githooks` need no runtime selection or setup change.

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
