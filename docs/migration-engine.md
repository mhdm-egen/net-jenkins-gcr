# Running an AI migration (user guide)

The **code-migration engine** upgrades a repository for you and delivers the result as a **pull
request** you review and merge. You drive it entirely from the admin UI — **Adoption → Migrations
(AI)**. It is *advisory*: it proposes a diff and opens a PR; it never merges anything.

Today's recipe is **NuGet modernization**: bump outdated NuGet packages to the newest stable version
available in your feed, and (optionally) have AI fix any build breaks the upgrade causes.

## How a migration flows

```mermaid
flowchart TD
    UI["Cockpit UI<br/>Start migration"] --> REQ["migration-api<br/>run created — Pending"]

    subgraph RUN["Running — the recipe (advisory)"]
        direction TB
        CLONE["Clone into a throwaway worktree<br/><i>branch selection · token auth for private repos</i>"]
        BUMP["NuGet recipe<br/>scan projects → newest stable (Nexus / nuget.org) → bump"]
        VERIFY{"Build-verify on?<br/><i>dotnet build — SDK image</i>"}
        FIX["AI fix-the-breaks<br/><i>Opus rewrites failing files · metered</i>"]
        DIFF["Proposed diff<br/>+ captured changed files"]
        CLONE --> BUMP --> VERIFY
        VERIFY -- "off / builds green" --> DIFF
        VERIFY -- "breaks + AI key" --> FIX
        FIX -- "rebuild" --> VERIFY
    end

    subgraph DELIVER["Publishing — delivery"]
        direction TB
        PUB["Re-apply the reviewed files<br/>onto a fresh clone"]
        BRANCH["commit → branch → push<br/><i>token auth</i>"]
        PR["Open GitHub pull request"]
        PUB --> BRANCH --> PR
    end

    REQ --> CLONE
    DIFF --> REVIEW["AwaitingReview<br/><i>durable pause · reaper recovers interrupted runs</i>"]
    REVIEW -- "Reject" --> REJ["Rejected — nothing applied"]
    REVIEW -- "Approve (in the cockpit)" --> PUB
    PR --> DONE["Succeeded<br/>'View pull request' →"]
    DONE --> MERGE["You review and merge the PR"]
```

*The engine spine (durable, restart-safe job states) carries every step; the **reaper** fails runs a
crash left mid-flight so they can be re-run. Each labelled capability is independently configurable —
see the table below.*

---

## What each step needs

The engine always proposes a version-bump diff. The richer steps light up when their prerequisite is
present — otherwise they soft-fail with a note and the rest still works.

| Capability | Requires | If missing |
|---|---|---|
| Propose the upgrade diff | a tracked repo with a Git URL; the repo reachable (public, or a token for private) | — |
| Constrain versions to *your* feed | `Migration:NuGet:FlatContainerBaseUrl` → a Nexus nuget proxy (defaults to nuget.org) | uses nuget.org |
| **AI fix-the-breaks** | `Ai:ApiKey` **and** `Migration:Recipe:VerifyBuild=true` | skipped; the diff still proposes bumps |
| **Open a PR** on approval | `Migration:Git:Token` (see [migration-git-token.md](migration-git-token.md)) | branch is pushed but no PR (or nothing, for private) |
| Private repositories | `Migration:Git:Token` (used to clone) | clone fails |

In the **dev Aspire stack** the AI key and `VerifyBuild=true` are already wired; add the git token to
enable PRs.

---

## Run one, start to finish

1. **Open the page** — left nav → **Adoption** → **Migrations (AI)** (`/adoption/migrations`).
   A banner appears here if the engine isn't configured.

2. **Start a migration** — click **Start migration**:
   - **Repository** — pick a tracked repo (the Git URL fills in automatically).
   - **Recipe** — *NuGet modernization* (the others are marked *planned*).
   - **Branch** — leave blank to use the repo's default branch.
   - Click **Start**. The run appears in the list as **Running**.

3. **Watch it** — click **Refresh** to update (runs are asynchronous). A run moves
   **Pending → Running → Awaiting review**. With build-verify + a key configured, "Running" also
   compiles the result and runs the AI fix pass, so it takes a little longer.

4. **Review** — click **View** on the run. You'll see:
   - a one-line **summary** (packages proposed, major-version bumps flagged, and a build note like
     `[builds clean]` or `[BUILD FAILS …]`),
   - the **proposed diff** (source-only — the exact change that will be delivered),
   - the **run log** (clone → bumps → build-verify → any AI fixes).

5. **Decide**:
   - **Approve** → the engine delivers: it re-applies the reviewed change on a
     `migration/<recipe>-<id>` branch, pushes it, and opens a **pull request**. The run goes
     **Publishing → Succeeded**, and the detail shows a **View pull request** link.
   - **Reject** → the run goes **Rejected**; nothing is applied.

6. **Merge on GitHub** — opening the PR is where the engine stops. Review the PR (it also runs through
   your normal CI/scan checks) and **you** merge it.

---

## Run states

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Running
    Running --> AwaitingReview: diff proposed
    Running --> Failed: errored
    AwaitingReview --> Publishing: Approve
    AwaitingReview --> Rejected: Reject
    Publishing --> Succeeded: PR opened
    Publishing --> Failed: delivery error
    Succeeded --> [*]
    Rejected --> [*]
    Failed --> [*]
```

| State | Meaning |
|---|---|
| **Pending** | Requested; not picked up yet. |
| **Running** | Cloning, bumping, and (if enabled) build-verify + AI fix. |
| **Awaiting review** | A diff is ready and parked for you — this is where you Approve/Reject. Restart-safe (it's just a saved row). |
| **Publishing** | Approved; the branch + PR are being created. |
| **Succeeded** | Delivered — see **View pull request**. |
| **Rejected** | You rejected the diff; nothing applied. |
| **Failed** | Errored before a reviewable diff, or delivery failed (the log/summary says why). |

---

## Reading the summary

The summary is built to be skimmable, e.g.:

> `web-app: propose upgrading 4 package(s), incl. 1 major-version bump(s) — review carefully [builds clean after 1 AI fix round(s)]. PR opened`

- **package count / major bumps** — majors are the risky ones; the diff shows exactly what changed.
- **build note** — one of: `builds clean`, `builds clean after N AI fix round(s)`,
  `BUILD FAILS (…) — needs a human`, `build not verified: …` (verify off / no SDK), or absent (verify off).
- **delivery note** — `PR opened`, `branch … pushed; PR creation failed`, or
  `branch … pushed (non-GitHub remote — no PR opened)`.

---

## What the engine does under the hood

Clone the repo into an isolated throwaway worktree → scan `*.csproj` + `Directory.Packages.props` for
package references → for each, pick the newest **stable** version from the feed that's strictly newer
→ rewrite the versions → (optionally) `dotnet build`; if it breaks and AI is configured, ask the model
for a corrected file per failing file and rebuild, up to a few rounds → produce the diff. On **approve**
it re-applies the reviewed files on a fresh clone, commits on a new branch, pushes, and opens the PR.
Everything is disposable except the run record and the PR.

**Cost:** the AI fix pass is metered like every other model call — see **AI → Usage & cost**, feature
`migration_fix_breaks`.

---

## Recipes

| Recipe | Status | What it does |
|---|---|---|
| **NuGet modernization** | available | Upgrade packages to newest stable in the feed + AI-fix the breaks. |
| **Framework upgrade** | planned | Raise the target framework / SDK-style csproj / fix API deprecations. |
| **Strangler extraction** | planned | Carve a module out of a monolith into its own deployable. |

Selecting a planned recipe parks the run with a "not implemented yet" note.

---

## Troubleshooting

- **"No applicable NuGet upgrades found"** — every package is already current (per the feed), or
  versions are pinned as ranges/floating (only exact numeric versions are bumped).
- **`BUILD FAILS … needs a human`** — the upgrade broke the build and AI couldn't fix it within the
  round limit (or no key). Review the diff + log and finish by hand.
- **`branch pushed; PR creation failed`** — the branch is on GitHub but the PR call was refused;
  usually the token lacks **Pull requests: write** (see the token doc). Open the PR from the branch,
  or fix the token and re-run.
- **Clone fails on a private repo** — set `Migration:Git:Token`; the engine uses it to clone.
- **The page shows an "unconfigured" banner** — `Migration:Api:BaseUrl` isn't set for web-admin
  (the Aspire host injects it; a standalone web-admin needs it in config).

See also: **[migration-git-token.md](migration-git-token.md)** for creating and wiring the token.
