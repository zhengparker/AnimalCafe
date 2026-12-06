using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Core.Time;
using AnimalCafe.Customers;
using AnimalCafe.Employees;
using AnimalCafe.Navigation;
using AnimalCafe.Orders;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AnimalCafe.EditorTools.Phase16
{
    // Editor-only. Observe canonical events and use the original gameplay controls.
    // 验收窗口只观察真实订单，通过原有暂停、领取和导航入口控制阶段。
    public sealed class Phase16AcceptanceRecorder : EditorWindow
    {
        const string Menu = Phase16EconomySceneSetup.Menu + "Acceptance Controls";
        enum Target { None, Working, Prepared, Ready, Collected, CancelDelivery, ObserveBlocked }

        CafeLoopController loop;
        CustomerFlowController customers;
        EmployeeFlowController staff;
        NavigationWorld world;
        PickupCupDisplay cups;
        GameTimeService time;
        Scene sessionScene;
        bool controlsArmed;
        Target waiting;
        string visit, status = "请在新的验证 Play 中选择目标，等待一位真实顾客。";
        bool originalAuto, originalHold, assignedAuto, assignedHold, observedBlocked, ownsPause;
        GameSpeed previousSpeed;
        int speedVersion;
        long epoch;
        double started;
        CafeOrderKey? blockedOrder;
        static readonly FieldInfo ActiveRequests = typeof(NavigationService).GetField("byActor", BindingFlags.NonPublic | BindingFlags.Instance);

        [MenuItem(Menu, true)]
        static bool Available() => EditorApplication.isPlaying &&
            SceneManager.GetActiveScene().path == Phase16EconomySceneSetup.ScenePath;

        [MenuItem(Menu)]
        static void Open()
        {
            if (Available()) GetWindow<Phase16AcceptanceRecorder>("P16 Acceptance");
        }

        void OnGUI()
        {
            if (!Available())
            {
                EditorGUILayout.HelpBox(status.StartsWith("NOT_PROVEN", StringComparison.Ordinal) ? status :
                    "仅在 Phase16Economy 验证 Scene 的 Play 中可用。", MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox(status, MessageType.Info);
            using (new EditorGUI.DisabledScope(controlsArmed))
            {
                if (GUILayout.Button("Wait for Working")) WaitForWorking();
                if (GUILayout.Button("Wait for Prepared")) WaitForPrepared();
                if (GUILayout.Button("Wait for Ready")) WaitForReady();
                if (GUILayout.Button("Wait for Collected Before Exit")) WaitForCollectedBeforeExit();
                if (GUILayout.Button("Block One Delivery")) BlockOneDelivery();
            }
            using (new EditorGUI.DisabledScope(!observedBlocked))
                if (GUILayout.Button("Resume Blocked Flow")) ResumeBlockedFlow();
            using (new EditorGUI.DisabledScope(!controlsArmed))
                if (GUILayout.Button("Release and Resume")) ReleaseAndResume();
        }

        public void WaitForWorking() => Arm(Target.Working);
        public void WaitForPrepared() => Arm(Target.Prepared);
        public void WaitForReady() => Arm(Target.Ready);
        public void WaitForCollectedBeforeExit() => Arm(Target.Collected);
        public void BlockOneDelivery() => Arm(Target.CancelDelivery);

        void Arm(Target target)
        {
            if (!Available() || controlsArmed) return;
            var scene = SceneManager.GetActiveScene();
            var owner = Find<CafeLoopController>(scene);
            var flow = Find<CustomerFlowController>(scene);
            var day = Find<BusinessDayController>(scene);
            if (owner == null || !owner.isActiveAndEnabled || owner.Economy == null || owner.Economy.HasHistory ||
                day == null || !day.IsValidationMode || flow == null || flow.Snapshot.Count > 1)
            {
                status = "NOT_PROVEN：请从新 Play 开始，首位顾客付款前选择目标。";
                return;
            }
            staff = Find<EmployeeFlowController>(scene);
            time = Find<GameTimeService>(scene);
            world = Find<NavigationWorld>(scene);
            cups = Find<PickupCupDisplay>(scene);
            if (staff == null || time == null || world == null || cups == null)
            {
                status = "NOT_PROVEN：当前 Scene 缺少员工、时间、导航或桌杯绑定。";
                return;
            }
            controlsArmed = true;
            sessionScene = scene;
            loop = owner;
            customers = flow;
            originalAuto = flow.AutoSpawn;
            originalHold = loop.HoldCollection;
            epoch = owner.Snapshot.Epoch;
            visit = null;
            waiting = target;
            started = EditorApplication.timeSinceStartup;
            loop.HoldCollection = assignedHold = target != Target.Collected;
            flow.AutoSpawn = assignedAuto = flow.Snapshot.Count == 0;
            loop.SnapshotChanged += Observe;
            EditorApplication.update += CheckSession;
            status = "等待 " + target + "，尚未观察到对应的付款、制作或领取事实。";
            Observe(loop.Snapshot);
        }

        static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).SingleOrDefault();

        void Observe(CafeLoopSnapshot snapshot)
        {
            if (waiting == Target.None) return;
            CheckSession();
            if (!controlsArmed) return;
            if (snapshot.Epoch != epoch)
            {
                Fail("等待期间布局已变化。");
                return;
            }
            var visits = customers.Snapshot;
            if (visits.Count > 1) { Fail("出现多个顾客，无法隔离这笔交易。"); return; }
            if (visit == null && visits.Count == 1)
            {
                visit = visits[0].VisitId;
                customers.AutoSpawn = assignedAuto = false;
            }
            if (visit == null) return;
            if (!visits.Any(v => v.VisitId == visit)) { Fail("目标顾客已离开。"); return; }
            if (!snapshot.PaidVisitIds.Contains(visit)) return;

            var order = snapshot.Orders.FirstOrDefault(o => o.Value.CustomerId == visit);
            if (order.Key.SessionId == null) return;
            var member = staff.Snapshot.FirstOrDefault(e => e.Role == EmployeeRole.Barista);
            var checkpoint = snapshot.Employees.FirstOrDefault(c => c.Role == EmployeeRole.Barista && c.Order.HasValue && c.Order.Value.Equals(order.Key));
            bool preparing = order.Value.State == OrderState.Preparing && checkpoint.Order.HasValue;
            bool prepared = preparing && checkpoint.Stage == CafeWorkStage.Prepared && member.State == EmployeeState.CarryingToPickUp &&
                !snapshot.Delivery.Any(d => d.Key.Equals(order.Key)) && HoldsCup(member.ActorId, "EmployeeHeldCup");
            switch (waiting)
            {
                case Target.Working:
                    if (preparing && member.State == EmployeeState.Working && checkpoint.Stage == CafeWorkStage.Working &&
                        checkpoint.RemainingWorkSeconds > 0) PauseObserved(order.Key);
                    break;
                case Target.Prepared:
                    if (prepared) PauseObserved(order.Key);
                    break;
                case Target.Ready:
                    if (order.Value.State == OrderState.ReadyForPickup && snapshot.Delivery.Any(d => d.Key.Equals(order.Key)) &&
                        cups.VisibleOrders.TryGetValue(order.Key, out var cup) && cup != null && cup.activeInHierarchy)
                        PauseObserved(order.Key);
                    break;
                case Target.Collected:
                    if (order.Value.State == OrderState.Completed && snapshot.CollectedExitVisitIds.Contains(visit) &&
                        customers.CafeSnapshot.Any(v => v.VisitId == visit && !v.ExitArrived) && HoldsCup(visit, "CustomerHeldCup"))
                        PauseObserved(order.Key);
                    break;
                case Target.CancelDelivery:
                    if (!prepared) break;
                    // NavigationService exposes Cancel(id). Read the active ID for this actual actor only.
                    // 只读取此 Barista 的真实请求 ID，取消和恢复均走原入口。
                    var requests = ActiveRequests?.GetValue(world.Service) as IDictionary;
                    if (requests == null) { Fail("无法读取原生导航请求。"); break; }
                    var active = requests[member.ActorId];
                    if (active == null) break;
                    if (!(active.GetType().GetField("Id")?.GetValue(active) is long id) || id <= 0)
                    { Fail("当前导航请求没有有效 ID。"); break; }
                    waiting = Target.ObserveBlocked;
                    blockedOrder = order.Key;
                    if (!world.Service.Cancel(id)) Fail("原生导航拒绝取消该请求。");
                    break;
                case Target.ObserveBlocked:
                    if (blockedOrder.Equals(order.Key) && member.State == EmployeeState.Blocked && preparing &&
                        checkpoint.Stage == CafeWorkStage.Prepared)
                    {
                        observedBlocked = true;
                        waiting = Target.None;
                        status = $"已观察到真实 Blocked：{visit}，订单 {order.Key.OrderId}。手动选择 Resume Blocked Flow 恢复。";
                        RepaintIfVisible();
                    }
                    break;
            }
        }

        bool HoldsCup(string actorId, string name)
        {
            var actor = world.RegisteredActors.FirstOrDefault(a => a.ActorId == actorId);
            return actor != null && actor.GetComponentsInChildren<Transform>().Any(t => t.name == name);
        }

        void PauseObserved(CafeOrderKey order)
        {
            var observed = waiting;
            waiting = Target.None;
            previousSpeed = time.CurrentSpeed;
            speedVersion = time.ExplicitChoiceVersion;
            ownsPause = previousSpeed != GameSpeed.Paused && time.TrySetAutomaticSpeed(GameSpeed.Paused);
            status = $"已观察 {observed}：{visit}，订单 {order.OrderId}，余额 {loop.Economy.Snapshot.Balance} Coins。Scene 已暂停；营业时钟继续。";
            RepaintIfVisible();
        }

        bool OriginalDeliveryIsBlocked() => blockedOrder.HasValue && loop.Snapshot.Orders.ContainsKey(blockedOrder.Value) &&
            staff.Snapshot.Any(e => e.Role == EmployeeRole.Barista && e.State == EmployeeState.Blocked);

        public void ResumeBlockedFlow()
        {
            CheckSession();
            if (!controlsArmed || !observedBlocked) return;
            if (!OriginalDeliveryIsBlocked())
            { Fail("原订单或受阻员工已变化。"); return; }
            if (time.CurrentSpeed == GameSpeed.Paused || time.IsResumeBlocked)
            {
                status = "请先退出装修并恢复 Scene 速度。 " + time.ResumeBlockReason;
                return;
            }
            observedBlocked = false;
            loop.HoldCollection = assignedHold = false;
            loop.ResumeBlockedFlow();
            status = "已请求原受阻流程恢复，等待原订单送达、领取和真实离店。";
            RepaintIfVisible();
        }

        public void ReleaseAndResume()
        {
            CheckSession();
            if (!controlsArmed) return;
            var clock = time;
            var stillBlocked = observedBlocked && OriginalDeliveryIsBlocked();
            Release(false);
            status = clock.TrySetSpeed(GameSpeed.Normal) ? "已释放验证控制，Scene 为 1x。" : "验证控制已释放。 " + clock.ResumeBlockReason;
            if (stillBlocked)
                status += " Barista 仍为 Blocked。在 Inspector 的 CafeLoopValidationController 组件菜单选择 P14/Resume Blocked Flow 恢复原订单。";
        }

        void Fail(string reason)
        {
            status = "NOT_PROVEN：" + reason;
            Release(true);
            RepaintIfVisible();
        }

        // SnapshotChanged can stop when the owner is disabled or its Scene is unloaded.
        // 仅在窗口持有验收控制时独立检查原 Scene 实例，不依赖旧 owner 再发通知。
        void CheckSession()
        {
            if (!controlsArmed) return;
            if (!Available() || SceneManager.GetActiveScene() != sessionScene || loop == null ||
                !loop.isActiveAndEnabled || loop.gameObject.scene != sessionScene || loop.Economy == null ||
                customers == null || time == null || staff == null || world == null || cups == null)
            {
                Fail("原验证 Scene 已切换、卸载，或原经营组件已停用。");
                return;
            }
            if (waiting != Target.None && EditorApplication.timeSinceStartup - started > 120)
                Fail("等待目标超过 120 秒。");
        }

        void OnDisable() => Release(true);

        void Release(bool restoreSpeed)
        {
            if (!controlsArmed) return;
            controlsArmed = false;
            EditorApplication.update -= CheckSession;
            waiting = Target.None;
            if (loop != null)
            {
                loop.SnapshotChanged -= Observe;
                if (loop.HoldCollection == assignedHold) loop.HoldCollection = originalHold;
            }
            if (customers != null && customers.AutoSpawn == assignedAuto) customers.AutoSpawn = originalAuto;
            if (restoreSpeed && ownsPause && time != null && time.CurrentSpeed == GameSpeed.Paused &&
                time.ExplicitChoiceVersion == speedVersion) time.TrySetAutomaticSpeed(previousSpeed);
            loop = null;
            customers = null;
            time = null;
            staff = null;
            world = null;
            cups = null;
            observedBlocked = ownsPause = false;
            blockedOrder = null;
        }

        void RepaintIfVisible()
        {
            if (!Application.isBatchMode) Repaint();
        }
    }
}
