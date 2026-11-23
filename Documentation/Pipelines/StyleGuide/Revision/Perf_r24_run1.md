| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |
|---|---|---|---|---|---|
| Day, store interior (post-processing on) | 302 | 221 | 3.31 | 22.8 | 2421 |
| Night, store interior | 295 | 214 | 3.39 | 5.6 | 2360 |
| Night + mist (5 lit sheets, reveal) | 207 | 161 | 4.84 | 6.8 | 1654 |
| Night + mist, post-processing OFF (baseline) | 215 | 161 | 4.64 | 7.1 | 1723 |
| Night + mist + 30 enemies + 6 fires (stress) | 176 | 134 | 5.68 | 8.9 | 1410 |

| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |
|---|---|---|---|---|
| Enemy.Spawn (zombie, pre-warmed bodies: 2 per prefab) | 30 | 1.33 | 1.78 | 1.78 |
| FirePatch.Ignite | 6 | 0.32 | 1.41 | 1.41 |

Resolution 1920x1080, vsync off, NVIDIA GeForce RTX 3050 6GB Laptop GPU, Intel(R) Core(TM) Ultra 9 185H.

- Day, store interior (post-processing on): worst frame at 0.01 s, 50 GC collections
- Night, store interior: worst frame at 3.68 s, 52 GC collections
- Night + mist (5 lit sheets, reveal): worst frame at 3.40 s, 34 GC collections
- Night + mist, post-processing OFF (baseline): worst frame at 0.12 s, 35 GC collections
- Night + mist + 30 enemies + 6 fires (stress): worst frame at 4.54 s, 33 GC collections

Frames slower than 200 ms from the first window on: 0
