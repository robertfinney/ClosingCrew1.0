# Closing Crew: Agent Crew Diagram

Agent roles, reporting lines and data flow for the Paperclip crew that builds **Closing Crew**.
Source: *Closing Crew Final GDD v1.4*, AI Architecture. Each role is defined in [`Agents/`](Agents/). For how a single ticket moves through the crew, see [`TicketLifecycle.md`](TicketLifecycle.md).

- **Solid arrows:** task briefs and reporting lines.
- **Dotted arrows:** artifacts and data passed between agents. Labels name the artifact.
- **Thick arrows:** approval gates owned by the Studio Director.

```mermaid
flowchart TD
    SD(["Studio Director<br/>(human - final call)"])
    GDD[/"Closing Crew GDD v1.4"/]
    REPO[("GitHub repo<br/>trunk/ Unity 6000.6.5f1")]
    BUILD[["Playable Unity build"]]
    SOCIAL{{"YouTube / X / Bluesky / Reddit<br/>Insta / TikTok / website / itch.io"}}

    subgraph PROD["Production"]
        ORC["Orchestrator<br/>40 calls"]
        GD["Game Director<br/>40 calls"]
        TD["Tech Director<br/>40 calls"]
    end

    subgraph PROG["Programming"]
        GE["Gameplay Engineer<br/>60 calls"]
        PE["Player Engineer<br/>40 calls"]
        IE["Inventory Engineer<br/>30 calls"]
        ME["Multiplayer Engineer<br/>40 calls"]
    end

    subgraph UIUX["UI/UX"]
        UX["UI/UX Designer<br/>40 calls"]
    end

    subgraph ART["Art"]
        LA["Lead Artist<br/>60 calls"]
        EA["Environment Artist<br/>50 calls"]
        TA["Technical Artist<br/>20 calls"]
        JA["Juice Artist<br/>40 calls"]
    end

    subgraph AUDIO["Audio"]
        AD["Audio Designer<br/>60 calls"]
    end

    subgraph QA["QA"]
        AT["Automation Tester<br/>30 calls"]
        DA["Data Analyst<br/>20 calls"]
    end

    subgraph MEDIA["Media"]
        TT["Timelapse Tracker<br/>20 calls"]
        FC["Film Crew<br/>20 calls"]
        PUB["Publisher<br/>30 calls"]
    end

    %% Command and reporting lines
    SD -->|requests| ORC
    ORC -->|status brief| SD
    ORC -->|JSON task spec| GD
    ORC -->|JSON task spec| TD
    TD --> GE & PE & IE & ME
    GD --> UX & LA & AD & AT & DA & TT & FC
    LA --> EA & TA & JA
    ORC --> PUB

    %% Inputs
    GDD -.->|mechanics| GD
    GDD -.->|build state + GDD| ORC
    GDD -.->|specs| GE & PE & IE & ME

    %% Code and asset flow into the repo
    GE -.->|C# scripts| REPO
    PE -.->|C# scripts| REPO
    IE -.->|C# scripts| REPO
    ME -.->|C# + Coherence netcode| REPO
    UX -.->|Canvas UI prefabs| REPO
    EA -.->|voxel map| REPO
    TA -.->|shaders + final sprites| REPO
    JA -.->|VFX + post-processing prefabs| REPO
    AD -.->|score / SFX / VO .wav| REPO
    LA -.->|style guide| UX & EA & TA & JA & AD

    %% Review loops
    REPO -.->|commit triggers review| TD
    REPO -.->|commit triggers review| GD
    TD -.->|code audit| ORC
    GD -.->|EvalReport pass/failedSpec| ORC
    LA -.->|StyleVerdict pass/issues| GD
    EA -.->|EvalReport pass/failedRules| LA
    IE -.->|item data + tooltips| UX
    AD -.->|stings| JA

    %% Build, QA and analytics
    REPO --> BUILD
    BUILD -.->|FuzzConfig runs| AT
    AT -.->|BugReport| ORC
    AT -.->|play data| DA
    DA -.->|AnalyticsReport| GD

    %% Media pipeline
    REPO -.->|before/after captures| TT
    TT -.->|4K timelapse .mp4| FC
    BUILD -.->|gameplay capture| FC
    FC -.->|4K screenshots, Shorts, videos| PUB
    PUB ==>|post approval request| SD
    SD ==>|approved| PUB
    PUB ==>|approved posts only| SOCIAL
    SD ==>|merge / release approval| REPO
```

## Token and call budget (from the GDD)

| Department | Agent | Calls | Input tokens | Output tokens |
|---|---|---:|---:|---:|
| Production | Orchestrator | 40 | 80,000 | 10,000 |
| Production | Game Director | 40 | 100,000 | 25,000 |
| Production | Tech Director | 40 | 95,000 | 20,000 |
| Programming | Gameplay Engineer | 60 | 100,000 | 50,000 |
| Programming | Player Engineer | 40 | 40,000 | 20,000 |
| Programming | Inventory Engineer | 30 | 40,000 | 20,000 |
| Programming | Multiplayer Engineer | 40 | 50,000 | 25,000 |
| UI/UX | UI/UX Designer | 40 | 40,000 | 20,000 |
| Art | Lead Artist | 60 | 100,000 | 50,000 |
| Art | Environment Artist | 50 | 40,000 | 20,000 |
| Art | Technical Artist | 20 | 40,000 | 20,000 |
| Art | Juice Artist | 40 | 50,000 | 25,000 |
| Audio | Audio Designer | 60 | 90,000 | 50,000 |
| QA | Automation Tester | 30 | 40,000 | 20,000 |
| QA | Data Analyst | 20 | 30,000 | 20,000 |
| Media | Timelapse Tracker | 20 | 20,000 | 10,000 |
| Media | Film Crew | 20 | 20,000 | 10,000 |
| Media | Publisher | 30 | 25,000 | 15,000 |
| **Total** | **18 agents** | **680** | **1,000,000** | **430,000** |

Total budget: **1,430,000 tokens**. Runtime LLM budget in the shipped game: **zero tokens per round**.
