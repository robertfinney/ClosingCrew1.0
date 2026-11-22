# Style Guide Pipeline

The [Style Guide Agent](../../Agents/Style%20Guide%20Agent.pdf) brief is run by three Paperclip agents in a self-correcting loop:

1. The [Style Guide Generation Agent](../../Agents/28-StyleGuideGenerationAgent.md) applies the style guide.
2. The [Style Guide Evaluator Agent](../../Agents/29-StyleGuideEvaluatorAgent.md) tests it and gives every result a SCORE and a REASON.
3. The [Style Guide Revisor Agent](../../Agents/30-StyleGuideRevisorAgent.md) revises the work, adds juice, keeps the frame rate up and reports to the Studio Director.

All three agents are hired in Paperclip. The work is tracked under ticket **LEV-3**.

| Batch | Ticket | PDF items | Status |
|---|---|---|---|
| 1. UI | LEV-4 | a-d, h-j, r, s, u | Done ([log](StyleGuideGenerationLog.md#batch-1-ui-lev-4-pdf-items-a-d-h-j-r-s-u)) |
| 2. Atmosphere | LEV-5 | k-n, t | Done ([log](StyleGuideGenerationLog.md#batch-2-atmosphere-lev-5-pdf-items-k-n-t)) |
| 3. World | LEV-6 | e-g, o | Next |
| 4. Effects | LEV-7 | p, q, v | Planned |
| Evaluation | LEV-8 | 4-5 | After batch 4 |
| Revision and final report | LEV-9 | 6-12 | After evaluation |

`Reference/` holds the images from the PDF: the HUD mockup and the three car references. `Captures/` holds the review screenshots.
