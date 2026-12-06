#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Content;
using AnimalCafe.Core.Time;
using AnimalCafe.Customers;
using AnimalCafe.Decoration;
using AnimalCafe.Economy;
using AnimalCafe.Employees;
using AnimalCafe.Layout;
using AnimalCafe.Navigation;
using AnimalCafe.Orders;
using AnimalCafe.Tests.PlayMode.EditorSceneLoading;
using AnimalCafe.Tests.PlayMode.Phase14;
using AnimalCafe.Tests.PlayMode.Phase15;
using AnimalCafe.UI.Components;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AnimalCafe.Tests.PlayMode.Phase16
{
    public sealed class EconomyInstalledSceneTests
    {
        const string Main = "Assets/Scenes/MainCafe.unity";
        const string Validation = "Assets/Scenes/Validation/Phase16Economy.unity";
        Scene scene, extraScene;
        float capture, scale;
        UnityEngine.InputSystem.InputActionAsset[] inputs;
        CafeLoopController loop;
        CustomerFlowController flow;
        GameTimeService time;
        EditorWindow window;

        [SetUp] public void SetClock()
        {
            capture = Time.captureDeltaTime;
            scale = Time.timeScale;
            Time.captureDeltaTime = 1f / 60;
        }

        IEnumerator Load(string path)
        {
            scene = EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            inputs = Phase8SceneInputTestCleanup.CaptureAssets(scene);
            loop = Find<CafeLoopController>();
            flow = Find<CustomerFlowController>();
            flow.AutoSpawn = false;
            time = Find<GameTimeService>();
            yield return BusinessDayMainSceneTests.SettleHud();
            Assert.That(loop.Economy, Is.Not.Null, "Serialized Scene must opt in to its own ledger.");
            Assert.That(Ref<Text>(Find<EconomyStatusView>(), "balanceText").text, Is.EqualTo("0 Coins"));
        }

        [UnityTearDown] public IEnumerator Unload()
        {
            if (window != null) Object.DestroyImmediate(window);
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("P16 installed Scene cleanup"));
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            if (extraScene.IsValid() && extraScene.isLoaded) yield return SceneManager.UnloadSceneAsync(extraScene);
            Phase8SceneInputTestCleanup.DisposeReleasedAssets(inputs ?? Array.Empty<UnityEngine.InputSystem.InputActionAsset>());
            Time.captureDeltaTime = capture;
            Time.timeScale = scale;
        }

        [UnityTest] public IEnumerator MainRejectsUnreadyThenShowsActualCoffeePayment()
        {
            yield return Load(Main);
            Assert.That(flow.TrySpawn(), Is.False);
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            Assert.That(loop.Economy.Snapshot.NetRevenue, Is.Zero);
            yield return RepairMainLayout();
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "cashier paid for Coffee");
            Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(10));
            Assert.That(Ref<Text>(Find<EconomyStatusView>(), "balanceText").text, Is.EqualTo("10 Coins"));
        }

        [UnityTest]
        public IEnumerator MainRealSalesArchiveAcrossFormalDaysAndNavigateInBothSizes()
        {
            yield return Load(Main);
            var day = Find<BusinessDayController>();
            var serializedDay = new SerializedObject(day);
            Assert.That(serializedDay.FindProperty("openSeconds").doubleValue, Is.EqualTo(28800));
            Assert.That(serializedDay.FindProperty("restSeconds").doubleValue, Is.EqualTo(7200));
            Assert.That(day.IsValidationMode, Is.False);
            yield return RepairMainLayout();

            var report = Find<DailyReportView>();
            var open = Ref<Button>(report, "openButton");
            var previous = Ref<Button>(report, "previousButton");
            var next = Ref<Button>(report, "nextButton");
            var close = Ref<Button>(report, "closeButton");
            var panel = Ref<GameObject>(report, "panel");
            var balance = Ref<Text>(Find<EconomyStatusView>(), "balanceText");
            var originalClock = CafeLoopRuntimeProof.Field<Func<double>>(day, "readNow");
            var now = Time.realtimeSinceStartupAsDouble;
            CafeLoopRuntimeProof.Set(day, "readNow", (Func<double>)(() => now));
            try
            {
                var totalPayments = 0;
                for (var dayNumber = 1; dayNumber <= 2; dayNumber++)
                {
                    Assert.That(day.Snapshot.DayNumber, Is.EqualTo(dayNumber));
                    Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Open));
                    Assert.That(loop.Economy.Snapshot.SoldCount, Is.Zero);
                    for (var order = 1; order <= dayNumber; order++)
                    {
                        yield return Spawn();
                        totalPayments++;
                        yield return Until(() => loop.Snapshot.PaidVisitIds.Count == totalPayments, "real Main payment");
                        Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(totalPayments * 10));
                        Assert.That(loop.Economy.Snapshot.SoldCount, Is.EqualTo(order - 1));
                        if (order == dayNumber)
                        {
                            // Skip only the wait; Closing must still serve and drain the real final customer.
                            // 只跨过时钟等待，最后一单仍须真实取杯、离店和员工返岗，不能直接归档。
                            now += day.Snapshot.RemainingSeconds + 1;
                            yield return Until(() => day.Snapshot.Phase == BusinessDayPhase.Closing, "Main Closing with a paid live order");
                            Assert.That(loop.Economy.Reports.Count, Is.EqualTo(dayNumber - 1));
                            Assert.That(loop.GetDrainSnapshot().IsDrained, Is.False);
                        }
                        yield return Until(() => loop.GetDrainSnapshot().IsDrained, "Main customer exits and employees return");
                        Assert.That(loop.Economy.Snapshot.SoldCount, Is.EqualTo(order));
                        Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(totalPayments * 10), "Collection must not pay twice.");
                    }
                    yield return Until(() => loop.Economy.Reports.Count == dayNumber, "Main real drain archives its day");
                    Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Rest));
                    Assert.That(day.Snapshot.LastClosedDay.EndKind, Is.EqualTo(BusinessDayEndKind.CompletedDrain));
                    Assert.That(panel.activeSelf, Is.False, "Archiving must not open the report.");
                    var archived = loop.Economy.Reports[dayNumber - 1];
                    Assert.That(archived.DayNumber, Is.EqualTo(dayNumber));
                    Assert.That(archived.SoldCount, Is.EqualTo(dayNumber));
                    Assert.That(archived.NetRevenue, Is.EqualTo(dayNumber * 10));
                    TestContext.WriteLine($"MAIN_ARCHIVE Day {archived.DayNumber}: sold={archived.SoldCount}, revenue={archived.NetRevenue}, balance={loop.Economy.Snapshot.Balance}, realDrain={loop.GetDrainSnapshot().IsDrained}");
                    if (dayNumber == 1)
                    {
                        now += day.Snapshot.RemainingSeconds + 1;
                        yield return Until(() => day.Snapshot.DayNumber == 2 && day.Snapshot.Phase == BusinessDayPhase.Open, "Main automatically opens Day 2 without reading Day 1");
                        Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(10));
                    }
                }

                var output = Environment.GetEnvironmentVariable("ANIMALCAFE_P16_CAPTURE_DIR");
                using var gameView = !string.IsNullOrEmpty(output) && !Application.isBatchMode ? new P8RReferenceLayoutTests.RealGameViewSize() : null;
                using var screen = gameView == null ? new P8RReferenceLayoutTests.NativeScreenSize() : null;
                foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(540, 960) })
                {
                    if (gameView != null) gameView.Resize(size); else screen.Resize(size);
                    open.onClick.Invoke();
                    yield return BusinessDayMainSceneTests.SettleHud();
                    Assert.That(new Vector2Int(Screen.width, Screen.height), Is.EqualTo(size));
                    AssertReport(2, 2, 20);
                    Assert.That(previous.interactable, Is.True);
                    Assert.That(next.interactable, Is.False);
                    yield return Capture(2, size);
                    previous.onClick.Invoke();
                    AssertReport(1, 1, 10);
                    Assert.That(previous.interactable, Is.False);
                    Assert.That(next.interactable, Is.True);
                    yield return Capture(1, size);
                    next.onClick.Invoke();
                    AssertReport(2, 2, 20);
                    previous.onClick.Invoke();
                    close.onClick.Invoke();
                    Assert.That(panel.activeSelf, Is.False);
                    open.onClick.Invoke();
                    AssertReport(2, 2, 20);
                    close.onClick.Invoke();
                    Assert.That(balance.text, Is.EqualTo("30 Coins"));
                    Assert.That(loop.Economy.Reports.Count, Is.EqualTo(2));
                }

                void AssertReport(int number, int sold, int revenue)
                {
                    Assert.That(panel.activeSelf, Is.True);
                    Assert.That(Ref<Text>(report, "dayText").text, Is.EqualTo($"Day {number}"));
                    Assert.That(Ref<Text>(report, "soldText").text, Is.EqualTo($"卖出 {sold} 杯"));
                    Assert.That(Ref<Text>(report, "revenueText").text, Is.EqualTo($"收益 {revenue} Coins"));
                    Assert.That(balance.text, Is.EqualTo("30 Coins"));
                    Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(30));
                    Assert.That(day.Snapshot.DayNumber, Is.EqualTo(2));
                    TestContext.WriteLine($"MAIN_UI {Screen.width}x{Screen.height}: Day {number}, sold={sold}, revenue={revenue}, balance={balance.text}");
                }

                IEnumerator Capture(int number, Vector2Int size)
                {
                    if (string.IsNullOrEmpty(output)) yield break;
                    var deadline = Time.realtimeSinceStartup + 45;
                    while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(ShaderUtil.anythingCompiling, Is.False);
                    for (var frame = 0; frame < 6; frame++) yield return null;
                    var file = Path.Combine(output, $"MainCafe-Day{number}-{size.x}x{size.y}.png");
                    Assert.That(File.Exists(file), Is.False, "Keep each capture run in its own directory.");
                    ScreenCapture.CaptureScreenshot(file);
                    deadline = Time.realtimeSinceStartup + 12;
                    while (!File.Exists(file) && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(File.Exists(file), Is.True, file);
                }
            }
            finally
            {
                // Resume a monotonic clock until UnityTearDown unloads this test-only Scene instance.
                // 清理前恢复时钟流动，不能跳回较早的实时时刻；随后由 fixture 卸载整个运行 Scene。
                var realAtCleanup = originalClock();
                var simulatedAtCleanup = now;
                CafeLoopRuntimeProof.Set(day, "readNow", (Func<double>)(() =>
                    simulatedAtCleanup + Math.Max(0, originalClock() - realAtCleanup)));
            }
        }

        IEnumerator RepairMainLayout()
        {
            var layout = Find<CafeLayoutRuntime>();
            Assert.That(layout.CurrentReadiness.CanOpenForBusiness, Is.False);
            var decor = Find<DecorationModeController>();
            var support = layout.Layout.FurnitureInstances.Single();
            var catalog = Ref<FurnitureContentCatalog>(decor, "contentCatalog");
            var slot = catalog.BuildSurfaceSlotCatalog(layout.Layout.GridSettings).GetForSupport(support.DefinitionId).First().SlotId;
            const string machine = "16000000000000000000000000000002";
            const string pickup = "16000000000000000000000000000003";
            Assert.That(layout.Layout.MoveFurniture(support.InstanceId, new GridPosition(1, 5)).Succeeded, Is.True);
            Assert.That(layout.Layout.PlaceFurniture(FurnitureInstance.Restore(machine, support.DefinitionId, new GridPosition(4, 6), FurnitureRotation.Degrees0)).Succeeded, Is.True);
            Assert.That(layout.Layout.PlaceFurniture(FurnitureInstance.Restore(pickup, support.DefinitionId, new GridPosition(6, 6), FurnitureRotation.Degrees0)).Succeeded, Is.True);
            Assert.That(layout.FunctionalSurfaceLayout.PlaceMounted(new SurfaceMountedInstance("16000000000000000000000000000004", "equipment.cash-register.01", new SurfaceSlotAddress(support.InstanceId, slot), FurnitureRotation.Degrees0)).Succeeded, Is.True);
            Assert.That(layout.FunctionalSurfaceLayout.PlaceMounted(new SurfaceMountedInstance("16000000000000000000000000000005", "equipment.coffee-machine.01", new SurfaceSlotAddress(machine, slot), FurnitureRotation.Degrees0)).Succeeded, Is.True);
            Assert.That(layout.FunctionalSurfaceLayout.PlacePickUp(new PickUpPointInstance("16000000000000000000000000000006", new SurfaceSlotAddress(pickup, slot))).Succeeded, Is.True);
            decor.RefreshConfirmedNavigationPresentation();
            Find<NavigationDecorationBridge>().ResumeAfterRepair();
            yield return null;
            Assert.That(time.TrySetSpeed(GameSpeed.Normal), Is.True, time.ResumeBlockReason);
        }

        [UnityTest] public IEnumerator MainReportFitsPortraitAndLandscape() => CheckGeometry(Main);
        [UnityTest] public IEnumerator ValidationReportFitsPortraitAndLandscape() => CheckGeometry(Validation);

        IEnumerator CheckGeometry(string path)
        {
            yield return Load(path);
            var report = Find<DailyReportView>();
            var open = Ref<Button>(report, "openButton");
            var panel = Ref<GameObject>(report, "panel");
            Assert.That(panel.activeSelf, Is.False);
            if (path == Main) yield return RepairMainLayout();
            var staff = Find<EmployeeFlowController>();
            yield return Until(() => loop.CanProgress && staff.Snapshot.Count == 2 && staff.Snapshot.All(s => s.State == EmployeeState.Idle), "ready empty cafe");
            // Advance only the test clock. The installed driver still checks real drain and archives the report.
            var day = Find<BusinessDayController>();
            var dayDeadline = Time.realtimeSinceStartupAsDouble + day.Snapshot.RemainingSeconds + 1;
            CafeLoopRuntimeProof.Set(day, "readNow", (Func<double>)(() => dayDeadline));
            yield return Until(() => loop.Economy.Reports.Count == 1, "real empty cafe drain and report");
            var output = Environment.GetEnvironmentVariable("ANIMALCAFE_P16_CAPTURE_DIR");
            using var gameView = !string.IsNullOrEmpty(output) && !Application.isBatchMode ? new P8RReferenceLayoutTests.RealGameViewSize() : null;
            using var screen = gameView == null ? new P8RReferenceLayoutTests.NativeScreenSize() : null;
            foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(540, 960) })
            {
                if (gameView != null) gameView.Resize(size); else screen.Resize(size);
                open.onClick.Invoke();
                yield return BusinessDayMainSceneTests.SettleHud();
                Assert.That(new Vector2Int(Screen.width, Screen.height), Is.EqualTo(size));
                var safe = BusinessDayMainSceneTests.ScreenBox((RectTransform)report.GetComponentInParent<SafeAreaContainer>().transform);
                var panelBox = Box(panel.transform);
                var cycleLabel = Ref<Text>(Find<BusinessDayStatusView>(), "status");
                var cycleBox = Box(cycleLabel.transform.parent);
                Assert.That(panelBox.Overlaps(cycleBox), Is.False, $"Report {panelBox} overlaps the business-day card {cycleBox} at {size}");
                Assert.That(panelBox.Overlaps(Box(open.transform)), Is.False);
                Assert.That(Ref<Text>(report, "soldText").text, Is.EqualTo("卖出 0 杯"));
                Assert.That(Ref<Text>(report, "revenueText").text, Is.EqualTo("收益 0 Coins"));
                foreach (var graphic in panel.GetComponentsInChildren<Graphic>().Concat(new Graphic[] { open.image, Ref<Text>(Find<EconomyStatusView>(), "balanceText") }))
                {
                    var box = Box(graphic.transform);
                    Assert.That(box.width * box.height, Is.GreaterThan(0), graphic.name);
                    Assert.That(safe.Contains(box.min) && safe.Contains(box.max), Is.True, graphic.name + " " + box + " / " + safe);
                    if (graphic is Text text)
                    {
                        Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1), text.text);
                        Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 1), text.text);
                    }
                }
                AssertHit(open.transform, open.transform);
                AssertHit(Ref<Text>(report, "dayText").transform, panel.transform);
                var close = Ref<Button>(report, "closeButton");
                AssertHit(close.transform, close.transform);
                if (!string.IsNullOrEmpty(output))
                {
                    var deadline = Time.realtimeSinceStartup + 45;
                    while (ShaderUtil.anythingCompiling && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(ShaderUtil.anythingCompiling, Is.False, "Native capture waits for shader compilation");
                    for (int frame = 0; frame < 6; frame++) yield return null;
                    var camera = UnityEngine.Camera.main;
                    var renderers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>()).ToArray();
                    TestContext.WriteLine($"Native {scene.name} {size}: Camera={camera.name}, position={camera.transform.position}, mask={camera.cullingMask}, active renderers={renderers.Length}, visible={renderers.Count(r => r.isVisible)}, supports={Find<CafeLayoutRuntime>().Layout.FurnitureInstances.Count}.");
                    var file = Path.Combine(output, scene.name + "-" + size.x + "x" + size.y + ".png");
                    Assert.That(File.Exists(file), Is.False, "Capture requires a fresh output directory.");
                    ScreenCapture.CaptureScreenshot(file);
                    deadline = Time.realtimeSinceStartup + 12;
                    while (!File.Exists(file) && Time.realtimeSinceStartup < deadline) yield return null;
                    Assert.That(File.Exists(file), Is.True, file);
                }
                close.onClick.Invoke();
            }
            open.onClick.Invoke();
            var decoration = Find<DecorationModeController>();
            decoration.EnterDecorationMode();
            yield return BusinessDayMainSceneTests.SettleHud();
            Assert.That(open.gameObject.activeInHierarchy, Is.False);
            decoration.ExitDecorationMode();
            yield return BusinessDayMainSceneTests.SettleHud();
            Assert.That(open.gameObject.activeInHierarchy, Is.True);
            Assert.That(panel.activeSelf, Is.False);
        }

        [UnityTest] public IEnumerator AcceptancePausesAtWorking() => CheckStage("WaitForWorking", OrderState.Preparing);
        [UnityTest] public IEnumerator AcceptancePausesAtPrepared() => CheckStage("WaitForPrepared", OrderState.Preparing);
        [UnityTest] public IEnumerator AcceptancePausesAtReady() => CheckStage("WaitForReady", OrderState.ReadyForPickup);
        [UnityTest] public IEnumerator AcceptancePausesAfterCollectionBeforeExit() => CheckStage("WaitForCollectedBeforeExit", OrderState.Completed);
        [UnityTest] public IEnumerator AcceptanceBlocksAndExplicitlyResumesOriginalDelivery() => CheckStage("BlockOneDelivery", OrderState.Preparing);

        [UnityTest]
        public IEnumerator ReleasingBlockedControlsIdentifiesTheManualRecoveryRoute()
        {
            yield return Load(Validation);
            yield return Spawn();
            OpenControls();
            Invoke("BlockOneDelivery");
            var staff = Find<EmployeeFlowController>();
            EmployeeState State() => staff.Snapshot.Single(member => member.Role == EmployeeRole.Barista).State;
            yield return Until(() => State() == EmployeeState.Blocked && Status().Contains("Resume Blocked Flow"),
                "the original native cancellation is observed");
            var key = loop.Snapshot.Orders.Keys.Single();

            Invoke("ReleaseAndResume");
            for (var frame = 0; frame < 30; frame++) yield return null;
            Assert.That(State(), Is.EqualTo(EmployeeState.Blocked));
            Assert.That(loop.Snapshot.Orders[key].State, Is.EqualTo(OrderState.Preparing));
            Assert.That(loop.Economy.Snapshot.SoldCount, Is.Zero);
            Assert.That(Status(), Does.Contain("Blocked"));
            Assert.That(Status(), Does.Contain("CafeLoopValidationController"));
            Assert.That(Status(), Does.Contain("P14/Resume Blocked Flow"));

            Find<CafeLoopValidationController>().ResumeBlockedFlow();
            yield return Until(() => loop.Snapshot.Orders[key].State == OrderState.Completed,
                "the advertised P14 action recovers the original order");
        }

        IEnumerator CheckStage(string command, OrderState expected)
        {
            yield return Load(Validation);
            yield return Spawn();
            OpenControls();
            Invoke(command);
            var staff = Find<EmployeeFlowController>();
            EmployeeState State() => staff.Snapshot.Single(s => s.Role == EmployeeRole.Barista).State;
            if (command == "BlockOneDelivery")
            {
                yield return Until(() => State() == EmployeeState.Blocked, "actual cancelled native delivery");
                for (int frame = 0; frame < 30; frame++) yield return null;
                Assert.That(State(), Is.EqualTo(EmployeeState.Blocked));
                var key = loop.Snapshot.Orders.Keys.Single();
                Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(10));
                Invoke("ResumeBlockedFlow");
                yield return Until(() => loop.Snapshot.Orders[key].State == OrderState.Completed, "original paid order collected after explicit recovery");
                Assert.That(loop.Economy.Snapshot.SoldCount, Is.EqualTo(1));
                Assert.That(loop.Economy.Snapshot.NetRevenue, Is.EqualTo(10));
                yield break;
            }
            yield return Until(() => time.CurrentSpeed == GameSpeed.Paused, "observed " + command);
            var order = loop.Snapshot.Orders.Single();
            Assert.That(order.Value.State, Is.EqualTo(expected));
            Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(10));
            if (command == "WaitForWorking") Assert.That(State(), Is.EqualTo(EmployeeState.Working));
            if (command == "WaitForPrepared") Assert.That(State(), Is.EqualTo(EmployeeState.CarryingToPickUp));
            if (command == "WaitForReady") Assert.That(Find<PickupCupDisplay>().VisibleOrders.ContainsKey(order.Key), Is.True);
            if (command == "WaitForCollectedBeforeExit")
            {
                Assert.That(loop.Snapshot.CollectedExitVisitIds, Does.Contain(order.Value.CustomerId));
                Assert.That(flow.CafeSnapshot.Single(v => v.VisitId == order.Value.CustomerId).ExitArrived, Is.False);
            }
            Invoke("ReleaseAndResume");
            Assert.That(time.CurrentSpeed, Is.EqualTo(GameSpeed.Normal));
            Assert.That(loop.HoldCollection, Is.False);
        }

        [UnityTest] public IEnumerator AcceptanceRejectsLaterEpochAfterRealRefund()
        {
            yield return Load(Validation);
            loop.HoldCollection = true;
            yield return Spawn();
            yield return Until(() => loop.Snapshot.Orders.Any(p => p.Value.State == OrderState.ReadyForPickup), "real paid Ready order");
            Assert.That(loop.Economy.Snapshot.Balance, Is.EqualTo(10));
            var decoration = Find<DecorationModeController>();
            decoration.EnterDecorationMode();
            Assert.That(decoration.TryBeginExistingFunctionalSurfacePreview(FunctionalSurfacePreviewKind.MountedEquipment,
                "14000000000000000000000000000005"), Is.True);
            Assert.That(decoration.TryRotateFunctionalSurfacePreview(), Is.True);
            Assert.That(decoration.TryConfirmFunctionalSurfacePreview(), Is.True);
            decoration.ExitDecorationMode();
            Assert.That(loop.Snapshot.PaidVisitIds, Is.Empty);
            Assert.That(loop.Economy.HasHistory, Is.True);
            Assert.That(loop.Economy.Snapshot.Balance, Is.Zero);
            loop.HoldCollection = false;
            OpenControls();
            Invoke("WaitForWorking");
            Assert.That(loop.HoldCollection, Is.False, "A refunded earlier visitor is still payment history in this Play session.");
            Assert.That(flow.AutoSpawn, Is.False);
            Assert.That(Status(), Does.Contain("NOT_PROVEN"));
        }

        [UnityTest] public IEnumerator AcceptanceReleasesControlsWhenPendingOwnerIsDisabled()
        {
            yield return Load(Validation);
            OpenControls();
            Invoke("WaitForReady");
            Assert.That(loop.HoldCollection && flow.AutoSpawn, Is.True);
            loop.enabled = false;
            yield return ObserveEditorUpdates();
            Assert.That(loop.HoldCollection, Is.False, "An inactive owner cannot keep waiting for Ready.");
            Assert.That(flow.AutoSpawn, Is.False);
            Assert.That(Status(), Does.Contain("NOT_PROVEN"));
        }

        [UnityTest] public IEnumerator AcceptanceSceneSwitchWithDestroyedOwnerPreservesPlayersNewPause()
        {
            yield return Load(Validation);
            yield return Spawn();
            flow.AutoSpawn = true;
            OpenControls();
            Invoke("WaitForWorking");
            yield return Until(() => time.CurrentSpeed == GameSpeed.Paused, "helper pause at a real Working order");
            Assert.That(flow.AutoSpawn, Is.False);
            time.SetPaused(); // Player explicitly chooses Pause after the helper's automatic pause.
            extraScene = SceneManager.CreateScene("P16 other play Scene");
            try
            {
                SceneManager.SetActiveScene(extraScene);
                Object.DestroyImmediate(loop);
                yield return ObserveEditorUpdates();
                Assert.That(flow.AutoSpawn, Is.True, "The old loop is gone but its customer controller still lives.");
                Assert.That(time.CurrentSpeed, Is.EqualTo(GameSpeed.Paused), "A newer explicit Pause stays owned by the player.");
                Assert.That(Status(), Does.Contain("NOT_PROVEN"));
            }
            finally { SceneManager.SetActiveScene(scene); }
            yield return SceneManager.UnloadSceneAsync(extraScene);
        }

        [UnityTest] public IEnumerator AcceptanceSamePathReloadInvalidatesOriginalObservation()
        {
            yield return Load(Validation);
            OpenControls();
            Invoke("WaitForPrepared");
            Assert.That(loop.HoldCollection, Is.True);
            var previous = scene;
            var oldInputs = inputs;
            scene = EditorSceneManager.LoadSceneInPlayMode(Validation, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            // The new Scene can reuse one input asset. Release once, after both Scenes have unloaded.
            inputs = oldInputs.Concat(Phase8SceneInputTestCleanup.CaptureAssets(scene)).Distinct().ToArray();
            Assert.That(scene.handle, Is.Not.EqualTo(previous.handle));
            yield return ObserveEditorUpdates();
            Assert.That(Status(), Does.Contain("NOT_PROVEN"), "Reloading the same path must retire the old observation.");
            Assert.That(Find<CafeLoopController>().HoldCollection, Is.False);
        }

        void OpenControls()
        {
            // Invoke the window's actual commands without creating a native OS window in batchmode.
            var windowType = Type.GetType("AnimalCafe.EditorTools.Phase16.Phase16AcceptanceRecorder, AnimalCafe.Editor");
            Assert.That(windowType, Is.Not.Null);
            window = (EditorWindow)ScriptableObject.CreateInstance(windowType);
        }

        string Status() => CafeLoopRuntimeProof.Field<string>(window, "status");

        static IEnumerator ObserveEditorUpdates()
        {
            // Real EditorApplication ticks, independently of the disabled or unloaded Loop.
            var ticks = 0;
            void Count() => ticks++;
            EditorApplication.update += Count;
            try
            {
                var deadline = EditorApplication.timeSinceStartup + 3;
                while (ticks < 2 && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(ticks, Is.GreaterThanOrEqualTo(2));
            }
            finally { EditorApplication.update -= Count; }
        }

        void Invoke(string action)
        {
            var method = window.GetType().GetMethod(action);
            Assert.That(method, Is.Not.Null, action);
            method.Invoke(window, null);
        }

        IEnumerator Spawn()
        {
            var staff = Find<EmployeeFlowController>();
            yield return Until(() => loop.CanProgress && staff.Snapshot.Count == 2 && staff.Snapshot.All(s => s.State == EmployeeState.Idle), "staff at real stations");
            yield return CafeLoopRuntimeProof.PreparePositiveAdmission(loop, flow, Find<NavigationWorld>(), 4000);
            Assert.That(flow.TrySpawn(), Is.True, flow.Status);
        }

        IEnumerator Until(Func<bool> condition, string milestone)
        {
            for (var i = 0; i < 5000 && !condition(); i++) yield return null;
            Assert.That(condition(), Is.True, milestone + " | " + loop.ViewSnapshot.Reception + " | " + flow.Status);
        }

        static Rect Box(Transform target) => BusinessDayMainSceneTests.ScreenBox((RectTransform)target);

        static void AssertHit(Transform point, Transform expected)
        {
            var hits = new List<RaycastResult>();
            var events = EventSystem.current;
            events.RaycastAll(new PointerEventData(events) { position = Box(point).center }, hits);
            Assert.That(hits, Is.Not.Empty, point.name);
            Assert.That(hits[0].gameObject.transform, Is.SameAs(expected), point.name);
        }

        static T Ref<T>(Object owner, string name) where T : Object =>
            (T)new SerializedObject(owner).FindProperty(name).objectReferenceValue;

        T Find<T>() where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
    }
}
#endif
