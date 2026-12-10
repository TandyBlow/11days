# R45-R 归档索引（自动化岛屿建模路线终止）

终止日期：2026-12-10。终止依据：R4.1 第五轮粗体量评审不通过（倒角长方体、区段形状与原画地貌不符），评审建议结束自动化岩壁建模路线，不进入细节制作、不开展第六轮。**该结论仅针对现有 Agent 建模方式，不否定三维重建技术路线本身。**

此后地貌制作转向成熟资产购买或人工三维美术制作；实时风格化渲染研究独立推进（见 `ArtSource/R45Evidence/R6/` 调查）。

## 各轮结果与去向

| 轮次 | 内容 | 结果 | 证据位置 | 提交 |
|---|---|---|---|---|
| R0 | 概念图地貌解析（区域/岩面/水线/可建设区） | 通过（v3） | `ArtSource/R45Evidence/R0/v3/` | c920871 |
| R1 | 相机与三维空间假设（三组白模） | 失败案例，保留 | `ArtSource/R45Evidence/R1/` | adc97b3 |
| R2 | MoGe-2 ViT-L 深度/点云/相机交叉验证 | 技术通过 | `ArtSource/R45Evidence/R2/`（`r2_meta.json` 含 E1/E2/N/D 相机帧） | 38496a1 |
| R2.1 | 9 类点云、地表拟合、崖体统计、SDXL/DA-V2 对照 | 技术通过 | `ArtSource/R45Evidence/R21/` | 1f5a459 |
| R4 v1 | 高度场白模（0.5 网格整岛） | 未通过美术验收 | `ArtSource/R45Evidence/R4/` | 863de1f |
| R4.1 r1 | 程序化岩石 A/B | 未通过，保留对照 | `ArtSource/R45Evidence/R4.1/rockA_*; rockB_*` | a130dcb |
| R4.1 r2 | TripoSR 8 组输入重建；Poly Haven/Kenney 对照 | 未达美术要求（输入类型限制） | `ArtSource/R45Evidence/R4.1/r2_*` | 597c13e |
| R4.1 r3 | 脊线自动布石（两壁小样） | 未通过（薄墙为主体） | `ArtSource/R45Evidence/R4.1/r3_*` | fc3b775 / 2287141 |
| R4.1 r4 | 旧薄墙切除 + 38 块逐块手写布石 | 未通过（圆石堆积） | `ArtSource/R45Evidence/R4.1/r4_*` | e48667e |
| R4.1 r5 | 四组大型可编辑体量 | 未通过（倒角长方体）；路线终止 | `ArtSource/R45Evidence/R4.1/r5_*` | 9026ec2 |

云盘：`round45\R45R\R0..R4.1`（评审材料，每轮综合图与报告）。本地渲染原图、旋转序列、模型权重等在 `ArtSource/R45R/` 本地目录（vendor/ 不进 git）。

## 可复用数据（后续资产制作/人工美术的参考输入）

1. **相机帧数学**：`ArtSource/R45Evidence/R2/r2_meta.json` —— 概念相机 E1/E2/N 基与 D=57.216，`world_pos(X,Y,Z)=E1·X+E2·Y+N·(Z−D)`，fov_x 33.6°，1348×1167；同机位渲染对照可复现。
2. **地貌分区数据**：`ArtSource/R45R/04_whitebox/r4_faces.json` —— 8 个岩面 hull、z 上下界、面积（west_upper/west_lower/nw_band/north_wall/east_tower/east_boulders/shore_rock_a/b）。
3. **清理后的地形高度场**：`r41_r5_masses.blend` 中的 r4_whitebox（西/北旧薄墙已切除、南段薄鳍已删）；R4 白模 `r41_whitebox.blend` 为未切割原版。
4. **高度场清理管线**：`Tools/r45r_r4_height.py`（植被排除、中值平滑、残差清理、分量替换、崖区上限）。
5. **rock_07 v2 修改参数**：厚度 ×1.55、高度 ×1.22、斜顶 0.14x、p95 凸点修剪、顶部收 6%（`Tools/r45r_r4_westwall.py` 内 `mod` 段）；TripoSR 环境 `ArtSource/R45R/env_triposr`（本机可跑）。
6. **四组体量参考尺寸**：`ArtSource/R45Evidence/R4.1/r5_masses/r5_masses.json`（若人工建模，可作为区域划分和尺寸的起点参考）。
7. **工具箱**：`Tools/r45r_r2_*.py`（渲染/拼图/相机）、`r45r_r3_*`、`r45r_r4_*`、`r45r_r5_*` 全套可复现脚本。

## 失败教训（供人工美术和后续研究参考）

- 高度场薄墙不能承担可见岩面；移除后地形切边本身就是下一层"假"的来源。
- 单块岩石复制+变换拼不出连续崖面；数量越多、圆石堆积感越强。
- 大型倒角长方体在粗体量阶段就会被否——地貌形状必须按区域逐段定制，无法用参数化块体近似原画的非规则轮廓。
- 原画的关键结构：连续崖面 + 横向层理 + 中部向村庄的突出体 + 宽阔不规则的崖顶 + 崖脚与沙滩的自然过渡。这五项是后续投入（资产或人工）必须直接满足的验收点。

## 后续

- 地貌：成熟资产包/人工美工调查（R6 调查，预览 only，不购买）。
- 渲染：Unity 实时风格化渲染研究计划重建（测试场景 + 商业/开源/学术方案调查）。
