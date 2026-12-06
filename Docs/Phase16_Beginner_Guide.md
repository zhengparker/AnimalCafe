# Phase 16 Coins 与日报：Beginner Guide

2026-12-06 更新：Owner 已确认 **Main 正常拖动摆放开店、Prepared 时柜台修改退款、自己的观感确认** 三项完成；Main 有数据日报和双尺寸历史导航也已通过真实订单 integration 补测。见 [Owner 验收记录](Phase16_Agent_UI_MT_2026-11-29.md#需要-owner-补测)和 [Main 补测及截图](Phase16_Main_Report_Verification_2026-12-06.md)。下面保留完整步骤供查阅，不需要重做 MT01–09；真实长周期和设备验证仍单列。

## 1. 打开正确的 Unity 项目

1. 在 Unity Hub 用 **Add > Add project from disk** 打开 `E:\Unity\Project\AnimalCafe\.worktrees\phase-16-economy`，选用 Editor **6000.5.5f1**。此路径是 P16 worktree，请用它执行本页所有测试。
2. 等待导入完成。在 **Project** 窗口双击 `Assets/Scenes/Validation/Phase16Economy.unity`。保存自己其他 Scene 的修改后再切换。此 Scene 会自动准备验证布局，Game 窗口的状态卡显示 `Validation | Open 60s / Rest 15s`。
3. 打开 **Window > General > Console**，点 **Clear**。按 Editor 顶部的 **Play**，切到 **Game** 窗口。每项从新一轮 Play 开始，除非步骤明确要求继续上一轮。重新 Play 会重置 Coins 和日报历史，P16 的数据只在当前 session 中有效。
4. 两个 Scene 已安装 P16。若要在退出 Play 后重建接线，菜单分别是 **Tools > AnimalCafe > Phase 16 > Create Economy Validation Scene** 和 **Install Economy in MainCafe**。普通验收直接打开已有 Scene 即可。

## 2. 游戏内要观察什么

- 界面下方可见 `0 Coins` 和 **日报**。Coffee 固定 **10 Coins**。收银完成时自动加 10，顾客取到杯子时计为卖出 1 杯，余额在领取时保持不变。
- 确认真正的装修修改并按 **Done** 时，旧布局中已付且未取的每单退回原付金额。已拿到杯子的顾客保留原交易。只查看装修或取消 Preview 后 **Done** 会继续原订单。
- **日报** 由玩家点击打开。当天业务排空进入 **Rest** 后才有归档。在空历史时会看到 `暂无已归档日报`。有历史时显示 `Day N`、`卖出 N 杯` 和 `收益 N Coins`。收益是当天所有收款减去退款。用 **上一天**、**下一天** 查看历史，按 **关闭** 或 `Esc` 返回。重开显示最近归档日。
- Game 窗口的 **Pause（Ⅱ）** 暂停人物和制作，**1x** 恢复正常，**2x（双三角）** 加速场景动作。营业与休息倒计时继续走现实时间。手工测试用这些 Game 按钮，Editor 顶部的暂停键会暂停整个 Play Mode。[验证 Scene 的日报和按钮位置](../.superpowers/sdd/2026-11-28-phase-16-economy/task6-native-final/Phase16Economy-540x960.png)

## 3. 用验证窗口停在真实阶段

1. 在验证 Scene **Play** 时，打开 **Tools > AnimalCafe > Phase 16 > Acceptance Controls**，把 **P16 Acceptance** 停靠在 Game 窗口旁。菜单只在该 Scene 的 Play 中可用。停靠好后先 **Stop**，保留窗口。MT02、MT03、MT04、MT09 都从新一轮 **Play** 开始，在第一位顾客付款前点一个目标按钮。
2. 工具观察第一位真实生成的顾客并暂缓后续自动接客。**Wait for Working** 等正在制作，**Wait for Prepared** 等已制作、还未送达，**Wait for Ready** 等杯子已可领取。这三项会暂时保持未领取，看到目标阶段后才暂停场景动作。
3. **Wait for Collected Before Exit** 允许原顾客真实取杯，在顾客仍在店里时暂停场景动作。观察窗口的 `已观察`、订单号和余额。若工具提示 `NOT_PROVEN`，例如错过首位顾客的付款前窗口、换了 Scene 或等待超过 120 秒，记录原因，从新一轮 Play 再测。
4. 点击 Game 内 **1x** 可继续场景动作并保持工具的接客限制，以便只核对一笔交易。**Release and Resume** 则释放工具控制并请求 **1x**。请等当前分步骤要求的检查完成再点它。验证工具暂停时，P15 倒计时仍然前进，营业时段过去后也可在 **Closing** 完成原业务。

## 4. 按顺序验收 MT01–MT09

### MT01 正常付款、取杯和离店

1. 新开验证 Scene 的 Play，观察 `0 Coins`。留在 **1x**，看第一位顾客进店到收银台。
2. 收银完成时应变为 `10 Coins`。观察同一位顾客等 Barista 制作送杯、实际拿杯再走出店。每次后来者付款再加 10，取杯这一步的余额应保持不变。
3. 记下首单的 `0 → 10`、取杯时余额和该顾客是否真实离店。若另一位顾客恰好付款，按两个事件分别记录。

### MT02 三种未取餐状态都退 10 Coins

1. 分三次新 Play 操作，分别用 **Wait for Working**、**Wait for Prepared**、**Wait for Ready**。等窗口确认目标并暂停场景。每次开始装修前记下 `10 Coins`，观察目标顾客还没有拿杯。
2. 点 Game 里的 **Decor**。从 **Furniture** 目录选 **Counter Module**，把 Preview 拖到走道外的合法空格，点 **✓** 确认，最后点 **Done**。保留收银台、咖啡机、Pick-up 点及进出路径。如果无法做出合法变更，记录为 `NOT_PROVEN` 后重新准备。
3. HUD 恢复时余额应 `10 → 0 Coins`，原顾客尚未领取的订单退款一次。拍下代表性记录。点 Game 内 **1x**，保留工具的接客限制，待首次 Rest 打开日报，应为 `卖出 0 杯`、`收益 0 Coins`。点击 **Release and Resume** 后确认布局 Ready 并在下一次 **Open** 恢复经营。

### MT03 取杯后装修保留收入

1. 新 Play 立即点 **Wait for Collected Before Exit**。等工具确认，记下 `10 Coins` 和手里有杯、仍在店里的顾客。
2. 按 MT02 的正式装修步骤完成一次合法的真实修改并 **Done**。恢复 HUD 时应仍为 `10 Coins`。
3. 点 Game 内 **1x**，保持工具接客限制。观察同一位顾客继续持杯走出店，记录顾客是否消失、重复出现或丢杯。进入 Rest 后打开日报，应为 `卖出 1 杯`、`收益 10 Coins`。再点 **Release and Resume**。

### MT04 只查看装修与 Cancel Preview

1. 新 Play 用 **Wait for Ready** 等已付款、未领取的第一单。看到 `10 Coins` 后点 **Decor**，只查看，再点 **Done**。余额应为 `10 Coins`，原顾客与订单保留。
2. 原顾客仍未领取时，再进 **Decor**。从 **Furniture** 目录选 **Counter Module** 进入 Preview，按 **×** 取消 Preview，再点 **Done**。观察余额仍为 `10 Coins`，原顾客仍在。
3. 等状态变为 **Closing**，再点 **Release and Resume**，让这轮只核对原顾客一单。观察原顾客正常取杯并真实离开。进入 Rest 后打开日报，应为 `卖出 1 杯`、`收益 10 Coins`。

### MT05 当天归档只显示卖出量和收益

1. 新 Play，开店后点 **日报** 确认 `暂无已归档日报`，再关闭。留在 **1x**，以划线或录屏记下 Day 1 的实际付款、取杯与退款次数。
2. 约 60 秒后进入 **Closing**。等顾客实际离店、员工回原岗位，状态变为 **Rest**。此时日报面板应保持关闭，等你主动打开。
3. 点 **日报**，查看 `Day 1` 的 `卖出 N 杯` 和 `收益 N Coins`。最终卖出数等于实际取杯数，收益等于付款总额减退款总额。例如两次 10 Coins 的付款且都领杯，显示 `卖出 2 杯`、`收益 20 Coins`。截图并记录实际数字。

### MT06 自动跨日和日报历史

1. 新 Play，在 Day 1 日结时保持日报关闭。等 Closing 排空并经过 15 秒 **Rest**，应自动出现 `Day 2 | Open`，余额带入 Day 2。记下跨日前后的读数和随后发生的付款。
2. 再等 Day 2 归档。点击 **日报**，确认默认是 `Day 2`。点 **上一天** 看 `Day 1`，点 **下一天** 返回 `Day 2`，记录两个日期各自的卖出和收益。
3. 停在 `Day 1` 时关闭再重开，应回到最近归档的 Day。翻页和重开时，余额只能随实际经营事件变化。日报保持自己选择的历史日期，除非你主动翻页或重新开启。

### MT07 Pause、2x 与面板开关

1. 在验证 Scene 的 Open 阶段点 **日报** 再点 **关闭**，场景继续以当前速度运行。可以沿用 MT06 的历史留存 session 来重复本项，并测试翻页。
2. 在 Game 窗口点 **Pause（Ⅱ）**。现实等约 5 秒。人物和制作暂停，Open 或 Rest 的倒计时仍减少约 5 秒。打开、翻页、关闭日报，Pause 应一直保持。
3. 点 **1x** 恢复，再点 **2x（双三角）**。人物与制作加快，倒计时仍按现实秒走。重复开关日报，确认速度选择和已记录的付款没有因 UI 操作改变。

### MT08 MainCafe 与横竖窗口

1. 退出 Play，打开 `Assets/Scenes/MainCafe.unity` 后 Play。点 **Decor**，从正常目录建立有效布局。如果起始布局还没准备好，可用收银支撑柜和 Cash Register `(1,5)` 朝向 `0°`，咖啡机支撑柜和 Coffee Machine `(4,6)`，Pick-up 支撑柜 `(6,6)` 并设为 Pick-up Point。每件点 **✓**，最后 **Done**。看 CR、CM、Pick-up 准备齐全且顾客自动入店。[P15 摆放步骤](Phase15_Beginner_Guide.md#1-main-的玩家界面和正常开店)
2. Game 窗口左上方的尺寸下拉菜单选择或添加 **960×540** 与 **540×960** Fixed Resolution。各用一次 **日报** 和 **关闭**，检查余额、按钮、文字与 HUD 是否可读可点。保持日报打开，在面板底板内点击、短拖、滚轮滚动，镜头和世界选取应保持；在面板外的空白场景内滚动，或关闭日报后滚动，镜头应正常缩放。若镜头已经到缩放上限，试反向滚动。
3. Main 的正式营业为现实 **8 小时**，清场后休息 **2 小时**。本次若没有等到 Main 自身归档，记录 Main 有数据时的文字和日期导航 `NOT_PROVEN`。另在验证 Scene 得到两个短周期归档后，以同样的两个分辨率读出两项数字并实际点击日期按钮，单独记下验证 Scene 的结果。

### MT09 送杯进入真实 Blocked 后恢复

1. 新 Play 后立即点 **Block One Delivery**。等第一位顾客已付款，并等窗口确认 Barista 的真实送杯任务到达 `Blocked`。观察 `10 Coins`、顾客还未取杯。若工具未捕获真实路线，记录 `NOT_PROVEN`。
2. 在 Blocked 状态继续观察，直到营业进入 **Closing**。顾客尚未取杯、余额保持 `10 Coins`，状态继续显示未排空；此时还没有 Day 1 的归档。
3. 在 **1x** 下按工具的 **Resume Blocked Flow**。观察原顾客收到并拿取同一单、实际离开，员工完成返岗。进入 Rest 后打开日报，应出现 `卖出 1 杯`、`收益 10 Coins`，余额仍为 `10 Coins`。完成这项观察后，再点 **Release and Resume** 恢复自动接客。

若提前点了 **Release and Resume**，窗口可能提示 `Barista 仍为 Blocked`。在 **Hierarchy** 搜 `t:CafeLoopValidationController`，选中后打开 **Inspector** 里该组件右上角菜单，选择 **P14 > Resume Blocked Flow**。观察原订单继续服务。若已恢复自动接客并有新单，重新 Play 完成单笔对账。

## 5. 记录本次结果

每项记 `日期 / 执行者 / MT 编号 / Scene / PASS、FAIL 或 NOT_PROVEN / 观察值 / 新增 Console error`。MT02 的三个阶段、MT04 的两种路径、MT08 的两种尺寸各自记结果。失败时展开 Console 的首条相关 error，加上操作步骤和画面。保留一张正常日报和一组退款前后的截图。完成后退出 Play。

验收状态与自动化证据见 [Phase 16 Validation Report](Phase16_Validation_Report.md)。
