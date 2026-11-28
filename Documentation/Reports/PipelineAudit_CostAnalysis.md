# Closing Crew — Pipeline Audit & Cost Analysis

28 Nov 2026 · Studio Director · Live doc: https://claude.ai/artifact/LdvkZRpMpi3RK4vYaHjJ12

## Executive summary

Six content pipelines and two tooling tickets shipped between 8 Oct and 28 Nov 2026 for about **$77 of API-equivalent agent compute**. Because the agents run on a Claude subscription, the cash cost is **$0 marginal**. The real constraint is not money but verification: the container agents cannot compile or run Unity, so every change still has to be built, tested and looked at on the Studio Director's Windows machine.

- **Throughput:** 157 commits, 25 Windows player builds (latest r22), 1 WebGL build, PlayMode suite grown from 234 to 309 tests.
- **Quality gates work:** both Paperclip pipelines went from a first evaluation of 6.5 and 7 out of 10 to 8 out of 10 on re-check, with no open Critical or Major defects.
- **Reliability is the weak point:** 17 of 59 agent runs (29%) failed, burning 107 of 587 agent-minutes (18%) on runner and workspace errors rather than work.
- **Verification gaps let defects through:** three shipped bugs were invisible to agents and caught only on Windows (6 failing capture tests, an empty customer basket, dark street lights in builds r20 and r21).

Top recommendations: give agents an isolated clone and a headless Unity runner, add on-screen render assertions to the test suite, and keep the generate, evaluate, revise loop, which is cheap relative to the defects it catches.

## Pipeline inventory

The three earliest pipelines ran as role-played agents inside Claude Code sessions; Style Guide, Item and the map-builder fix ran as real Paperclip agents with their own tickets and run logs.

| Pipeline | Dates (2026) | Ran as | Tickets | First evaluation | Final state |
| --- | --- | --- | --- | --- | --- |
| Character Generator | 14–22 Nov | Claude Code session (roles 18–20) | none | 2 Major, 11 defects | Revised, merged |
| Enemy Generator | 14–23 Nov | Claude Code session (roles 21–23) | none | 1 Major, 12 defects | Revised, merged |
| Map Generator | 14–28 Nov | Claude Code session (roles 24–26) | none | 5 Major, 12 Minor | Revised, merged |
| Style Guide | 21–23 Nov | Paperclip agents 28–30 + specialists | LEV-3 to LEV-23 | 6.5 / 10 | 8.0 / 10, approved |
| Item Generator | 27–28 Nov | Paperclip agents 31–33 + specialists | LEV-24 to LEV-45 | 7 / 10 (1 Major) | 8 / 10, 0 Major, all 22 tickets closed |
| Deterministic map build | 28 Nov | Paperclip Technical Artist | LEV-46 | n/a | Merged, 145 files stable |
| LAN multiplayer | Oct–Nov | Claude Code session | G1 branch | n/a | Merged, protocol v6 |

Every content pipeline followed the same loop: generate, evaluate with a SCORE and REASON per result, revise, then a Studio Director build, test and capture pass on Windows.

## Audit findings

The generate, evaluate, revise loop is sound; the failures sit in the plumbing around it and in what agents cannot see.

**What worked**

- Evaluators found real defects every time: the Item Evaluator caught that the game never spawned the 33 item prefabs (D1, Major), and the re-check found 4 new issues in the Studio Director's own fixes.
- Determinism tickets paid off at once: after LEV-45 and LEV-46, a one-field change produced a 304-line diff instead of about 350,000 lines.
- Ticket text that named exact files, constants and failure history merged without code fixes in 11 of the 14 follow-up tickets (LEV-33 to LEV-46).

**Failures and their cost**

| Failure | Runs | Effect |
| --- | --- | --- |
| Runner or provider error (`adapter_failed`, `native_provider_terminal_failed`) | 9 | Run lost; ticket retried or recreated |
| Isolated-workspace setup (`setup_failed`) | 3 | Clone onto the Windows-backed disk took over 10 minutes; LEV-37 never started and was replaced by LEV-40 |
| Session interrupted or quarantined | 4 | Evaluator ended its turn waiting on subagents; needed a container restart and new tickets (LEV-28, 30, 31 cancelled) |
| Workspace validation | 1 | Run refused |

**Process risks**

- **Agents edit the live repo.** First runs worked in the mounted repo, not a clone, and left changes staged together; the Studio Director had to split four tickets' files by hand before committing.
- **No agent can compile or run Unity.** Every agent hand-off said "not compiled, not run". Code that looked right failed on Windows (see Quality and verification).
- **Tests passed while the screen was wrong.** LEV-40's tests asserted the basket products existed; on screen none were visible. A night test checked that street lights were on, not that they gave light.

## Cost analysis

All 59 Paperclip runs since 1 Nov used 4.27 M input tokens, 1.59 M output tokens and 140.6 M cache-read tokens, worth **about $77** at Claude Opus 5.5 API list prices ($4 input, $20 output, $0.20 cache read per million tokens). Paperclip records every run as `subscription_included` and $0, so this is an equivalent, not a bill.

| Work | Runs (failed) | Agent time | Output tokens | API-equivalent |
| --- | --- | --- | --- | --- |
| Item Generator (LEV-24 to LEV-45) | 27 (8) | 5 h 45 min | 0.75 M | $38.00 |
| Style Guide (LEV-3 to LEV-23) | 26 (7) | 3 h 12 min | 0.61 M | $29.99 |
| Paperclip setup (LEV-1, LEV-2) | 5 (2) | 39 min | 0.17 M | $6.36 |
| Deterministic map build (LEV-46) | 1 (0) | 11 min | 0.06 M | $2.70 |
| **Total** | **59 (17)** | **9 h 47 min** | **1.59 M** | **$77.05** |

- **Where the money goes:** output tokens are 41% of the cost and cache reads 36%. Long agent turns re-read the repo context many times, so caching keeps them cheap; without it, the 140.6 M cached tokens would cost about $560 at the full input rate.
- **Waste:** failed runs used 107 agent-minutes (18%). The single costliest role per useful result was the Item Evaluator: 6 runs, 4 failed, 100 minutes for one report.
- **Unit cost:** about $1.83 and 14 agent-minutes per successful run, counting the failed runs' cost.
- **Not measured:** the Studio Director's own Claude Code sessions (the merges, Windows builds, test runs and fixes) and the three in-session pipelines (Character, Enemy, Map) left no token logs. On this project they likely cost more than the Paperclip agents. Unity time per merge pass was about 15 to 25 minutes of builds and tests.

## Quality and verification

Every merge was gated on a full PlayMode run on Windows, and the suite grew by 75 tests while staying green.

![The PlayMode suite grew from 234 to 309 tests in five days](PipelineAudit_TestSuiteGrowth.png)

*Studio Director PlayMode runs on Windows, 23–28 Nov 2026.*

Three defects reached a merge candidate because agents could not run Unity, and were caught only by the Windows pass:

| Defect | Source | Caught by | Cost |
| --- | --- | --- | --- |
| 6 capture tests failed in setup (offline map index is -1) | LEV-34 | Full PlayMode run | One-line test fix |
| Basket products never visible (stale refresh, hidden behind walls) | LEV-40 | In-game capture | Two code fixes, 4 debug renders |
| Street lights dark at night in builds r20 and r21 | Studio Director map rebuild | Manual check on request | Two builds shipped with the bug |

Builds produced: Windows players r10 to r22, the WebGL build of r22, and StyleGuideReview r1 to r24 for capture work.

## Recommendations

The biggest saving is Studio Director time, not tokens: move verification closer to the agents and make failures cheaper.

1. **Give each agent its own clone on the container's own disk.** Clones there took 26 seconds against over 10 minutes on the Windows-backed mount. This removes the `setup_failed` runs and stops agents staging changes in the live repo.
2. **Add a headless Unity runner agents can call.** A Linux Unity editor in the container (or a Windows runner reached through a queue) would let agents compile and run PlayMode before hand-off. That would have caught the LEV-34 and LEV-40 defects before review.
3. **Assert what the player sees, not only that objects exist.** Make render-based checks part of the suite: product sprites above the basket rim, light intensity at night, markers on the camera side of a shelf. The throwaway render tests used during this audit are a starting template.
4. **Retry once, then recreate.** Runner errors cost 9 runs. Automate the pattern that worked by hand: one retry with the last run id, and a fresh ticket if the session is quarantined.
5. **Forbid waiting on background subagents in every ticket template.** That one behaviour caused 3 cancelled evaluation tickets.
6. **Track the Studio Director's own usage.** Log Claude Code session tokens per merge pass so the next audit can price the whole pipeline, not just the agents.
7. **Keep the evaluator loop.** At about $2 a run it found a Major defect in each Paperclip pipeline and 4 new issues in follow-up work; it is the best-value step in the pipeline.
