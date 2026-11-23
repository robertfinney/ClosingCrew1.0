| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |
|---|---|---|---|---|---|
| Day, store interior (post-processing on) | 266 | 189 | 3.76 | 142.0 | 2131 |
| Night, store interior | 257 | 179 | 3.89 | 6.0 | 2057 |
| Night + mist (5 lit sheets, reveal) | 188 | 149 | 5.31 | 7.7 | 1506 |
| Night + mist, post-processing OFF (baseline) | 193 | 149 | 5.19 | 7.5 | 1541 |
| Night + mist + 30 enemies + 6 fires (stress) | 82 | 37 | 12.20 | 3421.3 | 656 |

| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |
|---|---|---|---|---|
| Enemy.Spawn (zombie, pre-warmed bodies: 2 per prefab) | 30 | 1.41 | 3.39 | 1.86 |
| FirePatch.Ignite | 6 | 0.36 | 1.63 | 1.63 |

Resolution 1920x1080, vsync off, NVIDIA GeForce RTX 3050 6GB Laptop GPU, Intel(R) Core(TM) Ultra 9 185H.

- Day, store interior (post-processing on): worst frame at 6.51 s, 44 GC collections
- Night, store interior: worst frame at 3.31 s, 44 GC collections
- Night + mist (5 lit sheets, reveal): worst frame at 2.04 s, 32 GC collections
- Night + mist, post-processing OFF (baseline): worst frame at 4.62 s, 32 GC collections
- Night + mist + 30 enemies + 6 fires (stress): worst frame at 5.56 s, 15 GC collections
