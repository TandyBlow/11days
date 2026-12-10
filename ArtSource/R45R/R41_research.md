# R4.1 研究备忘录与下载申请（2026-12-10）

状态：2026-12-10 已批准并执行——TripoSR、Poly Haven（rock_07、rock_face_02）、Kenney Nature Kit
已下载并实验；Rock Generator、SAM 3D Objects 暂缓未下载。执行结果见
`ArtSource/R45Evidence/R4.1/r2_README.md`。

按 R4 评审意见做调研；**本文件仅为申请，未下载任何模型或代码**。

## 一、成熟岩石资产（CC0，优先）

| 来源 | 内容 | 许可 | 状态 |
|---|---|---|---|
| Kenney Nature Kit | 岩石/自然包（含 rock 标签） | CC0 | 页面已核实（kenney.nl/assets/nature-kit） |
| Poly Haven "Rocks & Stone" | 单件岩石模型，可导出 glTF/FBX/blend | CC0 | 分类页存在；具体条目待核实（列表走其 API） |
| Quaternius 自然包 | Stylized/Ultimate Nature 系列，含岩石道具 | 站点许可页（一般 CC0，待核实） | 站点已核实，无岩石专包 |

Sketchfab 的 CC-BY 模型需要署名，暂不列入。授权合适的现有模型可下载后
在 Blender 内做顶点级形状/比例修改（对应“现有资产修改”路线）。

## 二、Blender 雕刻与网格编辑参考（文献，无需下载）

- Blender Manual：Sculpt Mode（dyntopo、遮罩、抓取类笔刷）。
- Blender Manual：bmesh API、Displace 修改器、Bevel/Decimate、Remesh。
- 本机 R4.1 传统路线已用：icosphere + 平面切割 + 值噪声 + `dissolve_limit`（见 R4.1 README）。

## 三、开源岩石生成工具（待核实）

- Blender 官方扩展仓库 `Add Mesh: Rock Generator`（程序化岩石，开源）。
- 社区 Geometry Nodes 岩石节点组（GitHub；具体仓库待核对后申请）。

## 四、单图三维重建候选（R3 重评估）

| 方案 | 许可 | 显存（来源） | 备注 |
|---|---|---|---|
| SAM 3D Objects | SAM License | 未注明 | GitHub `facebookresearch/sam-3d-objects` 已核实；HF `facebook/sam-3d-objects` 为门控仓库，申请需法定姓名/出生日期/组织 |
| TripoSR | MIT | ~6GB（GitHub 摘要，待核实） | 8GB 显存边缘可行；最快 |
| InstantMesh | Apache-2.0 | ~8–10GB | 需另下 Zero123++ 权重 |
| TRELLIS | MIT | ~12–16GB + CUDA 扩展 | 需 Linux 环境，本机不可行 |
| Hunyuan3D 2.x | Tencent 社区许可 | ~16–24GB | 有条件限制，本机不可行 |

结论：8GB 显存的 RTX 4060 Laptop 上，只有 TripoSR（及勉强 InstantMesh）可跑；
SAM 3D Objects 需要门控申请并通过许可审阅，本轮先不申请下载。

## 五、下载申请清单（未经批准不下载）

1. Kenney Nature Kit（CC0，约几十 MB）——现有资产修改路线。
2. Poly Haven 岩石模型 1–2 件（CC0，约 10–50MB/件，具体条目批准后再选定）——现有资产修改路线。
3. TripoSR 代码与权重（MIT，约 1.5GB，待核实）——AI 单物体重建路线，概念图局部裁切作为输入。
4. Blender `Rock Generator` 扩展（开源，约 <1MB）——生成器路线对照。

暂不申请：SAM 3D Objects、TRELLIS、Hunyuan3D（门控/显存/许可原因）。

## 六、已完成的免下载工作

R4.1 中央地面修复 + 岩石样本 A/B 的程序化灰模已先交付（传统网格建模路线），
见 `ArtSource/R45Evidence/R4.1/README.md`。
