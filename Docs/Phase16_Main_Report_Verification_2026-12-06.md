# P16 Main 有数据日报补测

2026-12-06 · `codex/phase-16-economy` · Unity 6000.5.5f1 / Windows / native Editor。

PR 收录本页四张代表截图、三份 NUnit XML 及 inventory／verification／截图 manifest。Editor logs、运行参数、退出码和源码比对等本机收据保留在项目文件夹，不随 PR 上传；这些本地链接需在 P16 worktree 中打开。

**Main 的归档经营数字、历史导航及横竖屏显示补测 PASS。** 本次通过实际 `MainCafe.unity` 的已安装 owner、收银、制作、领取、离店、员工返岗与 P15 drain 生成两份非空日报，再调用已安装日报按钮的事件入口核对显示。没有直接写入 Coins、卖出数或历史报告。

## 实际结果

| 检查 | 结果 |
| --- | --- |
| 原 Main 未准备时拒绝接待，合法布局后真实付款 | 原有直接回归 PASS |
| Day 1 | 真实完成 1 单；卖出 1 杯，收益 10 Coins，累计余额 10 |
| 未读日报自动开始 Day 2 | PASS；余额带入 10，本日卖出量从 0 开始 |
| Day 2 | 真实完成 2 单；卖出 2 杯，收益 20 Coins，累计余额 30 |
| Closing 归档时机 | 最后一单已付但未领取时仍无当天归档；顾客实际取杯离店、员工返岗后，真实 drain 才允许进入 Rest 并归档 |
| 960×540 与 540×960 | 两尺寸均默认打开 Day 2，上一天到 Day 1，下一天回 Day 2；最早／最近日的导航禁用状态正确 |
| 关闭后重开 | 从 Day 1 关闭再打开，默认回到最近归档 Day 2 |
| UI 对账务的影响 | 翻页和开关后仍只有两份归档，余额保持 30 Coins；无第二次收款或结算 |
| 正式时长与 Scene | Main 仍为 Open 28800 秒 / Rest 7200 秒，`validationMode=false`；保存的 Main 和 Validation Scene SHA 均与补测前相同 |

首轮 Main 专项及两项直接回归：**3 PASS / 0 FAIL / 0 SKIP**，native Editor 实际退出码 0。[NUnit XML](../outputs/phase16/main-populated-report-20261206/main-report-native.xml)、[Editor log](../outputs/phase16/main-populated-report-20261206/main-report-native.log)、[实际退出码](../outputs/phase16/main-populated-report-20261206/exit.json)。

新增用例后的完整 P16 PlayMode 定向回归：**52 PASS / 0 FAIL / 0 SKIP**，graphics-enabled batch，CLI / Editor 均退出 0。[P16 XML](../outputs/phase16/main-populated-report-20261206/p16-play-batch.xml)、[log](../outputs/phase16/main-populated-report-20261206/p16-play-batch.log)、[CLI 退出码](../outputs/phase16/main-populated-report-20261206/batch-exit.json)。两次运行的范围重叠，不相加作为独立测试数。整项目完整 suite 未在本轮重跑。

另保留一次不适用的普通 Editor P16 扩展运行：**50 PASS / 2 FAIL / 0 SKIP**，退出 2。两项旧 `ReportFitsLandscapeSafeViewport` / `ReportFitsPortraitSafeViewport` 使用 `NativeScreenSize` 设置 960×540／540×960，但普通 Editor 的真实固定 Game View 覆盖尺寸，实际仍为 1080×1920；新的 Main native 截图用例使用 `RealGameViewSize`，首轮 3 项与该次扩展运行均通过。改用原完整 suite 的带 graphics batch 模式后，同一 C# 源码的全部 52 项通过，包括这两个用例；没有改旧断言或生产代码来规避失败。[保留的失败 XML](../outputs/phase16/main-populated-report-20261206/p16-play-regression.xml)、[失败 log](../outputs/phase16/main-populated-report-20261206/p16-play-regression.log)。

## 代表截图

- 横屏：[Day 1：1 杯 / 10 Coins](../outputs/phase16/main-populated-report-20261206/screenshots/MainCafe-Day1-960x540.png)、[Day 2：2 杯 / 20 Coins](../outputs/phase16/main-populated-report-20261206/screenshots/MainCafe-Day2-960x540.png)。
- 竖屏：[Day 1：1 杯 / 10 Coins](../outputs/phase16/main-populated-report-20261206/screenshots/MainCafe-Day1-540x960.png)、[Day 2：2 杯 / 20 Coins](../outputs/phase16/main-populated-report-20261206/screenshots/MainCafe-Day2-540x960.png)。

四张实际 native Game View 截图均已目视核对：日期、两项经营数字、累计 30 Coins 及导航按钮可见。截图中的顶栏为当前 Day 2 Rest；面板可独立查看历史 Day 1，属于预期行为。

## 测试方法与范围

新增 `EconomyInstalledSceneTests.MainRealSalesArchiveAcrossFormalDaysAndNavigateInBothSizes`，复用已批准的 Main runtime 布局 fixture 与测试时钟入口；自动接客关闭后分别请求三位真实顾客，使逐笔对账可复现。只跨过营业与休息的时钟等待，正式 driver、订单、收款和清场过程仍实际执行。新增代码仅在测试 assembly；没有修改生产逻辑或保存 Scene。

实际 P16 PlayMode discovery 由 51 增为 52，旧 fullname 无删除。共享 compact Play 的数量基线由 231 同步为 **232 = 旧范围 180 + P16 52**，selectors 与断言不变；Python CI contract **11/11 PASS**。本轮没有执行新的完整 compact 或云端 CI。[Inventory](../outputs/phase16/main-populated-report-20261206/inventory.json) · [共享测试说明](../Tools/Testing/README.md)。289 个生产 C# 文件与原冻结基线无差异，Main 与 Validation Scene 保存字节不变；本次只修改测试、数量基线与文档。

本记录关闭 **Main 有数据日报与历史导航的 integration 验证缺口**。它不代表真实等待 8 小时营业＋实际排空＋2 小时休息的长跑通过，也不代表真机、挂起恢复、云端 CI 或 merged-main 检查通过。这些项目继续单列，不要求 Owner 重做已确认的 1／2／3 项。
