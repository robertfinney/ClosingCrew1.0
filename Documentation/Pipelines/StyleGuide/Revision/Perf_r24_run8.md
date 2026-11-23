| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |
|---|---|---|---|---|---|
| Day, store interior (post-processing on) | 286 | 198 | 3.50 | 27.3 | 2295 |
| Night, store interior | 221 | 158 | 4.53 | 7.7 | 1768 |
| Night + mist (5 lit sheets, reveal) | 191 | 149 | 5.24 | 7.8 | 1526 |
| Night + mist, post-processing OFF (baseline) | 212 | 160 | 4.71 | 6.9 | 1700 |
| Night + mist + 30 enemies + 6 fires (stress) | 163 | 119 | 6.13 | 9.5 | 1305 |

| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |
|---|---|---|---|---|
| Enemy.Spawn (zombie, pre-warmed bodies: 2 per prefab) | 30 | 1.34 | 1.77 | 1.77 |
| FirePatch.Ignite | 6 | 0.31 | 1.39 | 1.39 |

Resolution 1920x1080, vsync off, NVIDIA GeForce RTX 3050 6GB Laptop GPU, Intel(R) Core(TM) Ultra 9 185H.

- Day, store interior (post-processing on): worst frame at 0.01 s, 46 GC collections
- Night, store interior: worst frame at 3.70 s, 38 GC collections
- Night + mist (5 lit sheets, reveal): worst frame at 4.84 s, 32 GC collections
- Night + mist, post-processing OFF (baseline): worst frame at 7.30 s, 36 GC collections
- Night + mist + 30 enemies + 6 fires (stress): worst frame at 6.51 s, 29 GC collections

Frames slower than 200 ms from the first window on: 0
