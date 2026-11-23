| Scenario | Avg fps | 1 % low fps | Avg frame ms | Worst frame ms | Frames |
|---|---|---|---|---|---|
| Day, store interior (post-processing on) | 269 | 189 | 3.72 | 23.6 | 2154 |
| Night, store interior | 260 | 184 | 3.84 | 6.0 | 2084 |
| Night + mist (5 lit sheets, reveal) | 192 | 155 | 5.22 | 6.8 | 1533 |
| Night + mist, post-processing OFF (baseline) | 197 | 157 | 5.07 | 8.2 | 1579 |
| Night + mist + 30 enemies + 6 fires (stress) | 169 | 134 | 5.92 | 439.4 | 1352 |

| Per-spawn cost | Spawns | Avg ms | Max ms | First ms |
|---|---|---|---|---|
| Enemy.Spawn (zombie, pre-warmed bodies: 2 per prefab) | 30 | 1.46 | 2.08 | 2.08 |
| FirePatch.Ignite | 6 | 3.97 | 23.21 | 23.21 |

Resolution 1920x1080, vsync off, NVIDIA GeForce RTX 3050 6GB Laptop GPU, Intel(R) Core(TM) Ultra 9 185H.
