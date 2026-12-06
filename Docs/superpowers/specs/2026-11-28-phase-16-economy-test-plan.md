# Phase 16 — Economy & Daily Report Testing Plan

状态：Approved for Implementation / Testing（2026-11-28，Owner 指示“好的开始开发吧，用subagent”）。以下测试仍为待执行要求，批准时全部 NOT_RUN；实际结果另见执行记录。MT = Manual Testing（手工测试），不是 automated tests 的别名。

依据：[Design](2026-11-28-phase-16-economy-design.md)、[Implementation Plan](../plans/2026-11-28-phase-16-economy.md)、[Phase Process](../../AnimalCafe_Phase_Development_Process.md)。

## 1. 执行政策

- 每个 Task 做可信行为 RED → 最小实现 → focused GREEN + 直接 regression；完整 EditMode / PlayMode 在 Phase 收尾集中执行。完整suite包含GPU和EditorWindow用例，应启用graphics，不使用`-nographics`；环境配置失败单列，不能算产品RED或通过。
- 编译失败、fixture 出错、0 tests、无有效 XML 不算产品 RED 或 PASS；逐次核对实际 cases、失败、SKIP。既有 D2 NOT_PROVEN 不能改写为已通过。
- Domain 使用完整 key 与可控日边界；integration 使用正式收银、真实取餐和装修入口，不直接修改余额、Order 状态或 ledger 来伪造结果。
- 一次只运行一个 Unity process；测试后恢复全局时间、输入、临时 assets 与测试前 Scene。不得覆盖用户未保存 Scene。
- 独立短周期用于状态验证，不代表真实 8 小时、Android / iOS、挂起恢复或 Offline 通过。

## 2. EditMode：domain 与提交边界

| ID | 场景 / 操作 | 必须验证 |
|---|---|---|
| E01 | 新 session / Day1 | Balance=0，Coffee=10，无假历史；未绑定有效 Day 拒绝记账 |
| E02 | 同 key 付款一次 / 重复 | Balance=10，收入=10；重复无变化，矛盾金额/产品/Day 拒绝 |
| E03 | 付款后取餐 / 重复 | 付款时卖出0；实际 Completed 后卖出1；余额不再加10 |
| E04 | 全部原订单状态的装修退款 | Waiting / Claimed / Preparing / Prepared / Ready 未取餐都原价退；不能因已制作而少退 |
| E05 | 混合批次：已付款3张，1张已领取 | 初始收款30；只退20；卖出1、收益10、余额10；已取餐未离店不退款 |
| E06 | 同版/旧版装修与重入 | 批次退款一次；较旧 version 无变化；全部预检查后提交，不产生半批退款 |
| E07 | 跨 epoch / session 复用 OrderId=1 | 新单仍正常收款；旧 callback 不能退款/完成新单 |
| E08 | 无效参数 / 算术边界 | 无效 key / day / price、long 边界拒绝；余额、账目、日累计都不变；无回绕与负余额 |
| E09 | 付款 / Completed 被原业务拒绝 | 原 Create 拒绝不收款；原 Complete 拒绝不记卖出；预检查溢出、已退役经济epoch或预用付款身份时不得先修改P9，重复Tick不产生未入账订单 |
| E10 | 临时 Blocked 再真实恢复 | 不超时自动退款、不重复付款；最终一次卖出，原恢复预算/身份保持 |
| E11 | 领取提交后 projection 抛错 / 同步装修 | 卖出和 Collected 已生效；不退款该单，不重复卖出；视觉修复不再收款 |
| E12 | 付款完成后移动 port 同步装修 | 新付款已被退款批次看见；最终净收入0，不遗失该单或重复退款 |
| E13 | Open→Closing→Rest→下一 Open | Closing 付款归旧日；进入 Rest 才归档一次；Day2当前值归零、历史和Balance保留 |
| E14 | 旧日未完成 / 未领取 / 员工 Returning | 沿 P15 真实 drain，不提前归档；不因UI显示/Completed数量伪造空店 |
| E15 | 返回历史、重复getter、Snapshot重入 | 纯读取不记账、不关日、不改Day；返回值不能反向修改 ledger |
| E16 | 改配置后退款 / 新订单 | 老单按原支付额退款；新单按新配置；不提供玩家运行期调价入口 |
| E17 | 重复Configure / Scene内disable-enable / 空店重配 | 原ledger及余额保留；已有历史时不得借Orders为空更换session |
| E18 | 已归档日与退款边界 | 已完成归档不被旧回调改写；所有未领取单必须在真实日结前完成业务或装修退款 |
| E19 | required Economy / Day 缺失、disabled、解绑 | 真实接待与付款 fail closed，无Day0/零价替代；恢复不重复初始化或收费 |
| E20 | 历史增长与快照 | 查询单个报告/更新UI不枚举全部交易；日切换不清除账目，不预设虚假容量性能承诺 |

主要 fixtures：`EconomyServiceTests`、`EconomyBusinessCommitTests`、`EconomyDayBoundaryTests`、`Phase16SceneBuilderTests`。E04 可参数化，但必须覆盖 CafeLoop 当前真实工作状态，不把 Prepared 误当独立 P9 OrderState。

## 3. PlayMode / Scene integration

| ID | 真实操作 | 预期 |
|---|---|---|
| P01 | 正常付款→制作→领取→实际离店 | 每次付款+10；仅实际领取+1杯；最终Balance / 全部transaction / 报告一致 |
| P02 | 在Working、Prepared、Ready时确认真实装修 | 每个阶段都走正式旧epoch清场；未领取原价退一次；新epoch继续经营 |
| P03 | 实际领取后尚在出口 / Blocked 时装修 | 保留既有Actor / 手杯 / 身份 / 容量，不退款、不重复卖出 |
| P04 | 查看装修、关闭、Cancel Preview 后Done | 原单与金币均不重置；无退款 |
| P05 | 短周期跨两个完整日边界 | Closing真实付款归旧日；Rest才出现归档；自动重开，无Report gate |
| P06 | Pause / 2x / 报告开关与历史切换 | 金币/卖出无重复；报告不触发暂停或解除主动Pause；P15独立时钟不变 |
| P07 | 退款 / 付款 / 报告监听同步重入 | 无重收费、半批退款、旧callback污染或UI写业务；handler异常不能回滚已提交事实 |
| P08 | MainCafe 与独立validation接线 | Main正式28800/7200、P16短周期标明；原Main未Ready拒绝；builder幂等且保护旧资产 |
| P09 | disable-enable / rebinding / missing owner | 无余额归零、双订阅或门禁绕过；关闭panel不能销毁账目 |
| P10 | 横屏960×540与竖屏540×960；鼠标按下/关闭释放/滚轮 | 两个日报数字、余额、关闭/导航可读，关键控件不遮挡；panel内点击/拖动/滚轮不穿透；panel外或关闭后wheel仍正常缩放，旧readiness与信息清单规则不变 |

## 4. MT：Owner 手工验收

执行前由实现后的 `Docs/Phase16_Beginner_Guide.md` 提供实际菜单、截图与定位步骤。本表是测试设计，不声称当前已存在 P16 Scene / buttons。

准备：用 Unity Hub 打开 **P16 worktree**，确认 Editor `6000.5.5f1`；完成导入后进入独立 `Assets/Scenes/Validation/Phase16Economy.unity`。没有未保存 Scene；Console 清屏。短周期与开发验证控制只出现在 validation 中，正式 Main 不缩短营业时间。

| ID | 步骤 | 观察结果 |
|---|---|---|
| MT01 正常经营 | Play，记下初始余额；观察一位顾客真实付款、制作、领取 | 初始0；付款+10；取餐不再次加钱；没有需点击的收款操作 |
| MT02 未取餐退款 | validation受控保持领取，分别停在制作中、送达前Prepared、已Ready三个阶段；各自确认一项真实装修修改并Done | 每次该订单原价退10，不算卖出；不要求手动领取退款；新布局Ready后继续经营 |
| MT03 已领取不退款 | 顾客已取杯但尚未实际离店时确认真实装修修改 | 已取餐收入和卖出量保留；顾客仍实际持杯离店；不被清掉或复制 |
| MT04 取消装修 | 有未领取的已付款单时，只查看装修并关闭；另测Preview后Cancel / Done | 不退款、不丢单；之后正常完成，只计一次 |
| MT05 简单日报 | 等真实Closing排空并进入Rest，打开日报 | 只见该Day卖出量和收益两项经营数字；与观察和测试记录一致；无多余明细或领取按钮 |
| MT06 自动跨日 / 历史 | 不看日报也等待第二天自动营业，第二天日结后切换前后Day，反复关开 | 不阻塞营业；不同Day各自正确；Coins累计不归零；查看不加钱、不触发二次结算 |
| MT07 Pause / 2x / 开关 | 经营时打开/关闭日报、切换历史；主动Pause后重复；再用2x观察 | panel本身不改变速度；玩家Pause保持；周期仍沿原现实时间规则，收益不重复 |
| MT08 Main与窗口 | 独立Scene结束Play后打开MainCafe，正常目录完成可营业布局；横/竖两尺寸操作余额入口与日报；分别在日报内外滚动鼠标wheel | Main自动经营且保持正式时长；字段/关闭/Day导航可读；panel内点击和wheel不误操作世界；外部及关闭后正常缩放；无新增Console error |
| MT09 受阻恢复 | validation受控阻断一次已付款服务，观察，再修复并用原恢复入口继续 | 不自动退款、不假完成；一次原付款、一次真实卖出，Closing仍等真实排空 |

MT02/03 由 validation-only helper 在已观察到真实目标状态后暂停 Scene动作，不能手设 Arrived/Completed/Coins；暂停不停止P15周期。helper提供明确阶段提示和失败原因，供新手复现；移除阻断或取消领取hold后仍走正式业务。

证据只需每项实际结果、简短失败说明、Console记录，以及代表性的正常日报/退款截图；不能用自动化截图代替 Owner 自己的易用性判断。MT中“没赶上状态”记 NOT_PROVEN，不记PASS。测试后退出Play；会话数据重置是P16无Save的已知范围。

## 5. Regression 与结果记录

- Task直接回归：P14 `CafeLoopServiceTests`、`CafeDecorationFlowTests`、`CafeCustomerCarryTests` / 员工恢复；P15 `BusinessDayServiceTests`、`BusinessDayIntegrationTests` / Admission；UI复用P5输入与navigation规则。
- 保留旧P14/P15 Scene不开Economy时的默认行为；不能全局改旧fixtures为启用经济来掩盖兼容问题。
- Phase末完整EditMode、PlayMode、P16 integration、Engineering/QA review与必要UI review；Critical/Important修复后定向复测，按项目流程完成最终回归。
- shared compact新增P16 selectors时同步 `Tools/Testing/unity_regression.py` EXPECTED：必须根据实际discovery确定数量，不猜case数；保留旧selectors、断言与D2 SKIP。CI仍仅手动dispatch，不在本轮自动运行。
- 后续用 `Docs/Phase16_Validation_Report.md` 记录源码/实际case数、PASS/FAIL/SKIP/NOT_RUN、MT执行者和证据路径。当前文档不填任何虚构PASS。

批准实施后，先核对已安装runner与CLI帮助，再运行plan中对应filters。单次XML缺失、选中零case或只有SKIP不得作为绿色结果。真实8小时、P17持久化、P18A Offline以及移动设备验收继续单列，不被Editor短周期替代。
