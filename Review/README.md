# Review 目录

供远程审查读取的阶段材料。每次阶段性开发完成后更新，不等待外部确认。

## 结构
- `PROGRESS.md`：当前进度、分支、代码 SHA、测试状态、已知问题。
- `CHANGES.md`：自上次审查以来的提交与未提交改动清单。
- `EXPERIMENTS.md`：策略实验数据表与口径说明。
- `evidence/`：实验 CSV、实机截图（1280 宽 JPEG）与对应 Base64 文本。
- `test_image.b64.txt`：传输测试用 Base64 图片（纯 UTF-8 文本，不走 Git LFS）。

## 读取 Base64 图片
```bash
# Linux/macOS
base64 -d Review/test_image.b64.txt > /tmp/test_image.jpg

# Windows PowerShell
[IO.File]::WriteAllBytes("$env:TEMP\test_image.jpg",
  [Convert]::FromBase64String((Get-Content Review/test_image.b64.txt -Raw)))
```
纯 Base64，无 data URI 前缀。

## 证据约定
- CSV 为自动试玩原始日志，`note` 列可能出现 GBK 乱码的结局名；以 `action_type=ending` 行和 `docs/` 记录为准。
- 截图均来自 Unity Play Mode 实机，不使用概念图。
- 音频仍未人工试听，材料只记录电平与路由。
