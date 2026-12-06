# Phase 16 — Economy & Daily Report Design

状态：Approved for Implementation（2026-11-28）。Owner 已审阅三份文档并指示“好的开始开发吧，用subagent”。按配套 plan 逐 Task 执行；批准不代表测试通过或正式 Phase 验收完成。

文档检查：已完成独立 Engineering builder check，对照三份文档及现有付款、领取、清场、日边界代码，没有发现必须由 Owner 额外决定的重要缺口。此为设计可实施性检查，不是运行时验证或 Phase 验收。

## 1. 目标与已确认规则

让当前 Coffee 外带经营产生真实 Coins，并能回看每天卖出多少、收益多少。

| 事项 | Owner 已确认的规则 |
|---|---|
| 初始余额 | 0 Coins |
| Coffee 价格 | 固定 10 Coins / 杯；可由开发配置调整，P16 无玩家调价入口 |
| 收款 | 当前真实收银成功并建立订单时立即入账，每张订单一次 |
| 卖出量 | 顾客实际领取商品、原业务成功提交 Completed 时增加；不是付款、制作好或实际离店时增加 |
| 装修退款 | 确认真实装修修改并清场：已付款但未取餐的全部原价退款，包括 Prepared / Ready；已取餐的不退款 |
| 取消装修 | 只查看、关闭或 Cancel Preview 不退款，不重置订单 |
| 日归属 | Closing 中的付款属于当前营业日 |
| 日结 | 真实排空进入 Rest 时归档；下一天重开统计，累计余额保留 |
| 日报 | 只显示“卖出 X 杯”“收益 Y Coins”；收益 = 收款 - 退款，不称利润 |
| 历史 | 简单切换营业日，默认最近已归档的一天；不强制弹窗、领取或确认，不影响经营 |

营业日沿用 P15 的 Day，不是本地日历午夜。日报日期导航可以显示 Day 编号，但不增加其他经营指标。尚无历史时显示“暂无日报”，不能伪造已结算的 Day。

## 2. 范围与方案

采用与“尽可能简单”一致的最小接入：一个纯 C# `EconomyService` 持有运行期账目，现有 Cafe Loop 在真实提交点调用它；现有 P15 driver 协调归档，UI 只读。

考虑过的方案：

- **采用方案：在真实提交点同步记账。** 付款、取餐与装修退款可在外部回调前完成一致提交；需要对现有两个 Cafe Loop files 和 P15 controller 作小范围接入。
- **不采用：监听 UI / SnapshotChanged 再推算收入。** 装修会清空旧 Orders，且通知可能合并、重复或重入，无法可靠证明每单只收一次。
- **不采用：另建通用 transaction framework / Save / Offline engine。** 超过 P16 需求，现有系统只需要清晰的运行期账目和少量入口。

本阶段提案不加入工资、租金、小费、材料成本、玩家调价、手动取消订单、付费货币、购买升级或完整经济平衡。真实库存与成本来源留给 P19–P20；消费改善在 P20A；持久化在 P17；基础离线在 P18A。不能把未实现的成本显示为已计算利润。

## 3. 当前证据与修改边界

基线：本地 main `5dc069b`。P15 工程合入后的文档基线，不代表本轮重新跑过 Unity。

- `CafeLoopService.CreatePaidOrder`：目前先验证真实收银与 Pick-up reservation，再 `OrderService.Create`，记录 `paid`，最后调用移动 port。这里接收款。
- `CafeLoopService.TryCollect`：原 `Complete` 成功后提交 delivery / collected，随后才 projection 与离场。这里记卖出量。
- `CafeLoopService.ClearOrdersForDecoration`：会增加 epoch、重建 Order store 并清除付款集合。退款与账目必须在旧事实销毁前提交，账目不能跟随这些集合清空。
- `CafeLoopController.OnChangedLayoutExitPreparing`：保留 P14/P15 清场、已领取离店顾客、员工身份、layout version 与 epoch 合同。
- `BusinessDayController.BeforeService / AfterService`：唯一 driver 发布日边界；在对外发布前同步账目，不另建 Update 或计时器。

受影响系统：P9 订单的调用边界、P14 收银/领取/装修提交、P15 日结与只读 UI；不重写寻路、队伍、容量或 P15 drain。预计不修改 `OrderService`；如果现有 API 无法满足原子提交，先提交具体差异与回归影响再决定，不静默扩展核心重构。

迁移：P16 尚无旧经济数据，无 Save migration。旧 P14/P15 validation Scenes 默认不启用 Economy；MainCafe 和新增 P16 Scene 显式启用。新增 Unity assets 的 `.meta` 由 Editor 生成；不手改 Scene / prefab YAML。

## 4. 数据与一致性

以下是技术提案，不扩大已确认玩法：

- Coins、价格、累计收款、退款、数量使用非负 `long`，所有加减先 checked 预验证，再写入；不用 float 表示钱。
- 身份复用现有完整 `CafeOrderKey(SessionId, Epoch, OrderId)`。不能只凭数值 OrderId 或 VisitId 去重；装修后的数值 ID 可以再次从 1 开始。
- 每个付款 record 冻结 ProductId、原价、付款营业日，保留 Collected / Refunded 事实。配置变化不能改变已付款订单的退款额。
- 纯服务只保存当前运行 session 的记录与归档；P16 不做自动过期删除，以免删掉未读日报或退款依据。P17 再设计持久化与长期保留；退出 Play / 重启不承诺保留 P16 数据。
- 余额 = 初始余额 + 全部付款 - 全部退款；日报收益 = 该日付款 - 该日退款。全部商品仍是基础 `coffee`，没有其他隐藏收入来源。
- 临时 Blocked 沿用现有订单等待与显式恢复；不新增按时限自动取消、自动退款或虚构 Completed。P16 不引入其他 Failed-order 业务入口。
- Snapshot / 报告必须复制为不可变投影，读取与 UI refresh 不执行记账。不要每帧遍历或复制全部交易历史；余额/日累计维护在提交点，UI 只读取选定报告，历史列表只暴露只读报告。

### 4.1 收款与取餐

真实付款前先验证 ledger 已绑定有效营业日、金额与计数不会溢出，再调用既有 P9 Create。Create 拒绝时不得产生任何经济记录。

Create 成功后，在同一无外部调用的提交区间写入订单付款身份与账目，再执行移动 / presentation。实际完整 key 来自原单调 ID 的成功创建结果；使用同一个具体 ledger，不能在预检查与提交之间更换 owner、发布 event 或运行 UI。需要代码与反测证明预检查后记账不会再因正常业务原因拒绝，不能留下“订单已建立但没有入账”。内部Loop预检同时核对活动session/epoch及该epoch付款数与原Loop已付身份数一致；公共注入API遇到已退役epoch或预用身份，也须在Create前fail closed，重复Tick不能制造未入账订单。

取餐同理：先验证该 key 已付款、未退款、未记卖出及数量边界；原 P9 Complete 拒绝则完全不增加卖出量；成功后先提交卖出事实，再对外 projection。Ready / Completed 的视觉异常不能回滚经济事实。重复同一已提交操作返回无变化，矛盾 payload 明确拒绝。

### 4.2 装修退款

对当前 session / epoch 的已付款未领取记录形成一个批次，以 layout version 去重。先验证全部退款总额与余额，再一次提交全部退款，之后才允许退休 epoch / 清订单。不能退款一半后销毁其他旧单。

领取成功即使同步 projection 重入装修，该订单也已被 ledger 标为 Collected，不退款。退款失败时保持旧订单与经济记录，保留原 layout lifecycle 的明确失败原因及暂停门禁，不继续清场伪装成功。重复同版本、较旧版本、旧 epoch 的回调不影响新订单。

### 4.3 日边界与生命周期

P15 Open / Closing 共用同一个 Day；BeginDay 不清除交易或归档。AfterService 确认真实 drain、进入 Rest 后归档一次，不在关闭新接待时提前日结。

在 P15 对外 `SnapshotChanged` 和允许新接待之前，先完成 Economy 的对应 BeginDay / CloseDay 同步。若缺 provider、同步失败或日号不一致，经济接待 fail closed，有明确原因；不得以 Day 0 / null 静默记账。P15 时钟和真实 drain 规则不被经济层替换。

同一运行 Cafe 的 Configure / disable-enable / UI rebind / layout rebuild 不创建第二份 ledger，不重置余额与去重。存在交易历史时，即使装修清空了 Orders，也不允许替换活动经济 session。真正退出 Scene / Play 可销毁整个运行 session；不把 Dispose 当装修退款或已实现 Save。

## 5. 最简 UI 与 Editor 接线

- 复用 P5 UGUI / theme / pointer boundary。常驻余额与一个日报入口；日报内容只含卖出量、收益，用前后切换查看已归档 Day。
- 玩家点击日报入口时，默认展示最近已归档的一天；不在日结时自动弹出。关再开同样默认最近归档日报，不增加筛选、图表、明细、领取、确认下一天或奖励动画。
- 报告为不暂停经营的轻量 panel，打开/关闭不调用 Pause / Resume；保持玩家原先主动 Pause 状态。overlay 内输入不穿透到家具/Camera，关闭/Back 行为复用现有 UI。
- 更新按经济提交 / 用户选择触发，不逐帧重建历史。disable-enable 重新读取最新只读状态，并防止重复订阅。
- 新增 `Phase16EconomySceneSetup`：独立 P16 validation Scene 用明确标注的短周期；MainCafe 仍为正式 `28800 / 7200` 秒。builder 重复运行不重复 owner / UI，保护旧 Scene 与 prefab。

## 6. 计划文件与审批

实现和文件责任见 [Implementation Plan](../plans/2026-11-28-phase-16-economy.md)；正常、异常、recovery、integration 与 MT 见 [Testing Plan](2026-11-28-phase-16-economy-test-plan.md)。

当前只新增以上三份 Markdown。后续实现、MainCafe 安装和必要 living docs 同步均按 plan 审阅后执行；不 commit / push / merge / 删除 worktree，不自动触发 CI。CI 保留手动 `workflow_dispatch`。

Owner 下一 gate：Phase 末手工 MT / 观感验收及后续独立 CI / 版本管理授权。当前已批准 plan 内实施与测试，不重复请求每个 Task 的批准；不自动 commit / push / merge。
