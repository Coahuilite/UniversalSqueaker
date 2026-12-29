# Push privacy gate

Run the read-only working-tree review with Node.js 20 or later:

```text
node scripts/privacy-audit.mjs
node scripts/privacy-audit.mjs --full-history
```

The first command checks tracked working files and names, readable binary
metadata, commit and tag messages, and author, committer and tagger identities.
On a local machine it also looks for the current account and host, including
short names. Only explicitly hosted runners skip that machine-dependent step.

Use `--full-history` before publication. It requires a complete clone and checks
all locally reachable commits, tags, branch and tag names, historical filenames,
text and readable metadata. This includes files later deleted. Git supplies
raw objects in batches; identical content can be read once without losing the
different names or commit ranges where it occurred. A missing object or an
incomplete path inventory stops the review. The dedicated GitHub workflow runs
this mode on pushes and pull requests.

Choose the bytes you intend to share:

- `--staged` reads the index, including its own policy, not a later working copy.
- `--candidate-list <file>` reads a UTF-8 list of repository-relative filenames,
  one per line. This is the way to check untracked drafts. Names are literal,
  not globs. Paths through links or reparse points are refused.
- Manual `--pre-push` (PowerShell `-PrePush`) adds the clean-tree and local Git
  checks and reviews changed Markdown ahead of the configured upstream. Without
  an upstream it also checks changed Markdown in HEAD commits outside locally
  recorded remote-tracking history. This is a local comparison, **not** a
  verified destination range. It never narrows the full history scan.

Candidate and index reviews check content only. The hook does not require
manual mode or an upstream. No audit command contacts the remote.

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

All records in a multi-ref push are checked, including tips not named by a
local branch. An invalid record or a range that cannot be determined locally
blocks the push. The hook uses the actual destination, not the current branch's
upstream. CI cannot substitute for that review before transmission.

Keep public Markdown in UTF-8 or BOM-marked UTF-16, with relative links inside
the repository. These publication checks apply to the selected files and changed
outgoing documents. The historical privacy scan also looks for private exchange
headers and local file links; it does not retroactively enforce today's relative
link layout on every old revision.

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

The hook runs `scripts/privacy-audit.mjs --full-history --git-hook` with Git's
original standard input. It passes the destination to Node in the process
environment rather than copying a URL onto another command line. Node removes
both fields before starting local Git commands. A missing Node executable or a
failed audit blocks the push.
An authorized owner can install the hook with `scripts/install-hooks.ps1` after
confirming it is executable in the index; clones already using
`core.hooksPath=scripts/githooks` need no runtime selection or setup change.

## Investigating a finding without copying it

Use the rule and scope in the diagnostic. Local locations are short Git object
IDs or one-based file numbers in Git index order (list order for drafts). For
local interactive runs, pass `--show-paths` (PowerShell `-ShowPaths`) to print
repository-relative paths for content findings whose filenames themselves passed
privacy checks; failing filenames remain redacted and `--show-paths` is refused
in CI and `--git-hook`. Inspect the indicated object privately. Do not paste its
contents, a personal filename or the failing command line into an issue, a commit
or a rule file. Hosted diagnostics omit these locations. Fix new disclosures
before sharing; discovering a historical match does not authorize rewriting
history.

For local `--full-history` and `--pre-push` runs, clean non-binary historical
blobs outside the outgoing range are cached inside `.git/us-privacy-audit-cache.json`
under a combined SHA-256 key of the audit scripts, policy, historical exceptions
and runtime identity (no raw identity is written). Working-tree, staged,
candidate, outgoing, binary, policy and excepted blobs always scan live. Pass
`--no-cache` (PowerShell `-NoCache`) to force a cold scan; CI runners always
perform cold scans without caching.

## What the historical exceptions cover

The maintainer retained 67 specific findings in history through `bb2b9f0`:
the original 55 personal-path matches, local identifiers in ten document
versions and one commit message, and one institutional contact in an old image
signing certificate. The number encountered depends on reachable objects and
runtime identity. This is not a date cutoff or a blanket exception for old files.

`scripts/privacy-history-exceptions.json` holds only opaque commitments to the
Git object ID, exact case-sensitive Git path (empty for a commit), and rule,
separated by NUL bytes. The audit also verifies the integrity of the complete
reviewed set. It does not store or hash the matched strings. Never add a name,
email address, sample value, path list or raw finding to the policy.

The same content at a different path or case, a changed object, another rule,
or a later reintroduction cannot borrow an approval. Neither selected files
nor changes in a known outgoing range receive historical exemptions.

## Public GitHub author names

A public GitHub display name can coincide with the local username. The
maintainer has confirmed the public attribution on squash commit `e6ba4a7`.
The existing `reviewedMetadata` commitment identifies that commit, empty path
and rule. During the metadata scan the audit reads the attribution from that
object in memory. No name, email address or hash of either is configured or
printed. Later merges need no new entries.

Only the author display field qualifies, including on outgoing commits.
The complete author name and GitHub no-reply address must match the reviewed
pair exactly, the committer must be the GitHub bot, and the display name must
equal the local username. The audit reports an aggregate count. If the
reference is unavailable, the identity changes, or the name also matches
the hostname, the ordinary checks apply. Matching metadata does not establish
who signed a commit.

The audit checks the rest of the raw commit independently. The same local
name in a message, trailer, another field, tag, path or file can still block
the audit. All other rules continue to cover the original bytes. Historical
exceptions remain restricted to their original scope.

## Other review boundaries

Image pixels do not require manual privacy review (2026-11-07 decision).
Filename/path, credentials, messages/identities, reachable history, binary metadata
and payload gates still apply. The source scan inspects PNG metadata and
extractable strings; it does not inspect pixels, unpack all embedded formats
or establish that a built package is safe to publish.

CI keeps raw verification logs runner-local and uploads only the independently
validated, closed public JSON projection. A successful source audit does not make
raw logs safe to publish.
