| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |
|---|---|---|---|---|---|
| Day, store interior (post-processing on) | 264 | 184 | 3.79 | 24.3 | 2118 |
| Night, store interior | 235 | 174 | 4.26 | 6.8 | 1877 |
| Night + mist (5 lit sheets, reveal) | 183 | 146 | 5.47 | 7.8 | 1462 |
| Night + mist, post-processing OFF (baseline) | 195 | 155 | 5.14 | 7.4 | 1558 |
| Night + mist + 30 enemies + 6 fires (stress) | 160 | 127 | 6.24 | 9.1 | 1283 |

| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |
|---|---|---|---|---|
| Enemy.Spawn (zombie, pre-warmed bodies: 2 per prefab) | 30 | 1.53 | 3.43 | 2.06 |
| FirePatch.Ignite | 6 | 0.38 | 1.67 | 1.67 |

Resolution 1920x1080, vsync off, NVIDIA GeForce RTX 3050 6GB Laptop GPU, Intel(R) Core(TM) Ultra 9 185H.

- Day, store interior (post-processing on): worst frame at 0.01 s, 43 GC collections
- Night, store interior: worst frame at 3.99 s, 41 GC collections
- Night + mist (5 lit sheets, reveal): worst frame at 2.20 s, 31 GC collections
- Night + mist, post-processing OFF (baseline): worst frame at 6.99 s, 33 GC collections
- Night + mist + 30 enemies + 6 fires (stress): worst frame at 5.11 s, 32 GC collections
