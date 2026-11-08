# Closing Crew: Ticket Lifecycle

How a single ticket moves through the Paperclip crew, from the Studio Director's goal to a merge on `main`.
This document refines the "raw orchestration for each ticket" in *Closing Crew Final GDD v1.4* (page 9), and replaces it where they differ. Each role is defined in [`Agents/`](Agents/).

![Ticket lifecycle diagram: Goal and Orchestrator, triage, owner agents on their own branches, parallel review gates, QA, integration, and the Studio Director's merge gate, with fail paths back to the owner](TicketLifecycle.png)

This diagram is the redrawn GDD page 9 artwork. A scalable version is in [`TicketLifecycle.svg`](TicketLifecycle.svg).

## Rules
1. **The Studio Director is the only one who merges.** Agents stage work on a ticket branch. Nothing reaches `main` or goes public without the Studio Director's approval (GDD, AI Architecture).
2. **Only the agents a ticket needs work on it.** Each ticket names its owner(s) and reviewers. The crew is never fanned out to every specialist.
3. **One branch and one worktree per ticket.** Engineers never share a worktree. Branch name: `ticket/<id>-<slug>`.
4. **Every gate has a fail path.** A failed review or test sends the ticket back to its owner as *Changes Requested*. After 2 failed loops, the ticket escalates to the Orchestrator, who re-scopes it or asks the Studio Director.
5. **The ticket's acceptance test is its Definition of Done.** QA checks that test first, then runs regression tests.
6. **Observers never block.** The Timelapse Tracker captures before/after states as a side channel. The Data Analyst runs per build or playtest, not per ticket.

## Flow

```mermaid
flowchart TD
    SD(["Studio Director<br/>sets goal"])
    ORC["Orchestrator<br/>writes JSON ticket"]
    TRI{"Triage<br/>Game Director: design scope<br/>Tech Director: technical scope"}
    OWN["Owner agent(s) only<br/>own branch + worktree<br/>code + unit tests / assets"]
    REV{"Review gates (parallel)<br/>Game Director: design + feel<br/>Lead Artist: StyleVerdict (art/UI/VO)<br/>Tech Director: MVVM + code audit"}
    QA{"Automation Tester<br/>acceptance test + regression"}
    INT{"Tech Director integrates<br/>rebase on main, re-run tests"}
    PKT["Orchestrator<br/>review packet"]
    GATE{"Studio Director<br/>approves?"}
    MAIN[("Merge to main<br/>(Studio Director)")]
    ESC["Escalate to Orchestrator<br/>after 2 failed loops"]
    TT["Timelapse Tracker<br/>before/after capture"]
    DA["Data Analyst<br/>per build / playtest"]

    SD --> ORC --> TRI
    TRI -->|Ready| OWN
    TRI -->|out of scope / unclear| ORC
    OWN -->|In Review| REV
    REV -->|pass| QA
    REV -->|Changes Requested| OWN
    QA -->|pass| INT
    QA -->|BugReport| OWN
    INT -->|green| PKT
    INT -->|conflict / red| OWN
    PKT --> GATE
    GATE ==>|approved| MAIN
    GATE -->|rejected| OWN
    OWN -.->|2nd failed loop| ESC
    ESC -.-> ORC

    OWN -.->|start / end hooks| TT
    MAIN -.->|build| DA
    DA -.->|AnalyticsReport| TRI
```

- **Solid arrows** show ticket handoffs. **Dotted arrows** are side channels that never block the ticket. The **thick arrow** is the Studio Director's merge gate.
- Film Crew and Publisher are not part of the ticket lifecycle. They run on the release and media pipeline in [`AgentCrewDiagram.md`](AgentCrewDiagram.md).

## Ticket states

| State | Entered when | Owned by |
|---|---|---|
| Backlog | The Orchestrator writes the ticket. | Orchestrator |
| Ready | Triage ranks the ticket and confirms its owner(s), reviewers and acceptance test. | Game Director / Tech Director |
| In Progress | The owner creates the ticket branch and worktree. | Owner agent(s) |
| In Review | The owner commits, and the work compiles with unit tests passing. | Reviewers |
| Changes Requested | Any review, the QA run, integration or the Studio Director rejects the work. | Owner agent(s) |
| Approved | Reviews and QA pass, and the integrated branch is green. | Orchestrator |
| Merged | The Studio Director approves and merges or pushes to `main`. | Studio Director |
| Escalated | The ticket fails 2 loops, or triage can't scope it. | Orchestrator |

## Ticket schema (Orchestrator output)

```json
{
  "id": "CC-042",
  "title": "Baler accepts up to 3 flattened boxes",
  "goal": "Studio Director goal this ticket serves",
  "gddRef": "GDD v1.4, Store loop",
  "owners": ["GameplayEngineer"],
  "reviewers": ["GameDirector", "TechDirector"],
  "targetFiles": ["trunk/Assets/ClosingCrew/Scripts/Gameplay/Baler.cs"],
  "acceptanceTest": "PlayMode test: carrying 3 cardboard to the baler bales all 3; a 4th is refused",
  "branch": "ticket/CC-042-baler-capacity",
  "budget": { "calls": 6, "tokens": 30000 },
  "state": "Backlog",
  "loops": 0
}
```

## Review packet (sent to the Studio Director)
- Ticket id, title and goal
- A summary of the diff and a link to the branch
- Each reviewer's verdict (EvalReport, StyleVerdict, code audit)
- Results of the acceptance and regression tests, plus any open BugReports
- Calls and tokens spent compared with the ticket budget
- Before/after captures, if the Timelapse Tracker recorded any

To save Orchestrator calls, the Orchestrator batches several *Approved* tickets into one review packet. Without batching, its 40-call budget allows only about 20 tickets.

## Changes from the GDD v1.4 diagram

| GDD v1.4 diagram | This lifecycle | Why |
|---|---|---|
| Tech Director merges, then the Studio Director receives a report. | The Studio Director approves and merges. | Matches the GDD rule "nothing merges without his approval". |
| No fail arrows. | Every gate returns failed work to the owner, and the ticket escalates after 2 loops. | Rework is the normal case. |
| The Game Director decomposes and assigns. The Orchestrator also writes the task spec. | The Orchestrator writes the ticket. The Game Director and Tech Director triage it. | One owner for each step. |
| Every specialist gets the ticket. The Environment Artist is missing. | Only the named owners get the ticket, and every roster agent is eligible. | Budget, plus "staffed onto any feature that needs it". |
| The Timelapse Tracker is on the critical path. | The Timelapse Tracker is a side-channel hook. | Capture shouldn't gate work. |
| Engineers share the gameplay worktree. | One worktree per ticket. | Parallel agents conflict in a shared tree. |
| The Lead Artist is an implementer only. | The Lead Artist is also a StyleVerdict review gate. | Matches the role table. |
| The Tech Director only reviews at integration. | The Tech Director audits code in the review gate and integrates later. | Catches MVVM issues before QA spends calls. |
| The Data Analyst runs per ticket, before merge. | The Data Analyst runs per build and playtest. | No gate value per ticket. |
| QA tests the branch only. | Tests run again after rebasing on `main`. | Keeps `main` green when tickets run in parallel. |
