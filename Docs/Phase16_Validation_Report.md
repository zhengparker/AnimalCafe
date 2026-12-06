# Phase 16 — Economy & Daily Report Validation Report

2026-11-28 · Windows · Unity Editor `6000.5.5f1` · `codex/phase-16-economy`，工作树基线 `5dc069be53170f34dea2830b9253cacddbeb10c4`。

**当前（2026-12-06）：P16 开发与本轮桌面验收完成；Main 有数据日报和历史导航的 integration 验证缺口已补测 PASS。** Owner 于 2026-12-05 确认正常开店、Prepared 柜台退款及本人观感三项完成。本次 Main 专项及直接回归 3 PASS；新增用例后的全部 P16 PlayMode 52 PASS / 0 FAIL / 0 SKIP，最终 graphics-enabled batch 退出 0。此前整阶段 P16 92/92 PASS、完整 EditMode 4,373 PASS、PlayMode 1,703 PASS / 0 FAIL / 16 SKIP 及独立审查保持各自历史来源；本次新增测试不改生产逻辑。真实长周期、Player／设备、CI 和 merge 仍单列。[Owner 确认](Phase16_Agent_UI_MT_2026-11-29.md) · [Main 补测及截图](Phase16_Main_Report_Verification_2026-12-06.md)

本报告保留每次运行的实际 `PASS / FAIL / SKIP`。较早运行对应当时的工作树，最终运行另列。`.superpowers/sdd` 中的 XML、log 与审查收据是本机 P16 worktree 的忽略文件，需在该 worktree 中打开。手工测试、发布验收和自动化在各自的实际覆盖范围内记录。

[批准的 Design](superpowers/specs/2026-11-28-phase-16-economy-design.md) · [Testing Plan](superpowers/specs/2026-11-28-phase-16-economy-test-plan.md) · [Implementation Plan](superpowers/plans/2026-11-28-phase-16-economy.md) · [Owner 操作指南](Phase16_Beginner_Guide.md)

最终整分支审查结论为 `Spec Compliant / Code Quality Approved`，未关闭 Critical、Important、Minor 均为 0；FI01、M01、M02 已完成独立修复复审。[最终审查收据](../.superpowers/sdd/2026-11-28-phase-16-economy/final-review-verdict.md)

## 1. 本地自动化与执行范围

| 运行 | 实际结果 | 证据 |
| --- | --- | --- |
| 2026-12-06 Main 非空日报、正式日界与历史导航；两项直接回归 | 3 PASS / 0 FAIL / 0 SKIP，native Editor 实际退出 0；两个真实日结为 1 杯 / 10 Coins、2 杯 / 20 Coins，横竖屏导航与重开默认最近日均通过。测试时钟只跨过等待 | [专项报告及截图](Phase16_Main_Report_Verification_2026-12-06.md)、[原始 XML](../outputs/phase16/main-populated-report-20261206/main-report-native.xml) |
| 2026-12-06 新增 Main 用例后的 P16 PlayMode 定向回归，带 graphics batch | 52 PASS / 0 FAIL / 0 SKIP；CLI / Editor 均退出 0。旧 51 个 fullname 全部保留，新增 1 个 Main 跨日用例；不代表本轮重跑整项目 suite | [52 项 XML](../outputs/phase16/main-populated-report-20261206/p16-play-batch.xml)、[log](../outputs/phase16/main-populated-report-20261206/p16-play-batch.log) |
| 2026-12-06 普通 Editor P16 扩展运行 | 50 PASS / 2 FAIL / 0 SKIP，退出 2；旧 viewport fixture 的两项实际尺寸仍被固定 Game View 覆盖为 1080×1920。上行同源 batch 复测全通过；不改断言，原始失败保留 | [失败 XML](../outputs/phase16/main-populated-report-20261206/p16-play-regression.xml)、[原因与方法](Phase16_Main_Report_Verification_2026-12-06.md) |
| Task 6 完整 EditMode 首次运行，无筛选、`-nographics` | **FAIL**。4,371 项，4,313 PASS / 58 FAIL / 0 SKIP / 0 Inconclusive。P16 39 PASS，58 项失败均在共享 compact 候选范围之外 | [原始 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit.xml)、[Editor log](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit.log) |
| Task 6 启用 graphics 的定向预检 | 8 PASS / 0 FAIL / 0 SKIP。使用原失败类别的定向验证 | [预检 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-gpu-preflight.xml)、[预检后文件核对](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-gpu-preflight-parity.json) |
| Task 6 首次带 graphics 的完整 EditMode | `NOT_COMPLETED`。整分支预审发现需要修复的源码问题后，结束当时冻结版本的运行，未生成 NUnit XML。9 处测试副作用已逐项保全、恢复 | [部分 Editor log](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit-graphics.log)、[停止后恢复核对](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-after-stopped-edit-graphics-parity.json) |
| 整分支修复后带 graphics 的完整 EditMode，无筛选 | 4,373 PASS / 0 FAIL / 0 SKIP / 0 Inconclusive，Unity CLI / Editor 均退出 0。P16 41 PASS，与修复后 P16 定向用例的 fullname 集合相同 | [最终完整 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit-finalwave.xml)、[Editor log](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit-finalwave.log) |
| 整分支修复后带 graphics 的完整 PlayMode，无筛选 | 1,719 项，1,703 PASS / 0 FAIL / 16 SKIP / 0 Inconclusive，Unity CLI / Editor 均退出 0。P16 51 PASS，与修复后 P16 定向用例的 fullname 集合相同 | [最终完整 Play XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-play-finalwave.xml)、[Editor log](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-play-finalwave.log)、[16 项 SKIP 及原因](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-play-finalwave-nonpass.json) |
| 整分支修复后定向 EditMode | 72 PASS / 0 FAIL / 0 SKIP / 0 Inconclusive。其中 P16 41、原 P14 CafeLoopService 31，包括付款拒绝反例与 Scene 重复保存的逐字节回归 | [修复后 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-finalwave-edit-green.xml) |
| 整分支修复后定向 PlayMode | P16 51 PASS / 0 FAIL / 0 SKIP / 0 Inconclusive。其中 13 项已接线 Scene、8 项经营、13 项周期及生命周期、17 项 UI | [修复后 Play XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-finalwave-play-green.xml) |
| 整分支修复前 P16 命名空间定向 | Edit 39 PASS，含旧 installer 回归。Play 50 PASS，含 12 项已接线 Scene、8 项经营、13 项周期及生命周期、17 项 UI。两次独立运行均 0 FAIL / 0 SKIP / 0 Inconclusive | [定向 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-final-focused-edit.xml)、[定向 Play XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-fix1-final-play.xml) |
| Task 6 验证窗审查修复 | 已接线 Scene 12 PASS / 0 FAIL / 0 SKIP / 0 Inconclusive | [已接线 Scene XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-fix1-green.xml) |
| Task 6 早先 P16 及 P5/P8/P15 定向回归 | Edit 38 PASS、Play 82 PASS，均 0 FAIL / 0 SKIP / 0 Inconclusive。Play 含当时的 P16 46、P5 指针 4、P8 滚轮 29、P15 Main 3 | [早先定向 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-focused-edit.xml)、[早先定向 Play XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-focused-play.xml) |
| Task 6 P16 定向与直接回归 | builder 3 PASS，wheel 与直接回归 4 PASS，已接线 Scene 8 PASS。各批均 0 FAIL / 0 SKIP | [builder XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-green-builder.xml)、[wheel XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-green-wheel.xml)、[已接线 Scene XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-green-installed.xml) |
| Task 6 最终原生 Game View 画面 | 2 PASS / 0 FAIL / 0 SKIP / 0 Inconclusive。Main、Validation 两 Scene 各核对 960×540 和 540×960 | [截图运行 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-final.xml) |
| Python `verify --scope full` | 两份原始 XML 的逐字节副本核对通过，退出 0，保留 16 项 SKIP | [命令、SHA、退出码、输出](../.superpowers/sdd/2026-11-28-phase-16-economy/final-verifier-receipts/summary.json) |
| 共享 compact 严格验证，来源为最终完整 XML | `verify --scope compact` 针对提取的 XML 退出 0。Edit 1,623 PASS，Play 230 PASS / 0 FAIL / 1 SKIP。覆盖 5 个 Edit selectors 和 101 个 Play selectors，compact fullname 均唯一 | [共享配置及验证方法](../Tools/Testing/README.md)、[命令及逐 selector 核对](../.superpowers/sdd/2026-11-28-phase-16-economy/final-verifier-receipts/summary.json) |
| 本地单独运行 compact、P16 云端 CI | `NOT_RUN` | 完整运行和来源筛选统计见上两模式 XML |

Task 6 首轮 source review 发现验证窗口的两个 Important 项。修复后，真实退款仍计入当前 session 的付款历史，第二位顾客不能被选作首单。独立 Editor tick 核对原 owner、Scene 实例及等待期限，失效时记 `NOT_PROVEN` 并释放仍存活的工具控制，保留玩家较新的显式 Pause。两项的定向运行与复审已通过，最终完整 suite 与整阶段审查均已通过，Owner 手工验收单列。[审查与跟进记录](../.superpowers/sdd/2026-11-28-phase-16-economy/progress.md)

整分支预审另发现付款边界 FI01。当注入的账本已封存该 epoch，或下一笔订单的完整 key 已存在，旧预检仍可能先在 P9 创建订单，随后账本拒绝付款。重复推进可能遗留多张未入账订单。修复后的定向 Edit 与 Play 见上表。同轮两项 Minor 已修复，Builder 重复安装直接比较两次保存的 Scene 字节，提前释放时的提示可引导用户通过真实 P14 菜单恢复仍受阻的原单。三项的源码复审已通过。早先完整 Edit 失败对应修复前版本。[整分支修复范围](../.superpowers/sdd/2026-11-28-phase-16-economy/final-fix1-brief.md)、[实际修复与用例](../.superpowers/sdd/2026-11-28-phase-16-economy/final-fix1-report.md)

完整 Edit 首轮误用了与旧图形用例不兼容的 `-nographics`。58 项失败分布为 P6 目录 4、P6 生成器 30、P8 footprint 渲染 10、P8R 字形 4、P9／P10 Editor 调试窗 10。XML 包含图形设备与 `RenderTexture.Create` 错误、字形用例要求启用 graphics，以及依赖截图或亮度的断言。保留该次原始失败，执行了启用 graphics 的定向预检，再开始完整复跑。41 处旧测试引起的文件变化已逐项保全与恢复，3,421 份基线文件的恢复核对为空差异。[完整 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit.xml)、[41 处测试副作用](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit-known.json)、[恢复核对](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-after-full-edit-parity.json)

按原 4 个 selector 加 P16 namespace，首轮完整 XML 的 compact Edit 子集为 1,621 PASS（旧范围 1,582、当时 P16 39）；修复后实际完整 XML 的子集为 1,623 PASS（旧范围 1,582、最终 P16 41）。最终 compact Play 子集有 231 项（旧范围 180、P16 51），唯一跳过的 `D2PreparedDeliveryRefreshesAtRealPrePumpMetadataCheckpoint` 缺少真实提交前主快照变化，仍为 `NOT_PROVEN`。完整 Play 的其他 15 项 SKIP 继续按原 XML 原因保留。PlayMode 的 NUnit 根状态是 `Skipped:Ignored`，实际仍有 1,703 项通过，逐项结果见 XML。[首轮 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit.xml)、[最终 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit-finalwave.xml)、[最终 Play XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-play-finalwave.xml)

独立检查完整 Edit 的 fullname 唯一性结果为 **重复**。首轮 4,371 条原始条目有 4,369 个不同 fullname，修复后 4,373 条有 4,371 个。旧 P10 CapacityReservation 的 E013 三种不同数组输入用了相同 NUnit 显示 fullname，最终 XML 的独立 ID `5454`、`5455`、`5456` 均通过。它们都在 compact 范围外，各条 XML 的真实执行数继续保留。[P10 参数化用例](../Assets/Tests/EditMode/Phase10/CapacityReservationTests.cs)、[最终 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit-finalwave.xml)

整分支修复后的完整 EditMode 归因并保存 37 处测试副作用，PlayMode 归因并保存 125 处（124 个新生成的输出和 1 个重序列化的旧材质）。每个模式恢复后，3,421 个冻结输入均核对为空差异，MainCafe 和 P16 验证 Scene 与评审基线 SHA 一致。[执行及文件保全](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-evidence.md)、[Edit 恢复核对](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-after-full-edit-finalwave-parity.json)、[Play 恢复核对](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-after-full-play-finalwave-parity.json)

已接线 Scene 用例覆盖 Main 未准备时拒绝接待、合法布局的真实收银 +10，以及验证窗口对 Working、Prepared、Ready、已取杯未离店和送杯 Blocked 的实际观察。Game View 截图使用受控测试时钟，经过正式排空后归档空店 Day 1，显示 `卖出 0 杯`、`收益 0 Coins`。四张图片供确认实际界面位置，Owner 观感按自己运行的结果填写。[Task 6 工程收据](../.superpowers/sdd/2026-11-28-phase-16-economy/task-6-report.md)、[Main 横屏](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-final/MainCafe-960x540.png)、[Main 竖屏](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-final/MainCafe-540x960.png)、[Validation 横屏](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-final/Phase16Economy-960x540.png)、[Validation 竖屏](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-final/Phase16Economy-540x960.png)

### 以往通过的分步运行

下表中通过的运行均为 0 FAIL / 0 SKIP / 0 Inconclusive，批次包含重叠用例，数量各自有效。

| 阶段 | 实际通过数与范围 | NUnit / 说明 |
| --- | --- | --- |
| 重启后的 P14/P15 定向基线 | Edit 73 / Play 92。由旧 P14/P15 selectors 选中，工作树已有可编译的 P16 初始声明 | [Edit](../.superpowers/sdd/2026-11-28-phase-16-economy/baseline/edit-after-reboot.xml)、[Play](../.superpowers/sdd/2026-11-28-phase-16-economy/baseline/play-after-reboot.xml) |
| Task 1 账本与日界 | Edit 20 P16、63 原 P14/P15 | [P16](../.superpowers/sdd/2026-11-28-phase-16-economy/task1-green.xml)、[定向回归](../.superpowers/sdd/2026-11-28-phase-16-economy/task1-regression.xml) |
| Task 2 真实业务提交顺序 | Edit 61，包含 10 个业务边界、20 个 P16 账本用例、31 个原 P14 CafeLoop 用例 | [Edit](../.superpowers/sdd/2026-11-28-phase-16-economy/task2-green.xml)、[Task 2 收据](../.superpowers/sdd/2026-11-28-phase-16-economy/task-2-report.md) |
| Task 3 装修退款、旧回调、持杯保留 | Edit 66、P16 Play 8、P14 Play 25 | [Edit](../.superpowers/sdd/2026-11-28-phase-16-economy/task3-green-edit.xml)、[P16 Play](../.superpowers/sdd/2026-11-28-phase-16-economy/task3-green-play.xml)、[P14 Play](../.superpowers/sdd/2026-11-28-phase-16-economy/task3-regression-play.xml) |
| Task 4 实际 P15 周期、归档与 owner 生命周期 | P16 Play 19，定向 Edit 98 / P14、P15 Play 79。审查修复后定向 Play 28 | [P16 Play](../.superpowers/sdd/2026-11-28-phase-16-economy/task4-green3-play.xml)、[Edit](../.superpowers/sdd/2026-11-28-phase-16-economy/task4-regression-edit.xml)、[原 Play 回归](../.superpowers/sdd/2026-11-28-phase-16-economy/task4-regression-play.xml)、[修复后 Play](../.superpowers/sdd/2026-11-28-phase-16-economy/task4-fix1-green2-play.xml) |
| Task 5 日报、双尺寸、键鼠输入与订阅 | Play 14。审查修复后 Play 25，含 P16 UI 15、P16 生命周期 6、P5 指针 4 | [最初定向](../.superpowers/sdd/2026-11-28-phase-16-economy/task5-final-play.xml)、[修复后定向](../.superpowers/sdd/2026-11-28-phase-16-economy/task5-fix1-final-play.xml)、[Task 5 收据](../.superpowers/sdd/2026-11-28-phase-16-economy/task-5-report.md) |

### 2026-11-28 历史失败与诊断

| 阶段 | 实际失败记录及上下文 |
| --- | --- |
| 重启前基线 | 沙箱授权环境未启动 NUnit；首次 native 尝试停在 package 解包，后续尝试遇到系统 commit 内存不足。均无有效 NUnit XML。重启后的两份定向基线见上表。[解包 log](../.superpowers/sdd/2026-11-28-phase-16-economy/baseline/edit-native.log)、[内存 log](../.superpowers/sdd/2026-11-28-phase-16-economy/baseline/edit-cache.log)、[低内存尝试 log](../.superpowers/sdd/2026-11-28-phase-16-economy/baseline/edit-lowmemory.log) |
| Task 1–2 RED | 两批 Edit 分别 0 PASS / 20 FAIL、0 PASS / 10 FAIL，覆盖未实现或旧提交顺序。[Task 1](../.superpowers/sdd/2026-11-28-phase-16-economy/task1-red.xml)、[Task 2](../.superpowers/sdd/2026-11-28-phase-16-economy/task2-red.xml) |
| Task 3 RED | 第一批 Edit 9 PASS / 5 FAIL 与 Play 2 PASS / 6 FAIL。修正场景测试准备后取得行为 Edit 9 PASS / 6 FAIL、Play 4 PASS / 4 FAIL。每批原始 XML 与 fixture 差异见 [Task 3 收据](../.superpowers/sdd/2026-11-28-phase-16-economy/task-3-report.md)。 |
| Task 4 RED 与首次尝试 | 行为 RED 0 PASS / 7 FAIL。首轮修复验证 2 PASS / 13 FAIL，13 项失败来自上一场景已销毁对象的 fixture 诊断求值。审查修复 RED 0 PASS / 3 FAIL，首轮修复验证 27 PASS / 1 FAIL，使用中的容量与包含已释放历史的列表数量有差异。[Task 4 收据及各轮 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task-4-report.md) |
| Task 5 RED 与 UI 诊断 | 首轮 RED 0 PASS / 9 FAIL。临时 Canvas 指针测试在首轮尝试 8 PASS / 1 FAIL，单独诊断 1 PASS / 1 FAIL，修正 Overlay 后命中同一实际指针入口。随后目标归属 RED 9 PASS / 1 FAIL。审查修复 RED、边界焦点修复中间失败与真实 Scene 卸载 RED 均保留原 XML。[Task 5 收据及各轮 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task-5-report.md) |
| Task 6 RED | builder 0 PASS / 3 FAIL，真实 wheel 0 PASS / 2 FAIL，实际 Scene 中仅有窗口声明时 3 PASS / 5 FAIL。观察测试无图形设备的尝试为 0 PASS / 2 FAIL，另一轮局部变量重名使编译退出、未产 XML。随后真实行为 RED 为 0 PASS / 2 FAIL，失败点为未到达目标暂停和原生送杯 Blocked。[builder](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-builder.xml)、[wheel](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-wheel.xml)、[窗口声明时](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-controls-installed.xml)、[无图形设备尝试](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-observation.xml)、[编译 log](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-observation-behavior.log)、[行为 RED](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-observation-real.xml) |
| Task 6 初次截图 | 首轮 Game View XML 为 2 PASS / 0 FAIL / 0 SKIP，但画面记录了场景未完成渲染的青色底板，Validation 横屏日报和状态卡底部重叠。最终取图等待场景渲染，并验证两张卡片分离。[初次 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-capture.xml)、[初次 Validation 横屏](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-captures/Phase16Economy-960x540.png) |
| Task 6 重新安装 RED | 在临时 Main 副本中，真实旧 installer 会停用部分同一 HUD 的按钮；首次重复安装后 P16 入口和三项日报控件仍停用，0 PASS / 1 FAIL。恢复自己四个控件后，该用例在 39 项 Edit 定向回归中通过。[RED XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-red-reinstall-legacy.xml)、[定向回归 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-final-focused-edit.xml) |
| Task 6 验证窗审查 RED | 第一批 0 PASS / 4 FAIL，真实行为失败有退款后错误 arm、停用 owner 未释放及换 Scene 后未恢复仍存活的 Flow。相同路径重载的首轮失败是共享 `InputActionAsset` 的 fixture 提前释放，修正 fixture 后该用例行为 RED 为 0 PASS / 1 FAIL，窗口仍留在等待 Prepared。[首次 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-fix1-red.xml)、[重载行为 RED](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-fix1-red-reload.xml) |
| 整分支付款边界与恢复提示 RED | 两个账本与 Loop 分歧的 Edit 反例为 0 PASS / 2 FAIL，在旧源码实际抛出付款提交异常。先释放工具时，旧状态仅显示 1x，真实 Barista 仍为 Blocked，Play 反例为 0 PASS / 1 FAIL。[付款 RED](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-finalwave-fi01-red.xml)、[恢复提示 RED](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-finalwave-m02-red.xml) |

## 2. Owner 手工验收

Owner 已授权 Codex 通过 Computer Use 执行桌面检查；2026-12-05 明确回复“1/2/3 都没问题可以记录成完成了”，确认剩余三项补测完成。结果与范围见 [Agent UI MT 及 Owner 补测](Phase16_Agent_UI_MT_2026-11-29.md)。本次只更新记录，没有重跑 suite 或重新操作 Unity；没有新增 Owner 截图或逐笔读数。下表区分 Agent 执行与 Owner 确认，不声称 Owner 本人重做了整套九项。

| 项目 | 当前结果 | 完成依据与保留范围 |
| --- | --- | --- |
| MT01 正常经营 | Agent PASS | 2026-11-29 正常付款及单笔领取、离店证据 |
| MT02 制作中、Prepared、Ready 三次装修 | Agent PASS + Owner PASS | Agent Working / Ready 柜台修改、Prepared 地板修改通过；2026-12-05 Owner 确认 Prepared 柜台原步骤完成 |
| MT03 已领取后装修 | Agent PASS | 同一顾客持杯离店、收入保留、日报只卖出一次；Owner 已确认本人观感无问题 |
| MT04 查看装修和 Cancel Preview | Agent PASS | 两条路径保留原单，最终仅 1 杯 / 10 Coins |
| MT05 日报归档 | Agent PASS | 验证 Scene 真实 Rest 后手动打开，经营数字与单笔记录一致；Owner 可读性确认完成 |
| MT06 跨日与历史 | Agent PASS | 验证 Scene 自动跨日、余额保留、实际历史翻页及重开默认最近归档 |
| MT07 Pause、2x | Agent PASS + Owner 观感 PASS | 原桌面速度保留及现实秒倒计时证据保留；2026-12-05 Owner 确认操作体验 |
| MT08 Main 与窗口 | 本轮桌面验收完成；Main 有数据日报 integration PASS | 原双尺寸输入检查及 Owner 正常开店／观感确认保留；2026-12-06 在真实 Main 的正式时长配置下，测试时钟跨等待、真实订单和排空归档后验证两日数据与双尺寸历史导航，见专项报告 |
| MT09 真实受阻恢复 | Agent PASS | 真实 Blocked 经 Closing 等待、恢复同一单后只卖出一次，余额 10 |

Owner 本人观感和可读性于 2026-12-05 确认 `PASS / 完成`；Main 有数据日报与日期导航于 2026-12-06 通过 integration 补测，关闭该项验证缺口。真实等待 8 小时营业加排空后的 2 小时休息、Player／Android／iOS、挂起恢复、P16 云端 CI、PR 合并及 merged-main 检查仍 `NOT_RUN`。跨重启 Save 与 Offline 经营属于后续阶段。P15 `D2PreparedDeliveryRefreshesAtRealPrePumpMetadataCheckpoint` 的既有证据仍为 `SKIP / NOT_PROVEN`。[P15 收尾记录](Phase15_Validation_Report.md#2026-11-24-p15工程收尾与p16交接当前)

## 3. 技术决定与判断错误的代价

以下依照执行记录顺序整理，使用对外可核查的接点和实际用例。[本地执行记录](../.superpowers/sdd/2026-11-28-phase-16-economy/progress.md)

| 决定 | 源码或测试证据与代价 |
| --- | --- |
| 使用 PowerShell 生成与检查任务材料；以任务开始快照做审查，HEAD 保持基线 | 实施按 Owner 选定的 subagent 路线推进，各 Task 先定向和直接回归，完整 suite 集中在收尾。保留 D2、真实时长、设备和 Owner 边界。若混用基线或遮掉失败，会误判回归所对应的源码。测试 selector、原断言与原有时限都是证据的一部分。[执行记录](../.superpowers/sdd/2026-11-28-phase-16-economy/progress.md) |
| E16 使用不可变运行期配置，退款读取每单原付金额 | 实际旧单按 10 退款，新初始化 Cafe 按编辑后的开发配置收费。若用当前价格算旧单退款，会多退或少退。[配置](../Assets/Scripts/Economy/EconomyContracts.cs)、[生命周期用例](../Assets/Tests/PlayMode/EditorSceneLoading/Phase16/EconomyLifecycleTests.cs) |
| Task 1 只读预检查、精确事件幂等和 Rest 当前值 | `Check*` 成功不改变账目，已领取单的 `CheckCollection` 拒绝；精确重放 `RecordPayment` / `RecordCollection` 幂等，冲突数据拒绝。`Snapshot` 保留本日四项数据直至下一次 `BeginDay`。若预检就记账或错误接纳旧回调，余额和卖出数会重复变化。[经济服务](../Assets/Scripts/Economy/EconomyService.cs)、[账本用例](../Assets/Tests/EditMode/Phase16/EconomyServiceTests.cs) |
| 空清场可提高 epoch，合法空店重配保护运行账本 | 重建 CafeLoopService 且 epoch 从头开始时换 `SessionId`；同一运行期配置、停用恢复和装修保留同一本账。若旧完整订单 key 在新服务可复用，迟到回调会污染新单，已有历史也可能随重配丢失。[CafeLoopController](../Assets/Scripts/CafeLoop/CafeLoopController.cs)、[生命周期用例](../Assets/Tests/PlayMode/EditorSceneLoading/Phase16/EconomyLifecycleTests.cs) |
| Task 2 先提交正式收款与领取事实，Task 3 接入装修退款及最小 opt-in | `CafeLoopService` 先把正式交易与订单状态提交，再调用可能重入的 Scene port。Task 3 给原 Controller 接入默认关闭的唯一 `Economy`，Task 4 在相同接点补实际 P15 日绑定。若顺序相反，重入装修可能漏退新款或退掉已领取订单；引入平行测试路线会漏掉真实入口问题。[CafeLoopService](../Assets/Scripts/CafeLoop/CafeLoopService.cs)、[业务提交用例](../Assets/Tests/EditMode/Phase16/EconomyBusinessCommitTests.cs)、[真实场景用例](../Assets/Tests/PlayMode/EditorSceneLoading/Phase16/EconomyIntegrationTests.cs) |
| 日报默认选最近归档日，玩家决定何时打开 | `DailyReportView` 负责显示与历史导航。自动弹出会打断输入，查阅时改变业务或 Pause 会造成额外状态变化。[日报视图](../Assets/Scripts/Economy/DailyReportView.cs)、[UI 用例](../Assets/Tests/PlayMode/EditorSceneLoading/Phase16/EconomyUiSceneTests.cs) |
| Task 4 同步成功作为接待条件，通知读取当前已提交 owner | `bool SyncEconomyDay` 将绑定和归档结果用于接待门禁；`Action EconomyChanged` 由订阅方读取当前 `Economy`。若门禁放行无效 Day，付款可能记错日。若载荷在重入后过期，视图可能显示旧余额或错误日期。[CafeLoopController](../Assets/Scripts/CafeLoop/CafeLoopController.cs)、[BusinessDayController](../Assets/Scripts/BusinessDay/BusinessDayController.cs)、[生命周期用例](../Assets/Tests/PlayMode/EditorSceneLoading/Phase16/EconomyLifecycleTests.cs) |
| Task 5/6 共用真实 Graphic hit，补两处 raw wheel 入口 | `OwnsPanelTarget` 仅对可见日报自身及子项返回 true。P5 的 origin ownership 继续处理按下、拖动、松手；两个现有 raw wheel 入口各检查实际日报命中。若漏掉入口会在读报告时缩放镜头；过滤所有 UI 会破坏既有信息清单的滚轮行为。[MouseCameraInput](../Assets/Scripts/Input/MouseCameraInput.cs)、[DecorationModeController](../Assets/Scripts/Decoration/DecorationModeController.cs)、[wheel XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-green-wheel.xml) |
| Task 5 修复时用同一个通知发布 owner 最终不可用 | 视图与两个仅关心付款／退款的测试监听器都读取当前 owner 的 `Economy`，`null` 代表退役。持有旧账本的引用保留已提交结果。若视图漏掉终止通知，跨 Scene 存活的 HUD 会显示旧余额。将终止通知当成付款会产生错误计数；活跃交易的原断言保留。[CafeLoopController](../Assets/Scripts/CafeLoop/CafeLoopController.cs)、[修复后 NUnit](../.superpowers/sdd/2026-11-28-phase-16-economy/task5-fix1-final-play.xml) |
| Task 6 限定重新安装可恢复的 HUD 控件 | 旧 installer 会停用共享 HUD 后代；P16 installer 明确恢复自己的入口、关闭和两个日期按钮，验证旧开发按钮仍隐藏。少恢复会让日报入口消失，恢复范围过宽会把调试控件带进玩家 HUD。[Scene installer](../Assets/Editor/Phase16/Phase16EconomySceneSetup.cs)、[实际旧 installer 回归](../Assets/Tests/EditMode/Phase16/Phase16SceneBuilderTests.cs) |
| Task 6 完整测试前冻结实际输入和本地证据 | 整分支修复后新基线保全 3,421 份资源、源码、工程生成文件和旧指定证据，发现差异先保全变化版本，按已证实的测试副作用逐项归因后才恢复。旧 builder 可能临时改写已保存 Scene，若带进 PlayMode 会验证错误资产；若批量覆盖，用户改动或真实失败证据可能丢失。未知差异保留给人工核对。[最新完整测试前 manifest](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-baseline-finalwave/manifest.json)、[早先基线](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-baseline-final/manifest.json) |
| 完整 suite 使用启用 graphics 的 Editor | 完整 Edit 首轮实际有 58 项涉及 graphics 的失败。启用 graphics 的定向预检覆盖同一类用例并通过。若复用错误参数，会把环境问题写成业务回归，降低断言也会丢掉实际画面验证。[首轮 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-full-edit.xml)、[预检 XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-gpu-preflight.xml) |
| 在完整回归期间先审查冻结的源码快照 | 整分支同一 reviewer 先看冻结的源码，最终 verdict 使用修复后源码、实际结果、文件核对与文档。预审发现需修复项时提前停止旧源码的长测试。若把不同源码快照的结果合用，会把旧结果当成新修复的证明。[预审范围](../.superpowers/sdd/2026-11-28-phase-16-economy/final-source-review-stage.md)、[执行记录](../.superpowers/sdd/2026-11-28-phase-16-economy/progress.md) |
| P9 建单前检查 Loop 与账本的付款边界 | `CheckLoopPayment` 在原日界与金额预检之外核对当前 session 的 epoch、付款次数。退休 epoch 或账本已预用该订单时，业务在调用 P9 `Create` 之前拒绝。若等账务提交失败才拒绝，现场可遗留订单并反复重试。修补限于内部 P16 预检和 ledger 证据，使用现有 P9 接口。[EconomyService](../Assets/Scripts/Economy/EconomyService.cs)、[CafeLoopService](../Assets/Scripts/CafeLoop/CafeLoopService.cs)、[修复后 Edit XML](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-finalwave-edit-green.xml) |
