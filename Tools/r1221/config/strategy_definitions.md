# R12.2.1 策略定义（冻结）

- 六种对照策略：`balanced`、`district`、`grid_infill`、`themed_districts`、`civic_beautify`、`max_coverage`。
  - `balanced`、`district` 使用 `Tools/r120/r120lib/policies.py::TownStrategy`。
  - 其余四种逐字复制自 `docs/r122/r122_experiment.py`，决策规则、建筑优先级、选址规则和停止条件不变。
- 三个探测策略共用 `balanced` 经济核心（生产满足 `supply < need*1.15`、商业满足 `cap < demand*1.10` 后优先公共/装饰，随后住宅）。参数见 `probes.json`。
  - `civic_probe`：只启用公共设施；不主动追求装饰。
  - `decor_probe`：只启用装饰；不主动追求公共设施。
  - `civic_decor_probe`：同时启用公共设施和装饰。
- 公共设施优先级：`well → clinic → market → clock_tower → lookout`，每类上限 `well=2`，其余各 1；解锁且资金 ≥ 造价×1.2 时建设；优先 `near` 对应街区（well→生产、clinic→住宅、market→商业、clock→住宅、lookout→商业），无合适槽位时退回 `compact`。
  - `well` 光环：farm/orchard 产出 +25%；`clinic`：住宅生活消耗 −25%；`market`：住宅需求 +25%；`clock_tower`：住宅收入/生产 +15%；`lookout`：商店距离 +6。
- 装饰目标：`min(30, int((住宅数+商业数)*0.35)+2)`，第 2 日起、住宅至少 2 栋、资金 ≥300；按 `flowerbed → lamp → bench → big_tree` 顺序，在未达每类上限（各 8）且可负担的类型中选择当前数量/上限最低者，平手按造价、ID；优先 `near` 对应受益建筑（flowerbed/lamp→商业、bench/big_tree→住宅），无合适槽位时退回 `compact`。
- 停止条件：无经济、公共/装饰或住宅可执行动作时返回 `False`；可负担列表为空则停止。
- 所有槽位/策略参数在任何 smoke 或实验运行前冻结；`probes.json` 与 `arms.json` 的 SHA-256 写入 `docs/r1221/raw/strategy_freeze.json`。
