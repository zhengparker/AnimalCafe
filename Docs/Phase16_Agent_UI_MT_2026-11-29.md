# Phase 16：Agent 桌面 MT 记录

2026-11-29 · 执行者 Codex（Owner 授权 Computer Use）· Windows / Unity 6000.5.5f1 · `codex/phase-16-economy`。

项目：`E:\Unity\Project\AnimalCafe\.worktrees\phase-16-economy`，HEAD `5dc069be53170f34dea2830b9253cacddbeb10c4`。本次通过实际 Unity UI 操作，沿用项目 Acceptance Controls 观察真实订单；没有通过脚本设置 Coins、Completed 或业务时钟。8 组成功观测 session；未赶上首单的尝试不算通过。测试结束已退出 Play，未保存 Play 中的布局。

**当前（2026-12-05）：Owner 已确认下列 1、2、3 项均无问题，三项补测记为 Owner PASS / 完成。** 原 2026-11-29 Agent 桌面结果和截图保留为历史证据；Owner 确认记录不改写为 Agent 独立复测通过。

**追加（2026-12-06）：Main 有数据日报与历史导航的 integration 缺口已补测 PASS。** 原 Main 的 28800／7200 秒配置保持，测试时钟只跨过等待；真实三单生成 Day 1 的 1 杯／10 Coins、Day 2 的 2 杯／20 Coins，横竖屏翻页和重开最近日均通过。见 [追加报告及截图](Phase16_Main_Report_Verification_2026-12-06.md)。下文 NOT_PROVEN 保留为当时的 Agent UI 观察，不覆盖本次追加结果；实钟长跑和设备验证仍单列。

## 需要 Owner 补测

**本清单已于 2026-12-05 完成。** Owner 原话：“1/2/3 都没问题可以记录成完成了”。对应 Main 正常摆放开店、Prepared 柜台修改退款、本人观感确认，三项均记录为 **Owner PASS**。Owner 未另外提供截图或逐笔读数，本记录不补造这些证据。以下保留原清单说明，供追溯测试范围。

2026-12-05 Agent 曾重试 Main 的正常摆放，Computer Use 被 Owner 按 Esc 停止，Agent 本次两项复测未完成；该中断不作为 PASS，三项完成依据为随后 Owner 的明确确认。Main 自身有数据日报与历史导航、真实长周期和设备项目没有获得本次确认，继续保留未验证状态。

1. **Main 正常摆放开店（MT08）**：按 [Beginner Guide 的 MT08](Phase16_Beginner_Guide.md#mt08-maincafe-与横竖窗口) 在 Play 中通过目录拖动、摆放 CR / CM / Pick-up，Done 后确认顾客自动入店、收款 +10。Computer Use 在 Main 和验证 Scene 都未能把柜台 Preview 拖到新位置；原因未确定，本次不把它判为已确认产品 bug。Main 有数据日报和历史导航未实际等到，保持 `NOT_PROVEN`。
2. **Prepared 时柜台修改的原步骤（MT02 补充）**：新开验证 Scene，立即点 **Wait for Prepared**，观察 10 Coins。正常放置一个合法 Counter Module 并 Done，确认退到 0，日报为卖出 0 / 收益 0，新一天继续接客。本次 Prepared 已通过真实地板 Apply / Done 证明退款；柜台默认位置当时为红色，取消了该 Preview，没有证明该具体摆放路线。
3. **自己的体验判断**：在验证 Scene 看一轮经营、持杯离店，以及横屏 960×540、竖屏 540×960 的日报。确认文字、按钮与杯子看得清，点击、拖动和 1x / 2x 体验符合预期。桌面鼠标检查不能替代你对易用性的判断。

真实 8 小时营业＋实际排空＋2 小时 Rest、Player / Android / iOS、挂起恢复仍未测试，单独保留为后续验收；本次短周期没有替代这些项目。

## 桌面结果

以下 PASS 仅指实际列出的客观检查。原始截图及每次观察的时间、说明见 [observations.json](../outputs/phase16/agent-ui-mt-20261129/observations.json)。截图名 `sN-…-0.jpg` 为 Editor，`-1.jpg` 通常为 Acceptance 窗口。

| MT | Agent 结果 | 实际观察与范围 |
| --- | --- | --- |
| MT01 正常经营 | PASS（客观） | s1 初始 0；第一笔未领时 10；后续出现真实取杯与离店。s5 / s6 单笔隔离补证：付款 10、领取不再次加钱、最终仅卖出 1 / 收益 10。s1 自由经营未逐帧追踪每位顾客，不将余额 20 误当成同一单重复收款。 |
| MT02 Working | PASS | s2 真实 Working 3.0s / 10 Coins；新增合法 Counter Module 并 Done，退到 0；Rest 日报 0 / 0。释放工具后 Day 2 新订单付款 10，恢复经营。 |
| MT02 Prepared | PASS（退款行为）；柜台原路线 NOT_PROVEN | s3 真实 BaristaCarryingToPickup / 10 Coins；柜台红色 Preview 取消，改为 Whole Room 地板真实 Apply / Done；退到 0，Rest 日报 0 / 0；Day 2 新单付款 10。 |
| MT02 Ready | PASS | s4 真实 ReadyForPickup / Pickup 杯子可见 / 10 Coins；新增合法 Counter Module 并 Done，退到 0；Rest 日报 0 / 0；Day 2 新单付款 10。 |
| MT03 已领取后装修 | PASS（客观） | s5 同一顾客领取后、离店前新增合法柜台并 Done；仍为 10，顾客保留、白杯可见并继续离店；Rest 总人数 0，日报卖出 1 / 收益 10。布局 epoch 更新使 Loop 的 Completed 计数重置，未把该调试计数误作账本销售数。 |
| MT04 查看 / Cancel Preview | PASS（两条） | s6 同一已付款 Ready 单；查看 Decor / Done 后仍 10、订单不变；另创建 Counter Preview 再 × / Done，仍 10、原订单 Ready、epoch 1。到 Closing 后释放，原顾客领取离店，日报仅 1 / 10。 |
| MT05 简单日报 | PASS（客观） | s1 无历史时提示暂无已归档日报；真实排空后手动打开 Day 1 为 6 / 60。s6 隔离单笔正常清场：Rest 前后日报未自行弹出，打开后仅卖出 1 / 收益 10。退款 session 为 0 / 0。没有领取按钮或额外经营明细。 |
| MT06 自动跨日 / 历史 | PASS（客观） | s1 未读日报仍进入下一天，余额保留并随新付款增加。历史 Day 1 为 6 / 60、Day 2 为 12 / 120、Day 3 为 19 / 190；前后翻页保留各日数字，重开默认最近归档。Day 3 Rest 总余额 370，与三日收益合计一致；不用点击日报结算。 |
| MT07 Pause / 2x | PASS（客观） | s7 Game Pause 下人物、Working 1.7s、170 Coins、Completed16 均保持；两次 capture 实际间隔 11.573s，Open51→40，倒计时仍走现实秒。翻页、关闭、重开保留 Pause。s1 选择 2x 后打开日报仍保持 2x，生产与领取继续；Day2 Open53→27 的两份保存时间相隔 25.904s，支持倒计时仍按现实秒。没有进行严格的 1x / 2x 动画耗时对照。 |
| MT08 Validation 双尺寸 | PASS（桌面鼠标） | 两尺寸实际显示 Day2 7 / 70，Prev 到 Day1 1 / 10，再 Next 返回。文字和三按钮都在面板内；面板内 body 点击、短拖和滚轮未改变镜头或选中世界物体；面板外滚轮可缩放，关闭后反向滚轮恢复。 |
| MT08 Main 双尺寸 | 部分 PASS | 未准备布局时 0 Coins、没有顾客，显示 Setup incomplete。两尺寸空日报、关闭、禁用日期按钮可见；面板内点击 / 短拖 / wheel 拦截，面板外和关闭后的 wheel 缩放均通过。正常拖动布局、Main 自动经营、有数据日报与日期按钮保持 NOT_PROVEN。 |
| MT09 Blocked 恢复 | PASS | s7 真实 BaristaBlocked、已付 10、未取杯。等待到 Closing 仍未排空，日报无归档、不退款。1x 下 Resume Blocked Flow 后同一 order1 到 Ready、取杯离店、员工返岗，Rest 日报只卖出 1 / 收益 10，余额仍为 10。完成单笔检查后才 Release。 |

## 代表性证据

- Working：[退款前](../outputs/phase16/agent-ui-mt-20261129/s2-working-before-0.jpg)、[Done 后退款](../outputs/phase16/agent-ui-mt-20261129/s2-working-refunded-0.jpg)、[0 / 0 日报](../outputs/phase16/agent-ui-mt-20261129/s2-working-report-0.jpg)。Prepared：[真实阶段](../outputs/phase16/agent-ui-mt-20261129/s3-prepared-before-0.jpg)、[地板修改](../outputs/phase16/agent-ui-mt-20261129/s3-prepared-floor-applied-0.jpg)、[日报](../outputs/phase16/agent-ui-mt-20261129/s3-prepared-report-0.jpg)。Ready：[真实阶段](../outputs/phase16/agent-ui-mt-20261129/s4-ready-before-0.jpg)、[日报](../outputs/phase16/agent-ui-mt-20261129/s4-ready-report-0.jpg)。
- 已领不退：[Done 后保留同一持杯顾客](../outputs/phase16/agent-ui-mt-20261129/s5-collected-after-done-0.jpg)、[最终 1 / 10](../outputs/phase16/agent-ui-mt-20261129/s5-collected-report-0.jpg)。查看和取消：[原单保留](../outputs/phase16/agent-ui-mt-20261129/s6-cancel-after-0.jpg)、[最终 1 / 10](../outputs/phase16/agent-ui-mt-20261129/s6-nochange-report-0.jpg)。
- 自然日结与历史：[Day1 6 / 60](../outputs/phase16/agent-ui-mt-20261129/s1-report-preserves-2x-0.jpg)、[Day2 12 / 120](../outputs/phase16/agent-ui-mt-20261129/s1-next-day2-0.jpg)、[重开最近 Day3 19 / 190](../outputs/phase16/agent-ui-mt-20261129/s1-reopen-latest-0.jpg)。
- Blocked：[Closing 尚无日报](../outputs/phase16/agent-ui-mt-20261129/s7-blocked-closing-empty-0.jpg)、[原单恢复后的 1 / 10](../outputs/phase16/agent-ui-mt-20261129/s7-recovered-report-0.jpg)。Pause：[前](../outputs/phase16/agent-ui-mt-20261129/s7-pause-history-before-0.jpg)、[后](../outputs/phase16/agent-ui-mt-20261129/s7-pause-history-after-0.jpg)。
- Validation：[横屏 Day2](../outputs/phase16/agent-ui-mt-20261129/s7-validation-landscape-day2-0.jpg)、[竖屏 Day2](../outputs/phase16/agent-ui-mt-20261129/s7-validation-portrait-day2-0.jpg)。Main：[横屏空历史](../outputs/phase16/agent-ui-mt-20261129/s8-main-landscape-report-0.jpg)、[竖屏空历史](../outputs/phase16/agent-ui-mt-20261129/s8-main-portrait-report-0.jpg)、[拖动未证明](../outputs/phase16/agent-ui-mt-20261129/s8-main-drag-not-proven-0.jpg)。每个尺寸的 inside / outside / closed 输入前后截图均在 observations.json 中列出。
- [最后一次 Main 运行停止后的 Console](../outputs/phase16/agent-ui-mt-20261129/s8-console-final-2.jpg)：搜索为空，计数 0 log / 0 warning / 0 error。该截图只证明最后这次 session 的最终 Console 状态；没有用它声称所有早先 session 都无 error。

## 测试后文件核对

与完整回归前冻结的 3,421 个输入逐项 SHA256 比较：3,419 个一致。全部代码、两个 Scene、Assets、Packages、ProjectSettings 保持原字节。仅 `UserSettings/EditorUserSettings.asset` 的最近 Scene 顺序，以及 `UserSettings/Search.settings` 的本机搜索默认设置变化；保留这些 Editor 使用痕迹，没有覆盖用户设置。[逐项差异收据](../outputs/phase16/agent-ui-mt-20261129/post-ui-parity.json)

截图属于本机项目证据，没有上传。工程自动化历史结果仍见 [Validation Report](Phase16_Validation_Report.md)，本次没有重新运行 suite。Owner 接受、真实长周期、设备、CI、merge 各自保留状态。
