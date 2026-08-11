# Modern .NET CI/CD Control Plane — Executive Briefing

*Ship in minutes, not weeks.*

---

# Executive summary

A **repo-agnostic CI/CD control plane** that moves software delivery from **weeks → same-day** while **building on the systems you already run**. It orchestrates your existing **Jenkins** builds and **Sonatype Nexus** artifacts and automatically deploys commit-pinned, immutable containers to **Google Cloud Run or Kubernetes** (and whole **.NET Aspire** apps) — with per-PR preview environments, progressive rollouts, and one-click rollback. On top of the delivery pipeline it adds supply-chain scanning, DORA metrics, an optional AI assistance layer, cost metering, and a read-only agent interface (MCP).

![The Overview dashboard — delivery KPIs, deploy health, and a live activity feed.](screenshots/overview.png)

**Why it matters to delivery leadership**

- **Business outcome** — moves the four delivery metrics leadership reports on (DORA: lead time, deployment frequency, change-failure rate, time-to-restore) in the right direction, while cutting always-on infrastructure spend and idle build/packaging time.
- **Low-risk adoption** — *strangler-fig*: point it at a repo you already have, carve off the first service, and expand. No big-bang rewrite, no data migration; value on day one.
- **No lock-in** — multi-cloud, multi-build, multiple application types. Artifacts stay in Nexus, builds and logs in Jenkins, runtime in your cluster — it adds a control plane, not another data store.
- **Safe by design** — SBOM + CVE gate before publish, digest-pinned immutable artifacts, approval gates, and health-gated rollouts with automatic rollback.

> The financial figures in this document are **directional templates, not claims** — plug in your own build times, VM spend, and release cadence to size them. The consistent pattern is the point: *hours → minutes, weeks → same-day, always-on → pay-for-use.*

---

## The problem it replaces

Most teams still ship through a **monolithic build packaged into VMs**. That status quo taxes the three numbers leadership is measured on — **lead time, throughput, and risk**:

| Today's pipeline | What it costs |
| --- | --- |
| Monolithic build, 30+ min | Slow feedback; CI is a bottleneck for every change |
| Packaged into VM images, hours | Heavy, mutable artifacts; hard to trace back to a commit |
| Running on always-on VMs | Idle capacity, manual scaling/recovery, config drift |
| Weeks to build & deploy, big batches | High blast radius, slow time-to-value |
| Manual rollback | Long, error-prone recovery when something breaks |
| One shared staging queue | Reviews serialize; environments collide |
| Tickets & tribal knowledge | No provenance, no audit trail, gatekeeping by people |

---

## Business outcomes

**The four delivery numbers, moved in the right direction (DORA):**

| Metric | From → To | How |
| --- | --- | --- |
| **Lead time for changes** | weeks → **same-day** | commit-pinned builds + automated CI→deploy handoff |
| **Deployment frequency** | batched → **on every merge** | event-driven auto-deploy, no manual promotion queue |
| **Change failure rate** | **lower by design** | digest-pinned artifacts, approval gates, SBOM + CVE gate, drift detection |
| **Time to restore** | hours → **minutes** | one-click rollback to the exact prior known-good digest |

**Where the cost comes back** (directional levers, not a quote):

- **Infrastructure** — always-on, over-provisioned VMs → **pay-for-use**, elastic Cloud Run / Kubernetes.
- **Engineering time** — 30-minute builds and hours-long packaging are paid idle time → **minutes**.
- **Time-to-market** — faster lead time isn't just cost saved, it's **value delivered sooner**.
- **Incidents & risk** — immutable artifacts + gates + fast rollback shrink both the odds and the cost of a bad release.

**Adoption without a rewrite (strangler-fig).** Point it at a repo you already have → carve off the first service → turn on auto-deploy and per-PR previews → expand and add gates as confidence grows. Because it **runs on the systems you already own** (Jenkins for builds, Nexus for artifacts, your cluster for runtime), there's no data migration and no new store to operate.

---

## Capabilities at a glance

| Area | What you get |
| --- | --- |
| **CI orchestration** | Repo-agnostic build → scan → publish pipelines over your Jenkins; live run status; commit provenance on every build |
| **Supply-chain security** | CycloneDX SBOMs, a CVE gate that fails the build, dependency graph, license analysis, build-to-build dependency diff |
| **Artifact registries** | Browse published NuGet packages, Docker images, and per-build SBOMs in Nexus |
| **Deployment** | Cloud Run + Kubernetes + whole-app Aspire; auto-deploy on publish; promote/rollback by digest; approval gates |
| **Progressive delivery** | Blue-green and ingress-weighted canary on vanilla Kubernetes, health-gated with auto-rollback — no service mesh required |
| **Preview environments** | An isolated, browsable environment per PR, auto-created and torn down |
| **Kubernetes & Cloud** | Read-only cluster browsing + lifecycle actions; Google Artifact Registry / Cloud Run views |
| **DORA metrics** | The full DORA four computed from real run history, plus a weekly narrative digest to Slack/email |
| **AI assistance** *(optional)* | Grounded, cached, metered explanations for CVEs, failures, drift, licenses, and release notes; an agentic read-only "Ask the platform" |
| **Cost metering** | A usage & cost ledger for AI tokens, build/deploy activity, and storage — with optional budgets |
| **Agent access (MCP)** | A read-only Model Context Protocol gateway so any AI agent can query the platform safely |

---

## Architecture at a glance

Five **event-driven microservices**, coupled only by integration events on a message bus — CI publishes *facts*, deployment *reacts*, neither calls the other:

- **web-admin** — the Blazor Server admin UI (everything pictured here).
- **jenkins-api** — CI: pipelines, runs, builds, commit provenance.
- **deployment-api** — the promotion engine (Cloud Run / Kubernetes / Aspire), rollouts, previews, DORA.
- **metering-api** — the usage & cost ledger.
- **mcp-gateway** — the read-only agent (MCP) surface.

Reliability comes from **Wolverine + RabbitMQ with a durable SQL outbox/inbox**, so events are never lost and handlers are idempotent. Each service owns its **own SQL Server database** (the platform stores config, run history, and provenance references — artifacts stay in Nexus, logs in Jenkins, runtime state in the cluster). The whole stack runs locally under **.NET Aspire** (and as containers via docker-compose), built throughout in **Clean Architecture** with first-class OpenTelemetry.

**Stack:** .NET 10 · C# · ASP.NET Core · EF Core 10 · Blazor Server + MudBlazor · Wolverine (CQRS + bus + SQL outbox) · SQL Server · RabbitMQ · Redis · .NET Aspire · Jenkins · Sonatype Nexus · Trivy · CycloneDX · Aspir8 · crane · Kubernetes · Google Cloud Run / Artifact Registry · Anthropic SDK · Model Context Protocol.

---

# Features

## 1. Delivery overview & DORA metrics

A single-pane **Overview** dashboard shows delivery KPIs, deploy health, and a live activity feed (updated over SignalR). The **Deployment → Metrics** page computes the full **DORA four** — deployment frequency, lead time (commit → production), change-failure rate, and time-to-restore — server-side from real run history, alongside success rate, average duration, and a 14-day chart. The same figures export over OpenTelemetry and can be narrated to Slack/email on a **weekly delivery digest**.

![DORA delivery metrics — success rate, change-failure rate, average duration, and a 14-day deploy chart.](screenshots/delivery-metrics.png)

## 2. CI orchestration & shift-left build pipeline

Define persisted **pipeline chains** that drive your Jenkins jobs (build → scan → publish) for *any* Git repo — nothing is hardcoded to one app. A server-side run executor streams live stage status, and every build carries **commit provenance** (author, subject, commit time) plus links to its SBOM. Security is shifted left: the scan job produces a CycloneDX SBOM and runs a **CVE gate that fails the build** (`FAIL_ON_SEVERITY`) plus a Trivy image scan *before* anything reaches a registry.

![A Jenkins CI pipeline run — ordered build → scan → publish steps with a streaming stage console.](screenshots/pipeline-run.png)

## 3. Supply-chain security (SCA)

Every scanned build produces a CycloneDX SBOM stored durably in Nexus. The **SCA** screens render it as an interactive **dependency graph** (components and edges, with vulnerable nodes flagged), a severity-ranked **CVE inventory** (the same data the build gate acts on), and a **license analysis** that categorizes components and flags conflicts. A **dependency diff** compares two builds — packages added / removed / upgraded / downgraded, license changes, and the CVE delta — so you can see exactly what a release changes in your supply chain.

![Interactive CycloneDX dependency graph for an image, with vulnerable nodes highlighted.](screenshots/sbom-visualizer.png)

![CVE inventory for the same image — a severity-ranked table with affected packages and advisory sources.](screenshots/vulnerabilities.png)

## 4. Artifact registries (Nexus)

Published artifacts land in **Sonatype Nexus** and are browsable in-app: the **NuGet** hosted repository of packages, the **Docker** container registry, and a **raw SBOM repository** that holds `bom.json` / `vulnerabilities.json` / `bom-vex.json` per build — durable supply-chain provenance that feeds the SCA screens. Deep links jump to the Nexus server for the full repository view. Artifacts are **commit-pinned and immutable**; deploys reference them by `@sha256` digest, so what you test is exactly what ships.

## 5. Deployment & progressive delivery

The event-driven **deployment** service promotes artifacts to multiple targets: **Google Cloud Run** (digest-preserving `crane` copy Nexus → Artifact Registry, then the Cloud Run admin API), **Kubernetes** (in-process server-side apply), and **whole .NET Aspire apps** to Kubernetes via Aspir8. Service × environment **mappings** with per-mapping auto-deploy mean CI can publish and deployment reacts automatically; **rollback** redeploys a prior run's exact digest-pinned manifest (not a rebuild), and **promotion** moves the same pinned manifest between environments. Deploys to **protected environments** park for human **approval**.

![Service → environment deployment mappings across Kubernetes and Cloud Run, with per-mapping auto-deploy.](screenshots/deployment-targets.png)

**Progressive delivery on vanilla Kubernetes** — blue-green (a parallel slot, health-gated, with a Service-selector swap and automatic rollback) and **ingress-weighted canary** (real nginx traffic weighting), with **no service mesh or Argo Rollouts required**.

![An Aspire app deployed into a parallel blue slot namespace, health-gated, with promote / rollback.](screenshots/blue-green-rollout.png)

**Preview environments** — an ephemeral, isolated, browsable environment per PR/branch, auto-created on the branch and torn down on close (or by TTL).

![An active per-PR preview environment with a browsable URL and a TTL expiry.](screenshots/preview-environments.png)

**Whole-app Aspire deploys** — per-workload images pinned by digest, the manifest fetched from Nexus, with an auto-provisioned image-pull secret and a full deploy log on the run detail.

![Aspire app run detail — per-workload images pinned by digest, manifest fetched from Nexus.](screenshots/aspire-deploy.png)

## 6. Kubernetes & Cloud

A read-only **cluster browser** lets you pick a kube context, list namespaces, drill into workloads / pods / services / ingresses, and tail pod logs — with lifecycle actions (rolling-restart a Deployment, scale replicas, delete a pod) each behind a confirmation. A consolidated **Deployed apps** view aggregates the live health of every Aspire app and active preview (with URLs). The **Cloud → Google** section browses Google Artifact Registry images and Cloud Run services (the promotion targets), with an Azure section reserved for future work.

## 7. AI assistance *(optional)*

An optional AI layer turns the platform's structured, noisy data into plain-language help. Every explanation is **grounded** (it cites the CVE record, the log lines, the SBOM entry — and refuses rather than inventing), **Redis-cached**, and **metered**. Model **tiers** are chosen by the shape of the input, not its importance. With no API key configured, the AI actions simply don't appear.

- **Explain this CVE** — a grounded explanation of a vulnerability *in the context of the affected package*, on the SBOM vulnerability rows.
- **Explain this failure** — triages *why* a pipeline run or a deploy failed, from the failing job's console tail or the deploy's typed failure kind, and turns it into a specific fix.
- **Assess licenses / explain drift / explain the changes** — a ship / don't-ship call on license findings; running-vs-deployed image drift explained; an AI narrative over the dependency diff.
- **Release notes** — summarizes what shipped across a build range, grouped by theme.
- **Ask the platform** — a read-only **agentic** assistant that answers questions ("which services are running a CVE-flagged image?", "what deployed Friday?") by calling read-only lookup tools over live platform data, showing which tools it used. It can *propose* an action (promote / rollback / approve) as a link to the real, guarded button — but never performs it. **AI is advisory; it never gates the pipeline or acts on its own.**

## 8. Cost metering & budgets

A general **usage & cost ledger** (its own service) records every AI model call — rated into immutable input / output / cache rows at versioned prices — alongside **build and deploy activity** meters and scheduled **storage gauges** (Nexus repo sizes). The **Usage & cost** page slices it by window, by meter, and — for AI — by model and by feature, with a cache-hit rate and an optional advisory **budget** bar. Costs are labelled *estimated*; the ledger is the persistent, queryable record behind the live OpenTelemetry meters.

![The Usage & cost page — by-meter totals, AI cost, tokens, cache-hit rate, and by-model / by-feature breakdowns.](screenshots/ai-usage-cost.png)

## 9. Agent access (MCP)

A dedicated **mcp-gateway** service exposes a **read-only, Tier-0** tool surface over the control plane via the Model Context Protocol (Streamable HTTP) — so any MCP client (Claude Code, Claude Desktop, an internal agent) can **query** builds, deploys, SBOM-backed data, and cost, but **cannot change anything**. The **MCP tools** page shows the live tool catalog, gateway health, and copy-paste connect snippets; the **MCP playground** runs those same tools live from the browser — the exact path an agent uses — with one-click scenarios.

![The MCP tools page — gateway status, connect snippets for Claude Code / Claude Desktop, and the live read-only tool catalog.](screenshots/mcp-hub.png)

![The MCP playground — one-click scenarios and a tool explorer that runs the read-only tools live.](screenshots/mcp-playground.png)

---

# Adoption & next steps

**Strangler-fig, not big-bang.** Risk stays low and value starts on day one:

1. **Point it at the existing repo** — repo-agnostic CI builds the monolith as-is: faster feedback, immutable artifacts, zero code changes.
2. **Carve off the first service** — extract one component into a container; it builds, scans, and publishes independently.
3. **Turn on auto-deploy + previews** — that service deploys on publish and gets a preview per PR.
4. **Expand and add gates** — repeat service by service; add approval gates and promotion as more moves over.

**A measurable first step:** stand up the platform against **one repository**, measure build time, release lead time, and infra spend, and review the DORA metrics after 30 days to set the rollout pace from real data.

## Learn more

- **Run it locally** — `docs/getting-started.md`
- **Architecture** — `docs/architecture.md`
- **Full feature catalog** — `docs/features.md`
- **AI layer & metering reference** — `docs/ai.md`
- **Leadership pitch deck** — `docs/platform-pitch.md`
- **Adoption plan & role decks** — `docs/adoption/`
