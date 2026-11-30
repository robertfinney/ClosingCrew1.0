# Closing Crew — Pipeline Audit Breakdown (README)

As of 29 Nov 2026. Full report: [Pipeline Audit & Cost Analysis](https://claude.ai/artifact/LdvkZRpMpi3RK4vYaHjJ12) · how output reaches the engine: [Integration Breakdown](https://claude.ai/artifact/QozRHHf4Nx5YShQShUBih1).

**Bottom line.** Six content pipelines produced a playable 1–4 player game in Unity 6000.6.5f1 for about **$105 of API-equivalent agent compute** ($0 cash; it runs on a subscription). The generate → evaluate → revise loop works. The weak points are reliability (28% of agent runs failed or were cancelled) and verification: agents cannot compile or run Unity, so every change is built, tested and looked at by a person on Windows.

## What was produced

| Pipeline | How it ran | Output in the game | Quality result |
|---|---|---|---|
| Character | Claude Code session | 5 rigged crew prefabs, 47 sprite parts, 10 animations, Character Editor | 2 Major found, revised |
| Enemy (round 1) | Claude Code session | 15 enemy prefabs (5 types × 3 variants) | 1 Major found, revised |
| Enemy (round 2) | Paperclip agents, LEV-47–59 | Giant Worm and Synthetic Robot: 6 more prefabs (21 total), 2 night events | 7/10, 3 Major, all fixed same day; not re-checked |
| Map | Claude Code session | 3 destructible voxel maps, 64-tile atlas | 5 Major found, revised |
| Style Guide | Paperclip agents, LEV-3–23 | UI skin, banners, fog, night lighting, VFX, post-processing | 6.5/10 → 8.0/10 |
| Item | Paperclip agents, LEV-24–45 | 33 items, 77 sprites, icons, loot and shelf prefabs | 7/10 → 8/10, 0 Major |

Game-side work alongside the pipelines: five work days per run with a dawn transition, events gated by work day, LAN and online multiplayer, stamina, a carried customer basket. **189 commits**, **358 PlayMode tests** (from 234), Windows builds r1–r23, WebGL r25. Full list of shipped content: [PipelineOutputInventory.md](PipelineOutputInventory.md).

## What it cost

| Work | Runs (failed) | Agent time | API-equivalent |
|---|---|---|---|
| Item pipeline | 27 (8) | 5 h 45 min | $38.00 |
| Style Guide pipeline | 26 (7) | 3 h 12 min | $29.99 |
| Enemy round 2 | 6 (3) | 1 h 24 min | $19.50 |
| Lead Artist follow-ups | 10 (1) | 1 h 29 min | $8.56 |
| Setup and map determinism | 6 (2) | 50 min | $9.06 |
| **Total** | **75 (21)** | **12 h 40 min** | **$105.11** |

Priced at Claude Opus 5.5 list rates from Paperclip's token logs. **Not counted:** the Studio Director's own Claude Code sessions (merges, builds, tests, fixes) and the three in-session pipelines, which left no token logs and likely cost more than the agents.

## What did not go well (honestly)

- **Agents never ran their code.** Every hand-off says "not compiled, not run". Defects that reached a merge candidate: 6 broken capture tests (LEV-34), basket products never visible (LEV-40), street lights dark in builds r20–r21.
- **Tests passed while the screen was wrong.** The basket and street-light bugs passed their tests; only looking at a render caught them.
- **Run plumbing failed often.** 21 of 75 runs failed or were cancelled: runner errors (11), sessions refused or quarantined (5), slow workspace setup (3), a refused workspace (1) and a ticket cancelled before it started (1). Several needed a container restart and a replacement ticket.
- **The Studio Director caused defects too.** A bulk revert of Build All's `.meta` noise reset `worm_tail`'s pivot; caught before commit.
- **Process slips.** Two agents marked their ticket done instead of in review, and commenting on a closed ticket wakes its agent (4 wasted runs).
- **A broken WebGL build was produced and nearly handed over.** `Closing Crew r24 WebGL` drew no store or map (only sprites and UI). Its settings, code and editor render were identical to the working builds, and a plain rebuild fixed it, so the cause is a bad build state, not confirmed further. The browser also logged a stripped `CapsuleCollider` class, fixed with a `link.xml`. The current build, **`Closing Crew r25 WebGL`**, was checked in headless Edge: store and map visible in the huddle and in a running work day, 0 console errors. Lesson: every WebGL build needs this browser check before it ships.

## Still open

- LEV-56 (robot death from every facing) is finished by the agent but not merged. LEV-58 (Lamprey spines) is merged and passes the suite, but its review captures were not re-run.
- No evaluator re-check of the Enemy round 2 fixes.
- The Enemy Build All is not deterministic yet (it rewrites every part `.meta`).
- Not built yet: soundtrack, narrator voice-over and ambient audio; playtest 2 feedback; itch.io release.
