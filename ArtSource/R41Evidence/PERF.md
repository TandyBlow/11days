# R41 性能实测（编辑器 Play Mode）

环境：Windows 11，RTX 4060 Laptop 8 GB，16 GB RAM，Unity 2022.3.27f1c1，Built-in Forward，1920×1080，VSync off，Game view。
场景：SampleScene，隐藏原城镇建筑（保留道路），按 1.10×0.62 世界网格生成 N 栋 R41 3D 建筑（平房/高脚屋/鱼店/瞭望塔循环），R41 地面/接地/阴影/窗光全部开启。
采样：预热 40 帧，统计 269–300 帧；CPU 帧时来自 `Time.unscaledDeltaTime`，draw call/batch/tris/verts 来自 `UnityStats`（编辑器读数，含编辑器开销）。

| N | avg ms | p95 ms | p99 ms | min–max | draw calls | batches | tris | verts | 总分配 MB | Mono MB |
| --: | --: | --: | --: | --: | --: | --: | --: | --: | --: | --: |
| 4（showcase + 原城镇） | 9.51 | 12.38 | 15.34 | 7.14–52.10 | 131 | 131 | 70,122 | 136,762 | 483 | — |
| 57 | 10.09 | 13.63 | 20.81 | 7.86–45.01 | 359 | 359 | 953,810 | 1,899,461 | 419 | 680 |
| 100 | 12.30 | 17.88 | 44.73 | 9.23–49.10 | 533 | 533 | 1,662,669 | 3,313,242 | 426 | 679 |

GPU / 显存（编辑器中 `FrameTimingManager` + `Profiler.GetAllocatedMemoryForGraphicsDriver`）：

| N | GPU 帧时 | 采样 | 显存 |
| --: | --: | -- | --: |
| 57 | 4.30 ms | 单次可用样本 | 300 MB |
| 100 | 最大 5.42 ms | 90 帧，全部有样本 | 301 MB |

GPU 帧时在编辑器里不是每帧都返回；100 栋取 90 帧最大值，57 栋只拿到一次有效样本。GPU 不是瓶颈（CPU/编辑器开销更高）。

说明：
- 4 行为 R40 showcase（原城镇保留，131 draw calls 含城镇）；57/100 行为隐藏原城镇后的纯 3D 密度测试；两者不是严格同场景对比。
- 4 栋 showcase 使用合并 prefab（8 个 MeshRenderer）；57/100 栋为真实 `BuildingInstance` + 3D 视觉替换 + 接地/阴影/窗光，接近正式游玩路径。
- 100 栋 p99 44.7 ms 的尖峰主要出现在编辑器 GC/扫描帧；avg 12.3 ms、p95 17.9 ms。构建版需用 `-r41density` 复测。
- 几何：57 栋 114 个 mesh renderer，100 栋 200 个；合并前 4 栋为 647 个，若按 100 栋直接使用未合并 FBX，renderer 数量会到 1.6 万级。
- GPU 显存：`Profiler.GetAllocatedMemoryForGraphicsDriver` 通过反射读取（避免 API 更新弹窗）；57/100 栋约 300 MB。总分配为 CPU 侧 `GetTotalAllocatedMemoryLong`。GPU 帧时来自 `FrameTimingManager`，编辑器里并非每帧可用。
- 原始数据：`perf_57_raw.txt`、`perf_100_raw.txt`（drawCalls=-1 是运行时读不到 UnityStats；上表为同帧编辑器侧读数）。
