# Unity 精简回归 / Shared compact regression

本地与 GitHub Actions 共用 `compact-edit.filter.txt` 和 `compact-play.filter.txt`。P16 在两个模式各追加一个 Phase16 namespace selector，完整保留旧范围和断言。当前 discovery 基线为 EditMode **5 个 selectors、1,623 项**（旧 1,582 + P16 41），PlayMode **101 个 selectors、232 项**（旧 180 + P16 52）。原完整 XML 的 Play compact 子集为 231 项；2026-12-06 Main 非空日报补测新增 1 项，实际 P16 discovery 为 52，旧 51 个 fullname 无删除，故 EXPECTED 同步加 1；未重新执行完整 compact，不能把库存核对写成一次新的 compact PASS。原 D2 的 `SKIP / NOT_PROVEN` 继续保留。[P16 验证报告](../../Docs/Phase16_Validation_Report.md) · [新增 case inventory](../../outputs/phase16/main-populated-report-20261206/inventory.json)

P15 的旧范围覆盖营业周期、路线协调、相关导航、真实经营布局，以及最后加入的 7 项 Paid Native 候选换侧与原期限测试。[P15 验证报告](../../Docs/Phase15_Validation_Report.md)

CI 仍只通过 `workflow_dispatch` 手动触发，Unity登录仍须勾选 `allow_unity_login`。`test_scope` 默认 `compact`；`full` 保留为主动完整回归。两者成功均可满足 `Unity CI`，diagnosis scopes不满足。Unity版本仍6000.5.5f1；一次activation后顺序跑两模式，禁止自动activation retry。150分钟是含冷导入的上限，不是预计耗时。

`p15-ci-four-failures` 只用于核查本次四项Linux布局故障及完整路线协调EditMode class，使用原case、原时限，不打开live observer。它不替代 `compact`，也不满足必需的 `Unity CI` check；诊断通过后仍跑正式精简CI。

Photo7 1x (`UserPhotoCounterSevenNormal`) 显式wall Timeout为360秒：Linux原180秒只推进约210game秒，仍有经营进展；Windows完成20人需约365game秒。原45game秒无进展失败、20真实离店和容量断言保持，其余case时限不变。

## 本地使用相同范围

从项目根目录运行，使用已配置好的 Unity CLI / Editor：

```powershell
$editFilter = python Tools/Testing/unity_regression.py filter --mode edit
$playFilter = python Tools/Testing/unity_regression.py filter --mode play
# 把上面对应filter传给现有安全回归runner的 -Filter；不要再维护另一份列表。
# Or pass --filter to the installed Unity CLI with the matching test mode.
```

GameCI `testMode: all` 使用两份列表的union；namespace明确区分EditMode/PlayMode，因此各平台只发现自身对应的相同范围。compact不附加诊断或到店时间重放参数。

本机完整 EditMode 和 PlayMode 使用启用 graphics 的 Unity Editor，顺序执行两个模式。完整 scope 需要全部用例，命令省略 `--filter`。现有的画面、截图、`RenderTexture` 和 EditorWindow 用例依赖图形设备，`-nographics` 会使这些用例失败。[P16 实际运行记录](../../Docs/Phase16_Validation_Report.md)

## 结果核查 / Result validation

```powershell
python -B -m unittest discover -s Tools/Testing -p test_unity_regression.py
python Tools/Testing/unity_regression.py verify --scope compact --results artifacts/unity
```

结果目录必须包含唯一的 `editmode-results.xml`、`playmode-results.xml`。缺报、0 PASS、FAIL、Inconclusive、重复fullname、selector漏跑、异范围case或discovery数量漂移都会失败。SKIP原样报告，不转换成PASS。2026-11-16修复前的本地记录为1459P和179P/1SKIP；每次源码修改须重新验证，既有D2指定状态未捕获的SKIP仍未覆盖。

若以后有意增加/删除测试，需要同步检查selector文件与 `unity_regression.py` 的 `EXPECTED` discovery基线，避免悄悄缩减范围。Windows本地通过不代表Linux云端已通过；CI结果必须单独记录对应commit。
