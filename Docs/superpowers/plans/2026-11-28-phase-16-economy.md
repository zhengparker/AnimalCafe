# Phase 16 Economy & Daily Report Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:subagent-driven-development` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. 按 Owner 最新明确选择使用 subagent，单一 implementer 逐 Task 执行并做窄范围独立 review；Phase 末集中正式验收。
> 状态：Engineering Complete / Desktop MT and Owner Follow-up Complete（2026-12-06）。Owner 已确认 Main 正常开店、Prepared 柜台退款、本人观感三项完成；Main 非空日报和历史导航 integration 缺口已补测 PASS（真实订单及 drain，测试时钟跨等待）。记录见 Validation Report，真实长周期及设备项目仍单列。Owner 指示“好的开始开发吧，用subagent”，批准本 Design / Testing Plan / Implementation Plan 的开发及测试。无需重复请求 plan 内 Task 批准；不扩大 commit / push / merge / CI / 正式 Phase closeout 权限。

**Goal:** 当前Coffee真实付款入账、装修未取餐全额退款，自动归档仅显示卖出量与收益的历史日报。

**Architecture:** 一个纯C# `EconomyService`拥有运行期账目，挂接原 `CafeLoopService` 的无外部回调提交点。`CafeLoopController`持有其生命周期，P15唯一driver在通知外部前同步日边界；UGUI只读，不另建Update、通用transaction框架或Save。

**Tech Stack:** Unity `6000.5.5f1`、C#、现有P5 UGUI / theme / navigation、Unity Test Framework / NUnit；不新增package、asmdef或Python virtual environment。

**Spec:** [Design](../specs/2026-11-28-phase-16-economy-design.md)；[Testing Plan，含MT](../specs/2026-11-28-phase-16-economy-test-plan.md)；[Phase Process](../../AnimalCafe_Phase_Development_Process.md)。

## Global Constraints

- 初始0 Coins；Coffee固定10 Coins；付款立即入账，卖出量在真实领取成功提交时增加。
- 装修清场对未领取已付款订单全额退款，已领取不退；查看或Cancel Preview不退款。
- Closing交易仍归当前Day；真实drain进入Rest时归档；跨日保留余额与历史。
- 日报只显示卖出量、收益=收款-退款；简单Day导航，不阻塞经营、不改变Pause或2x。
- 保留P15正式28800/7200秒、原P14清场与真实离店/员工返岗/容量合同；旧Scene默认不启用Economy。
- Coins/金额/数量用checked long；完整CafeOrderKey去重；经济提交区间不能调用外部event、port或UI。
- P16只处理运行期，不承诺退出Play后的Save / Offline；不增加成本、小费、工资、租金、升级购买或玩家定价。
- 在 `E:/Unity/Project/AnimalCafe/.worktrees/phase-16-economy`，branch `codex/phase-16-economy` 工作；不改主checkout的用户文件。
- 不自动commit/push/merge/删除branch与worktree；CI保留手动workflow_dispatch。完成一个Task后按批准plan继续，不重复Phase审批。

## Review Focus

1. 原Create/Complete拒绝或算术溢出时，不产生半个订单/经济提交（Task1–2，E08–09）。
2. 真实领取与同步装修同帧重入，已经取走的杯不得退款（Task2–3，E11–12）。
3. 旧epoch与layout version回调、空店Configure和disable-enable不能重置钱或处理新订单（Task3–4，E06–07/17/19）。
4. Closing已付款与真实返岗/离店尚未完成时不提前归档（Task4，E13–14/18、P05）。
5. 历史增长时不能让每帧Snapshot/UI扫描全部交易，UI订阅与输入不能改变经营状态（Task4–5，E15/20、P06/09–10）。

## 文件结构与责任

以下为已批准的文件结构与责任，Tasks1–6已交付并通过本地工程验证与独立审查；Owner MT与发布验收边界单列。

```text
Assets/Scripts/Economy/
  EconomyContracts.cs          settings、结果、只读payment/日报/snapshot
  EconomyService.cs            唯一账目owner、收款/领取/批次退款/归档
  EconomyStatusView.cs         余额和日报入口；只读事件订阅
  DailyReportView.cs           两个指标、Day前后选择与关闭
Assets/Editor/Phase16/
  Phase16EconomySceneSetup.cs   幂等validation/Main安装，不重建已有家具
  Phase16AcceptanceRecorder.cs validation-only真实阶段提示/hold/短周期验证控制
Assets/Tests/EditMode/Phase16/
  EconomyServiceTests.cs       domain与边界
  EconomyBusinessCommitTests.cs P14真实提交拒绝/重入接点
  EconomyDayBoundaryTests.cs   日归属、归档与history
  Phase16SceneBuilderTests.cs  builder幂等、默认值与资产保护
Assets/Tests/PlayMode/EditorSceneLoading/Phase16/
  EconomyTestSupport.cs        复用现有真实Scene setup与cleanup
  EconomyIntegrationTests.cs   正常服务与退款/恢复
  EconomyLifecycleTests.cs     跨日、重复初始化与旧回调
  EconomyUiSceneTests.cs       最简显示、只读、输入与窗口
Assets/Scenes/Validation/Phase16Economy.unity
Docs/Phase16_Beginner_Guide.md
Docs/Phase16_Validation_Report.md
```

修改：`Assets/Scripts/CafeLoop/CafeLoopService.cs`、`CafeLoopController.cs`、`Assets/Scripts/BusinessDay/BusinessDayController.cs`、`Assets/Scenes/MainCafe.unity`（仅Task6经Editor安装）。必要living docs为`Docs/AnimalCafe_Project_Design.md`及`Docs/AnimalCafe_Development_Roadmap.md`；Task1记录批准状态，Task6记录实际完成与边界，不修改历史证据。

新增测试纳入shared compact时修改`Tools/Testing/compact-edit.filter.txt`、`compact-play.filter.txt`、`unity_regression.py`的实际discovery基线及`Tools/Testing/README.md`。不改变`.github/workflows/unity-tests.yml`触发规则。所有Unity assets配套.meta正常生成，不手工编辑YAML。

## 共用接口（技术提案）

命名空间 `AnimalCafe.Economy`。`EconomySettings(long initialCoins = 0, long coffeePrice = 10)`：initial>=0、price>0。

`EconomyService(EconomySettings settings)` 提供：

- `EconomyResult BeginDay(long dayNumber)`；`EconomyResult CloseDay(long dayNumber)`：只允许单调推进和同值幂等，Close必须由真实P15 drain驱动。
- `EconomyResult CheckPayment(long dayNumber)`：只读检查有效Day及金额/计数边界，不预留或修改数据。原Cafe Loop在P9 Create前另用internal `CheckLoopPayment(string sessionId, long epoch, int ownedPaymentCount, long dayNumber)`核对活动epoch及已付款数量与原`paid.Count`一致，再执行相同金额检查；拒绝不产生P9订单。活动epoch付款计数只在新款成功后增加，领取不减，成功装修退役后归零，精确重放不变；保持O(1)，不增加UI字段或改P9。
- `EconomyResult RecordPayment(CafeOrderKey key, long dayNumber, string productId)`：目前productId只能coffee；记录原价，重复同事实无变化。
- `EconomyResult CheckCollection(CafeOrderKey key)`；`EconomyResult RecordCollection(CafeOrderKey key)`。
- `EconomyResult RefundUncollected(string sessionId, long epoch, long layoutVersion)`：验证全部后提交批次，无外部回调。
- `EconomySnapshot Snapshot`：余额、当前Day及当前两项累计；`IReadOnlyList<DailyReportSnapshot> Reports`按Day只读；`bool TryGetReport(long dayNumber, out DailyReportSnapshot report)`。
- `bool HasHistory`用于保护空店重配；内部诊断payment records不作为每帧UI snapshot内容。

`EconomyResult`暴露`Succeeded`、`Changed`、`Reason`。重复同操作为Succeeded/Changed=false；冲突、边界或缺绑定为失败且原状态不变。`DailyReportSnapshot`仅`DayNumber`、`SoldCount`、`NetRevenue`；UI不展示内部交易字段。

`CafeLoopService(string sessionId, ICafeLoopEnvironment environment, EconomyService economy = null)`保留旧入口。`CafeLoopController`新增serialized `enableEconomy`（默认false）、配置初始值/价格、只读`EconomyService Economy`，持有运行期唯一ledger；不新增独立EconomyController。

`bool CafeLoopController.SyncEconomyDay(BusinessDaySnapshot value)`为internal接点，返回当前营业日绑定是否已安全同步；P15在对外通知前调用。`EconomyStatusView.Bind(CafeLoopController loop)`和`DailyReportView.Bind(CafeLoopController loop)`管理订阅与只读刷新。owner提供`event Action EconomyChanged`；回调重读当前`Economy`，null表示owner终止/不可用。正常经济变更通知在完成所有相关canonical提交后统一发布，终止先清可用性再隔离通知，不在纯服务内部调用外部listeners。

## 执行前核对

当前worktree从main `5dc069b`建立。2026-11-28重启释放系统commit内存后，已用Unity `6000.5.5f1`核对实际XML：P14提交/P15日边界EditMode基线73 PASS，P14装修/持杯/恢复及P15周期/接待PlayMode基线92 PASS，均0 FAIL / 0 SKIP。基线包含P16最小RED声明和测试草稿的编译，但未修改旧生产逻辑；不称为完整suite。结果保存在本分支`.superpowers/sdd/2026-11-28-phase-16-economy/baseline/*-after-reboot.xml`。此前导入/内存失败没有选中测试，不算产品RED。

以下是项目既有CLI命令形式，执行前按unity-cli skill和本机`unity test --help`核对可用参数与安全runner，不安装新Editor/依赖。新namespace尚无case时不能把空选择算baseline：

```powershell
$editor = 'E:/Unity/Hub/Editor/6000.5.5f1/Editor/Unity.exe'
unity test . --editor-path $editor --mode EditMode --filter AnimalCafe.Tests.EditMode.Phase16 --output outputs/phase16/focused-edit.xml --timeout 1800
unity test . --editor-path $editor --mode PlayMode --filter AnimalCafe.Tests.PlayMode.Phase16 --output outputs/phase16/focused-play.xml --timeout 1800
```

每次按Task/RED/GREEN给结果不同文件名，检查process exit和实际XML。最终完整suite去掉filter，输出单独full-edit/full-play文件；不得只凭终端“success”或把fixture failure当产品RED。完整suite含GPU readback、RenderTexture和EditorWindow测试，必须启用graphics，不能附加`-nographics`；最终完整运行按本机实测允许`--timeout 12000`。

## Task 1：纯账目与只读日报

**Files:** Create `EconomyContracts.cs`、`EconomyService.cs`、`EconomyServiceTests.cs`、`EconomyDayBoundaryTests.cs`。实施批准后同步两份living docs中当前P16范围与链接。

**Interfaces:** 产生上节全部domain接口；尚不接Scene。

- [x] 写E01–08、E13/15–16/18/20的domain行为测试。`PaymentIsIdempotent`断言付款10、重复仍10；`MixedRefundKeepsCollectedSale`断言3付1领退款20→余额10/卖出1/净收入10；`ClosedDayIsImmutable`断言归档不受旧回调与getter影响。
- [x] 以本Task test class filter运行，确认行为RED；最小声明导致的编译问题不算RED。
- [x] 实现具体纯服务与复制的只读投影；同批退款先算完所有边界再修改，原价保留。
- [x] 测到long边界、非法key/day、配置变价原额退款；操作失败核对所有旧状态相等。历史访问不每次重算全部交易。
- [x] focused GREEN并核对实际XML；记录短Task结果，不commit。

## Task 2：接入真实付款与取餐

**Files:** Modify `CafeLoopService.cs`；Create `EconomyBusinessCommitTests.cs`。

**Interfaces:** 消费`CheckPayment/RecordPayment`、`CheckCollection/RecordCollection`，增加可选ledger构造参数，不改旧environment接口。

- [x] 写E02–03/08–09/11–12：现有`CreateRejectedLeavesNoPartialPaidRecordAndRestoresFinishedWithoutTwoMoreSeconds`和`CompleteRejectedKeepsReadyDeliveryAndOriginalCapacity`式fixture接入ledger；断言拒绝时原订单/金币/卖出都不增加。
- [x] 对经济overflow预检查、实际付款后MovePickup重入装修、取餐projection抛错分别观察行为RED。
- [x] 在原Create/Complete前预检查；成功后、所有移动/projection/event之前提交经济事实。不能用SnapshotChanged补账；记录预检查后不会再正常拒绝的代码不变量。
- [x] GREEN；直接回归整个`AnimalCafe.Tests.EditMode.Phase14.CafeLoopServiceTests`及本Task新tests；旧构造入口保持原行为。

## Task 3：装修退款与业务事实保全

**Files:** Modify `CafeLoopService.cs`、`CafeLoopController.cs`；扩展`EconomyBusinessCommitTests.cs`；Create `EconomyIntegrationTests.cs`、`EconomyTestSupport.cs`。

**Interfaces:** 消费`RefundUncollected`，在旧`ClearOrdersForDecoration`epoch退休前执行；成功退款之前不得销毁原订单。

顺序澄清：真实Scene退款测试需要controller把唯一ledger传入service，因此Task3可先引入共享接口中最小的`enableEconomy` opt-in、`Economy`只读引用与初始化接线；旧Scene默认false。Task3受控fixture可显式开始Day1，Task4再完成正式P15日同步、required gate与生命周期验证并更新fixture使用正式绑定。不另建test-only业务路径，不改变已批准玩法。

- [x] E04–07/10–12与P01–04的正式业务fixtures先RED：覆盖未取餐Working/Prepared/Ready、已领未离店、重复version与旧epoch、Cancel Preview、同帧重入。
- [x] 接入批次退款；失败沿现有lifecycle门禁明确阻止清场；成功保留账目，仍执行原顾客/员工/容量清理，不改变寻路。
- [x] 单独验证原`Complete`失败仍可随后装修退款；真正领取后的视觉异常不能被当成未领取退款。
- [x] focused GREEN；P14 `CafeDecorationFlowTests`、`CafeCustomerCarryTests`、`CafeEmployeeRecoveryTests`直接回归；真实失败/没到指定阶段不得记PASS。

## Task 4：唯一owner、日边界与历史

**Files:** Modify `CafeLoopController.cs`、`BusinessDayController.cs`；扩展`EconomyDayBoundaryTests.cs`；Create `EconomyLifecycleTests.cs`；将Task3的`EconomyTestSupport.cs`受控Day初始化改为正式P15绑定。

**Interfaces:** 产生controller只读Economy、SyncEconomyDay与提交后统一通知；消费domain BeginDay/CloseDay/HasHistory。既有P15driver不新增时钟。

- [x] E13–19、P05/07/09先RED。`ClosingPaymentBelongsToClosingDay`：先Day1付款1单、Closing再付1单→当日20；真实排空前无报告；Rest归档卖出2/收益20；Day2累计0但Balance20。
- [x] 初始化顺序/required provider缺失、旧owner解绑、重入通知、空店重复Configure及disable-enable保留同一ledger；观察拒绝或重复记账的真实RED。
- [x] 将Begin/Close同步放在P15对外发布和新接待之前；同步拒绝保留可诊断fail-closed，不悄悄用Day0或另一ledger，旧Scene opt-in=false不变。
- [x] GREEN；直接回归P15 `BusinessDayServiceTests`、`BusinessDayIntegrationTests`、`BusinessDayAdmissionTests`，包括真实drain/Rest/主动Pause/2x旧语义。

## Task 5：最简余额与历史日报

**Files:** Create `EconomyStatusView.cs`、`DailyReportView.cs`、`EconomyUiSceneTests.cs`；复用P5theme/components/input/navigation。

**Interfaces:** 只消费controller经济通知与Snapshot/Reports/TryGetReport；不从view调用Record/Refund/Close。

输入接线澄清：Task5交付可见日报命中的只读`OwnsPanelTarget(Transform target)`，点击/拖动沿现有UGUI origin ownership；原有两条raw wheel路径的实际拦截和真实输入回归在Task6 Scene整合时接入，只针对可见日报Graphic，不扩大为全UI滚轮阻断。

- [x] E15/20、P06/09–10先RED：无历史空态、最近归档日、前后边界、关闭重开、重复Bind、disable-enable、事件listener异常、横竖窗口及pointer boundary。
- [x] 实现常驻余额、日报入口与仅两项经营数字；Day选择没有奖励/图表/交易明细；轻量panel不取得Pause lease，也不解除玩家Pause。
- [x] 更新按经济提交或用户选择触发；不得每帧复制全ledger；缺owner时明确不可用，不显示假0元或假日报。
- [x] GREEN；只增加必要的P5 navigation/pointer直接回归；游戏经营和P15现实时间不被开关报告改变。

## Task 6：Scene接线、MT包与集中验收

**Files:** Create `Phase16EconomySceneSetup.cs`、`Phase16AcceptanceRecorder.cs`、`Phase16SceneBuilderTests.cs`、`Phase16Economy.unity`、`Phase16_Beginner_Guide.md`、`Phase16_Validation_Report.md`；经Editor Modify `MainCafe.unity`；更新必要living docs与shared compact文件。

必要输入整合：小范围修改`Assets/Scripts/Input/MouseCameraInput.cs`及`Assets/Scripts/Decoration/DecorationModeController.cs`，在现有实际Graphic raycast分支中识别可见日报的`OwnsPanelTarget`并阻止wheel穿透；保留原readiness与信息清单规则。补真实wheel over report / outside / closed的正反例及旧输入直接回归，使用现有测试infra。此为已批准“overlay输入不穿透Camera”的完整交付，不引入通用输入框架。

**Interfaces:** `Phase16EconomySceneSetup.BuildValidationScene()`与`InstallInMainCafe()`；菜单`Tools/AnimalCafe/Phase 16/Create Economy Validation Scene`及`Install Economy in MainCafe`。validation-only recorder只展示/等待真实状态并控制原HoldCollection/Scene Pause，不能写经济或Order业务事实。

- [x] E19、P08、builder幂等/保护资产先RED；复用P15 Scene作为独立副本，短周期明确标注；Main不运行旧重建builder，不更改28800/7200。
- [x] 建立真实阶段控制和提示以复现MT02/03/09；针对准备中/Prepared/Ready分别证明真实前提，无前提记NOT_PROVEN。
- [x] builder和P16 Scene tests GREEN；核对Main默认门禁、UI、旧Scene/prefab/.meta差异，测试不能遗留场景修改。
- [x] 跑完整EditMode、PlayMode及P16 integration；按实际discovery更新shared compact selectors/EXPECTED与相应Python verifier tests，原选择项和断言不删。CI只在Owner以后明确授权时手动dispatch。
- [x] Engineering、QA与必要UI review；Critical/Important修复并定向验证，再按项目流程完成最终完整回归；Minor记录backlog。
- [x] 提供Beginner Guide，让Owner在**此worktree**执行Testing Plan的MT01–09；如Owner暂未执行，报告单列Pending，不能宣告正式Phase验收完成。
- [x] 更新Validation Report与Roadmap真实状态、已知D2/8h/device/Save/Offline边界。报告准确区分实现完成、Owner验收、CI与merge；不自动commit/push/merge或清理worktree。

## 文档自查与交接

- [x] 文档自查：Design每项已确认规则都映射到Task与测试ID；日报字段不多于Owner要求，MT包含操作与预期结果。
- [x] 文档自查：参数、返回类型、方法名、文件与测试namespace前后一致；相对链接均指向现有文档。
- [x] 独立Engineering builder check已对照现有代码检查提交区间、清场前退款、日切换通知和legacy opt-in，未发现重要待答问题；这不表示实现或运行时测试已通过。实施中若不可满足，先说明具体差异，不绕过测试。
- [x] Owner已批准Design / Testing Plan / Implementation Plan及subagent方式，从Task1开始；普通Task小步验证，Phase末集中验收。
