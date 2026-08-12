# Git token for the code-migration engine

The **code-migration engine** (`migration-api`) delivers an approved migration by pushing a
`migration/<recipe>-<id>` branch and opening a **pull request** for a human to review and merge. It
never merges anything itself. To push + open the PR it needs a **GitHub Personal Access Token (PAT)**.

Without a token, the engine still runs end-to-end — it clones, proposes upgrades, (optionally) runs
the AI fix-the-breaks pass, and parks a reviewable diff. Only the final *delivery* step soft-fails
with a note (`no git token configured — set Migration:Git:Token to open PRs`).

The token is read from config key **`Migration:Git:Token`** (env var `Migration__Git__Token`). It is
a **secret** — never commit it or place it in a tracked file (per the repo's security rule; supply it
via env or a user-secret only).

---

## Create the token

### Option A — fine-grained PAT (recommended, least privilege)

1. GitHub → your avatar → **Settings** → **Developer settings** → **Personal access tokens** →
   **Fine-grained tokens** → **Generate new token**.
2. **Name**: e.g. `cicd-migration-engine`. Set an **Expiration**.
3. **Resource owner**: the account/org that owns the repos you'll migrate.
4. **Repository access** → **Only select repositories** → pick the repo(s) the engine will open PRs
   against.
5. **Permissions → Repository permissions**:
   - **Contents** → **Read and write** — push the migration branch.
   - **Pull requests** → **Read and write** — open the PR.
   - *Metadata → Read-only* is auto-selected/required; leave it.
6. **Generate token** and copy it (`github_pat_…`). You only see it once.

> If the repo is in an **organization**, an org owner may need to approve the fine-grained token
> before it works (GitHub marks it "pending" until then).

### Option B — classic PAT (simpler, broader)

1. Settings → Developer settings → **Tokens (classic)** → **Generate new token (classic)**.
2. Scope: **`repo`** (covers push + PR for private repos). Use **`public_repo`** if the repos are
   public.
3. **Generate token** and copy it (`ghp_…`).
4. If your org enforces **SSO**, click **Configure SSO** on the token and authorize it for the org.

---

## Configure the engine with the token

The token flows into `migration-api` as `Migration__Git__Token`. Pick the path that matches how you
run the stack.

### Aspire stack (dev)

Store it as a user-secret on the AppHost (the same pattern as the AI key), then it is injected into
`migration-api`:

```bash
dotnet user-secrets set "Parameters:GitToken" "github_pat_…" --project src/Aspire/Cicd.Aspire.Host
```

The AppHost passes it through to `migration-api` as `Migration__Git__Token`. Restart the AppHost to
pick it up.

### docker-compose

Add it to a repo-root `.env` (git-ignored) and reference it from the `migration-api` service:

```
MIGRATION_GIT_TOKEN=github_pat_…
```

### Standalone / any host

Set the environment variable directly before starting `migration-api`:

```powershell
$env:Migration__Git__Token = "github_pat_…"
```

```bash
export Migration__Git__Token="github_pat_…"
```

Optional related keys (defaults shown) under the same `Migration:Git` section:

| Key                         | Default               | Purpose                          |
|-----------------------------|-----------------------|----------------------------------|
| `Migration:Git:Token`       | *(empty)*             | The PAT. Empty ⇒ PRs soft-fail.  |
| `Migration:Git:AuthorName`  | `cicd-migration`      | Commit author name.              |
| `Migration:Git:AuthorEmail` | `migration@cicd.local`| Commit author email.             |

---

## Verify

With the token set and the engine running, approve a run in **Adoption → Migrations (AI)**. The run
moves to **Publishing**, then **Succeeded** with a **View pull request** link. On GitHub you'll see a
new `migration/<recipe>-<id>` branch and an open PR. Merging stays a human decision.

A non-GitHub remote (or a local path) still gets the branch pushed, but no PR is opened — the run
summary notes `pushed (non-GitHub remote — no PR opened)`.
