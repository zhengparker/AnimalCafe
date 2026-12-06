#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Core.Time;
using AnimalCafe.Economy;
using AnimalCafe.Input;
using AnimalCafe.Interaction;
using AnimalCafe.Tests.PlayMode.EditorSceneLoading;
using AnimalCafe.Tests.PlayMode.Phase15;
using AnimalCafe.UI.Components;
using AnimalCafe.UI.Foundation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AnimalCafe.Tests.PlayMode.Phase16
{
    public sealed class EconomyUiSceneTests : EconomyTestSupport
    {
        [UnityTest]
        public IEnumerator EmptyReportOpensOnlyOnRequestAndDoesNotInventMetrics()
        {
            var ui = new ReportWidgets(loop);
            Assert.That(ui.Balance.text, Is.EqualTo("0 Coins"));
            Assert.That(ui.Panel.activeSelf, Is.False);
            ui.Open.onClick.Invoke();
            Assert.That(ui.Panel.activeSelf, Is.True);
            Assert.That(ui.Day.text, Does.Contain("暂无"));
            Assert.That(ui.Sold.gameObject.activeSelf, Is.False);
            Assert.That(ui.Revenue.gameObject.activeSelf, Is.False);
            Assert.That(ui.Previous.interactable, Is.False);
            Assert.That(ui.Next.interactable, Is.False);
            Assert.That(ui.Close.interactable, Is.True);
            ui.Close.onClick.Invoke();
            Assert.That(ui.Panel.activeSelf, Is.False);
            yield break;
        }

        [UnityTest]
        public IEnumerator HistoryShowsTwoArchivedMetricsAndReopenReturnsToLatest()
        {
            ArchiveTwoDays();
            var ui = new ReportWidgets(loop);
            Pay("ui-current-day", 1, 3, collect: false);
            day.BeforeService();
            Assert.That(ui.Panel.activeSelf, Is.False, "The owner event must not open the report.");
            Assert.That(ui.Balance.text, Is.EqualTo("40 Coins"));
            var orders = loop.Snapshot.Orders.Count;
            var history = economy.Reports;

            ui.Open.onClick.Invoke();
            ui.AssertReport(2, 2, 20);
            Assert.That(ui.Next.interactable, Is.False);
            Assert.That(ui.Previous.interactable, Is.True);
            ui.Next.onClick.Invoke();
            ui.AssertReport(2, 2, 20);
            ui.Previous.onClick.Invoke();
            ui.AssertReport(1, 1, 10);
            Assert.That(ui.Previous.interactable, Is.False);
            Assert.That(ui.Next.interactable, Is.True);
            ui.Previous.onClick.Invoke();
            ui.AssertReport(1, 1, 10);
            ui.Next.onClick.Invoke();
            ui.AssertReport(2, 2, 20);
            ui.Previous.onClick.Invoke();
            ui.Close.onClick.Invoke();
            ui.Open.onClick.Invoke();
            ui.AssertReport(2, 2, 20);

            Assert.That(economy.Reports, Is.SameAs(history));
            Assert.That(loop.Snapshot.Orders.Count, Is.EqualTo(orders));
            Assert.That(day.Snapshot.DayNumber, Is.EqualTo(3));
            AssertEconomy(40, 0, 10);
            yield break;
        }

        [UnityTest]
        public IEnumerator OwnerNotificationsRefreshBalanceAndOpenEmptyReportPastAThrowingListener()
        {
            Action throwingListener = () => throw new InvalidOperationException("P16 report test listener failure");
            loop.EconomyChanged += throwingListener;
            try
            {
                var ui = new ReportWidgets(loop);
                ui.Open.onClick.Invoke();
                Pay("ui-event", 1, 1, collect: true);
                Assert.That(ui.Balance.text, Is.EqualTo("0 Coins"), "A silent fixture write must wait for the real owner event.");
                LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: P16 report test listener failure"));
                day.BeforeService();
                Assert.That(ui.Balance.text, Is.EqualTo("10 Coins"));
                Assert.That(ui.Sold.gameObject.activeSelf, Is.False, "Current-day stats must stay out of the report.");

                LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: P16 report test listener failure"));
                ArchiveAtDeadline();
                ui.AssertReport(1, 1, 10);
                Assert.That(ui.Balance.text, Is.EqualTo("10 Coins"));
                Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Rest));
            }
            finally
            {
                loop.EconomyChanged -= throwingListener;
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator RebindAndEnableRestoreCurrentLedgerWithoutResubscribingTwice()
        {
            ArchiveTwoDays();
            var ui = new ReportWidgets(loop);
            ui.Bind(loop);
            ui.Bind(loop);
            AssertSubscriptions(loop, ui, 1);
            ui.Open.onClick.Invoke();
            ui.Previous.onClick.Invoke();
            ui.AssertReport(1, 1, 10);

            ui.Host.SetActive(false);
            AssertSubscriptions(loop, ui, 0);
            Assert.That(ui.Panel.activeSelf, Is.False);
            Pay("ui-reenable", 1, 3, collect: true);
            day.BeforeService();
            Assert.That(ui.Balance.text, Is.EqualTo("30 Coins"));
            ui.Host.SetActive(true);
            AssertSubscriptions(loop, ui, 1);
            Assert.That(ui.Balance.text, Is.EqualTo("40 Coins"));
            Assert.That(ui.Panel.activeSelf, Is.False);

            ui.Bind(null);
            AssertSubscriptions(loop, ui, 0);
            Assert.That(ui.Balance.text, Does.Contain("不可用"));
            ui.Open.onClick.Invoke();
            Assert.That(ui.Day.text, Does.Contain("不可用"));
            Assert.That(ui.Sold.gameObject.activeSelf, Is.False);
            Assert.That(ui.Revenue.gameObject.activeSelf, Is.False);
            ui.Bind(loop);
            ui.AssertReport(2, 2, 20);
            Assert.That(ui.Balance.text, Is.EqualTo("40 Coins"));

            Object.DestroyImmediate(ui.Host);
            AssertSubscriptions(loop, ui, 0);
            AssertEconomy(40, 1, 10);
            yield break;
        }

        [UnityTest]
        public IEnumerator ReportNavigationPreservesPauseFastSpeedAndIndependentBusinessClock()
        {
            ArchiveTwoDays();
            var ui = new ReportWidgets(loop);
            foreach (var speed in new[] { GameSpeed.Paused, GameSpeed.Fast })
            {
                Assert.That(time.TrySetSpeed(speed), Is.True);
                var version = time.ExplicitChoiceVersion;
                var oldRemaining = day.Snapshot.RemainingSeconds;
                ui.Open.onClick.Invoke();
                ui.Previous.onClick.Invoke();
                ui.AssertReport(1, 1, 10);
                AssertTimeUnchanged();
                clock.Now += 1;
                day.BeforeService();
                Assert.That(day.Snapshot.RemainingSeconds, Is.EqualTo(oldRemaining - 1));
                ui.Close.onClick.Invoke();
                AssertTimeUnchanged();

                void AssertTimeUnchanged()
                {
                    Assert.That(time.CurrentSpeed, Is.EqualTo(speed));
                    Assert.That(Time.timeScale, Is.EqualTo((float)speed));
                    Assert.That(time.ExplicitChoiceVersion, Is.EqualTo(version));
                    Assert.That(time.IsResumeBlocked, Is.False);
                }
            }
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Open));
            Assert.That(day.Snapshot.DayNumber, Is.EqualTo(3));
            AssertEconomy(30, 0, 0);
            yield break;
        }

        [UnityTest]
        public IEnumerator ReportTakesFocusAndSharedCancelReturnsItToEntry()
        {
            ArchiveTwoDays();
            var ui = new ReportWidgets(loop);
            using var inputFocus = new InputFocusScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                var events = EventSystem.current;
                Assert.That(events, Is.Not.Null);
                ui.Open.onClick.Invoke();
                Assert.That(events.currentSelectedGameObject, Is.SameAs(ui.Close.gameObject));
                var move = new AxisEventData(events) { moveDir = MoveDirection.Left };
                ExecuteEvents.Execute(ui.Close.gameObject, move, ExecuteEvents.moveHandler);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(ui.Previous.gameObject));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Assert.That(ui.Panel.activeSelf, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(ui.Open.gameObject));
                AssertEconomy(30, 0, 0);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator BackgroundClickKeepsKeyboardMoveAndSubmitAvailable() => ClickKeepsNavigation(false);

        [UnityTest]
        public IEnumerator DisabledNavigationClickKeepsKeyboardMoveAndSubmitAvailable() => ClickKeepsNavigation(true);

        private IEnumerator ClickKeepsNavigation(bool clickDisabledNext)
        {
            ArchiveTwoDays();
            var ui = new ReportWidgets(loop);
            using var inputFocus = new InputFocusScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                var events = EventSystem.current;
                var inputModule = (InputSystemUIInputModule)events.currentInputModule;
                Assert.That(inputModule.deselectOnBackgroundClick, Is.True, "Use the existing Scene input settings.");
                ui.Open.onClick.Invoke();
                yield return null;
                yield return null;
                Assert.That(ui.Next.interactable, Is.False);
                var point = ScreenCenter(clickDisabledNext ? ui.Next.transform : ui.Day.transform);
                var hits = new List<RaycastResult>();
                events.RaycastAll(new PointerEventData(events) { position = point }, hits);
                Assert.That(hits.First().gameObject.transform.IsChildOf(ui.Panel.transform), Is.True,
                    "Fixture raycast must hit the report.");
                yield return Tap(mouse, point);
                Assert.That(ui.Panel.activeSelf, Is.True);

                yield return PressKey(Key.LeftArrow);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(ui.Previous.gameObject),
                    "A click without a report action must leave the report keyboard-navigable.");
                yield return PressKey(Key.Enter);
                ui.AssertReport(1, 1, 10);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(ui.Close.gameObject));
                yield return PressKey(Key.Enter);
                Assert.That(ui.Panel.activeSelf, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(ui.Open.gameObject));
                AssertEconomy(30, 0, 0);

                IEnumerator PressKey(Key key)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator DestroyedOwnerImmediatelyInvalidatesSurvivingHudDespiteListenerFailure()
        {
            ArchiveTwoDays();
            Pay("ui-owner-retirement", 1, 3, collect: false);
            day.BeforeService();
            var formerOwner = loop;
            var history = economy.Reports;
            formerOwner.EconomyChanged += () =>
            {
                LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: P16 terminal report listener failure"));
                throw new InvalidOperationException("P16 terminal report listener failure");
            };
            var ui = new ReportWidgets(formerOwner);
            ui.Open.onClick.Invoke();
            ui.AssertReport(2, 2, 20);
            Assert.That(ui.Balance.text, Is.EqualTo("40 Coins"));
            var terminalNotices = 0;
            formerOwner.EconomyChanged += () =>
            {
                Assert.That(formerOwner.Economy, Is.Null);
                terminalNotices++;
            };

            Object.DestroyImmediate(formerOwner);

            Assert.That(ui.Host.activeInHierarchy, Is.True);
            Assert.That(ui.Panel.activeInHierarchy, Is.True);
            AssertUnavailable(ui);
            Assert.That(terminalNotices, Is.EqualTo(1));
            Assert.That(ui.Close.IsInteractable(), Is.True);
            ui.Close.onClick.Invoke();
            Assert.That(ui.Panel.activeSelf, Is.False);
            AssertEconomy(40, 0, 10);
            Assert.That(economy.Reports, Is.SameAs(history));
            yield break;
        }

        [UnityTest]
        public IEnumerator DestroyingOwnerInsidePublicationReachesLaterListenersOnceWithUnavailableState()
        {
            ArchiveTwoDays();
            var formerOwner = loop;
            var early = new List<long?>();
            var later = new List<long?>();
            formerOwner.EconomyChanged += () =>
            {
                var ledger = formerOwner.Economy;
                early.Add(ledger?.Snapshot.Balance);
                if (ledger != null)
                    Object.DestroyImmediate(formerOwner);
            };
            var ui = new ReportWidgets(formerOwner);
            ui.Open.onClick.Invoke();
            formerOwner.EconomyChanged += () => later.Add(formerOwner.Economy?.Snapshot.Balance);

            Pay("ui-reentrant-retirement", 1, 3, collect: false);
            formerOwner.Step(0);

            Assert.That(formerOwner == null, Is.True, "The owner must actually be destroyed.");
            Assert.That(ui.Panel.activeInHierarchy, Is.True);
            AssertUnavailable(ui);
            CollectionAssert.AreEqual(new long?[] { 40, null }, early);
            CollectionAssert.AreEqual(new long?[] { null }, later);
            AssertEconomy(40, 0, 10);
            yield break;
        }

        [UnityTest]
        public IEnumerator OwnerSceneUnloadInvalidatesReportInSurvivingScene()
        {
            ArchiveTwoDays();
            var formerOwner = loop;
            var formerScene = formerOwner.gameObject.scene;
            var ui = new ReportWidgets(formerOwner);
            ui.Open.onClick.Invoke();
            ui.AssertReport(2, 2, 20);
            var hudRoot = ui.Host.transform.root.gameObject;
            var hudScene = SceneManager.CreateScene("P16 surviving HUD");
            try
            {
                SceneManager.MoveGameObjectToScene(hudRoot, hudScene);
                Assert.That(SceneManager.SetActiveScene(hudScene), Is.True);
                yield return SceneManager.UnloadSceneAsync(formerScene);

                Assert.That(formerOwner == null, Is.True);
                Assert.That(ui.Panel.activeInHierarchy, Is.True);
                AssertUnavailable(ui);
                AssertEconomy(30, 0, 0);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(hudRoot);
            }
        }

        private static void AssertUnavailable(ReportWidgets ui)
        {
            Assert.That(ui.Balance.text, Does.Contain("不可用"));
            Assert.That(ui.Day.text, Does.Contain("不可用"));
            Assert.That(ui.Sold.gameObject.activeSelf, Is.False);
            Assert.That(ui.Revenue.gameObject.activeSelf, Is.False);
            Assert.That(ui.Previous.interactable, Is.False);
            Assert.That(ui.Next.interactable, Is.False);
        }

        [UnityTest]
        public IEnumerator OnlyVisibleReportBackgroundAndDescendantsOwnPanelInput()
        {
            var ui = new ReportWidgets(loop);
            Assert.That(ui.Report.OwnsPanelTarget(ui.Panel.transform), Is.False);
            ui.Open.onClick.Invoke();
            Assert.That(ui.Report.OwnsPanelTarget(ui.Panel.transform), Is.True);
            Assert.That(ui.Report.OwnsPanelTarget(ui.Close.transform), Is.True);
            Assert.That(ui.Report.OwnsPanelTarget(ui.Open.transform), Is.False);
            Assert.That(ui.Report.OwnsPanelTarget(null), Is.False);
            ui.Close.onClick.Invoke();
            Assert.That(ui.Report.OwnsPanelTarget(ui.Close.transform), Is.False);
            ui.Open.onClick.Invoke();
            ui.Host.SetActive(false);
            Assert.That(ui.Report.OwnsPanelTarget(ui.Close.transform), Is.False);
            yield break;
        }

        [UnityTest]
        public IEnumerator PointerOnReportAndClosingReleaseDoNotSelectTheWorld()
        {
            var ui = new ReportWidgets(loop);
            using var inputFocus = new InputFocusScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            var holder = new GameObject("P16 report world probe");
            try
            {
                var camera = holder.AddComponent<UnityEngine.Camera>();
                camera.enabled = false;
                camera.pixelRect = new Rect(0, 0, Screen.width, Screen.height);
                camera.transform.position = new Vector3(50, 50, -50);
                var source = holder.AddComponent<MouseCameraInput>();
                var interaction = holder.AddComponent<SceneInteractionController>();
                interaction.Configure(camera, source, new UiPointerBoundary());
                var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
                target.transform.SetParent(holder.transform);
                var selectable = target.AddComponent<ColorSelectable>();

                yield return null; // Let the shared Graphic registration run once.
                yield return null;
                var openPoint = ScreenCenter(ui.Open.transform);
                AssertTopHit(openPoint, ui.Open.gameObject);
                yield return Tap(mouse, openPoint);
                Assert.That(ui.Panel.activeSelf, Is.True);
                var blankPoint = ScreenCenter(ui.Day.transform);
                AssertTopHit(blankPoint, ui.Panel);
                PlaceTargetAt(blankPoint);
                yield return Tap(mouse, blankPoint);
                Assert.That(ui.Panel.activeSelf, Is.True);
                Assert.That(interaction.CurrentSelection, Is.Null, "A press on the report background belongs to UI.");

                var dragTo = new Vector2(Screen.width - 16, 16);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = blankPoint }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = dragTo, delta = dragTo - blankPoint }
                    .WithButton(MouseButton.Left));
                yield return null;
                Assert.That(mouse.delta.ReadValue().sqrMagnitude, Is.GreaterThan(0));
                Assert.That(source.ReadFrame().PanDelta, Is.EqualTo(Vector2.zero), "A drag that starts over the report cannot pan the camera.");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = dragTo });
                yield return null;
                yield return null;
                Assert.That(interaction.CurrentSelection, Is.Null);

                var closePoint = ScreenCenter(ui.Close.transform);
                AssertTopHit(closePoint, ui.Close.gameObject);
                PlaceTargetAt(closePoint);
                yield return Tap(mouse, closePoint);
                Assert.That(ui.Panel.activeSelf, Is.False);
                Assert.That(interaction.CurrentSelection, Is.Null, "Closing consumes its own release even after hiding its graphic.");

                yield return Tap(mouse, closePoint);
                Assert.That(interaction.CurrentSelection, Is.SameAs(selectable), "A fresh press at the same world point must still work.");

                void PlaceTargetAt(Vector2 screenPoint)
                {
                    target.transform.position = camera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, 2));
                    Physics.SyncTransforms();
                    Assert.That(Physics.Raycast(camera.ScreenPointToRay(screenPoint), out var hit), Is.True);
                    Assert.That(hit.collider.gameObject, Is.SameAs(target));
                }

                void AssertTopHit(Vector2 position, GameObject expected)
                {
                    var events = EventSystem.current;
                    var hits = new List<RaycastResult>();
                    events.RaycastAll(new PointerEventData(events) { position = position }, hits);
                    Assert.That(hits, Is.Not.Empty, expected.name);
                    Assert.That(hits[0].gameObject, Is.SameAs(expected), expected.name);
                }
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                Object.DestroyImmediate(holder);
            }
        }

        [UnityTest] public IEnumerator NormalWheelOnlyZoomsOutsideVisibleReport() => CheckWheel(false);
        [UnityTest] public IEnumerator DecorationWheelOnlyZoomsOutsideVisibleReport() => CheckWheel(true);

        private IEnumerator CheckWheel(bool editing)
        {
            using var focus = new InputFocusScope();
            var ui = new ReportWidgets(loop);
            if (editing) decoration.EnterDecorationMode();
            ui.Open.onClick.Invoke();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return BusinessDayMainSceneTests.SettleHud();
                var camera = UnityEngine.Camera.main;
                var inside = ScreenCenter(ui.Day.transform);
                var outside = new Vector2(Screen.width - 8, 8);
                var hits = new List<RaycastResult>();
                var events = EventSystem.current;
                events.RaycastAll(new PointerEventData(events) { position = inside }, hits);
                Assert.That(hits[0].gameObject, Is.SameAs(ui.Panel));
                yield return Scroll(inside, false);
                yield return Scroll(outside, true);
                ui.Close.onClick.Invoke();
                yield return Scroll(inside, true);

                IEnumerator Scroll(Vector2 position, bool shouldZoom)
                {
                    var before = camera.orthographicSize;
                    var stamp = mouse.lastUpdateTime;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = position, scroll = Vector2.up }, stamp + .000001d);
                    for (var frame = 0; frame < 60 && mouse.lastUpdateTime <= stamp; frame++) yield return null;
                    Assert.That(mouse.lastUpdateTime, Is.GreaterThan(stamp), "Queued wheel must reach the Input System");
                    yield return null;
                    if (shouldZoom) Assert.That(camera.orthographicSize, Is.LessThan(before));
                    else Assert.That(camera.orthographicSize, Is.EqualTo(before).Within(.0001f), "Report owns the wheel");
                }
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        [UnityTest] public IEnumerator ReportFitsLandscapeSafeViewport() => ReportFitsViewport(new Vector2Int(960, 540));
        [UnityTest] public IEnumerator ReportFitsPortraitSafeViewport() => ReportFitsViewport(new Vector2Int(540, 960));

        private IEnumerator ReportFitsViewport(Vector2Int viewportSize)
        {
            ArchiveTwoDays();
            using var screen = new P8RReferenceLayoutTests.NativeScreenSize();
            screen.Resize(viewportSize);
            var ui = new ReportWidgets(loop);
            ui.Open.onClick.Invoke();
            ui.AssertReport(2, 2, 20);
            yield return BusinessDayMainSceneTests.SettleHud();
            Assert.That(new Vector2Int(Screen.width, Screen.height), Is.EqualTo(viewportSize));
            var safeBox = BusinessDayMainSceneTests.ScreenBox(ui.SafeArea);
            foreach (var graphic in new Graphic[] { ui.Balance, ui.Open.image, ui.Day, ui.Sold, ui.Revenue,
                         ui.Previous.image, ui.Next.image, ui.Close.image })
            {
                var bounds = BusinessDayMainSceneTests.ScreenBox(graphic.rectTransform);
                Assert.That(safeBox.Contains(bounds.min) && safeBox.Contains(bounds.max), Is.True, graphic.name);
                Assert.That(bounds.height, Is.GreaterThan(0), graphic.name);
                if (graphic is Text label)
                {
                    Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width + 1), label.text);
                    Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + 1), label.text);
                }
            }
            var labels = new[] { ui.Open, ui.Previous, ui.Next, ui.Close };
            foreach (var button in labels)
            {
                var label = button.GetComponentInChildren<Text>();
                Assert.That(label.preferredWidth, Is.LessThan(label.rectTransform.rect.width), label.text);
            }
            Assert.That(BusinessDayMainSceneTests.ScreenBox((RectTransform)ui.Panel.transform)
                .Overlaps(BusinessDayMainSceneTests.ScreenBox(ui.Open.image.rectTransform)), Is.False, "Report leaves the HUD entry clear.");
        }

        private void ArchiveTwoDays()
        {
            Pay("ui-first-day", 1, 1, collect: true);
            Pay("ui-first-day", 2, 1, collect: false);
            Assert.That(economy.RefundUncollected("ui-first-day", 1, 1).Succeeded, Is.True);
            ArchiveAtDeadline();
            BeginAfterRest();
            Pay("ui-second-day", 1, 2, collect: true);
            Pay("ui-second-day", 2, 2, collect: true);
            ArchiveAtDeadline();
            BeginAfterRest();
        }

        // Rendering fixture uses real ledger and Day publication; actor transaction tests live separately.
        private void Pay(string sessionId, long orderId, long dayNumber, bool collect)
        {
            var key = new CafeOrderKey(sessionId, 1, orderId);
            Assert.That(economy.RecordPayment(key, dayNumber, "coffee").Succeeded, Is.True);
            if (collect)
                Assert.That(economy.RecordCollection(key).Succeeded, Is.True);
        }

        private void ArchiveAtDeadline()
        {
            clock.Now += OpenSeconds;
            day.BeforeService();
            var drain = loop.GetDrainSnapshot();
            Assert.That(drain.IsDrained, Is.True, drain.Reason);
            day.AfterService(drain);
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Rest));
        }

        private void BeginAfterRest()
        {
            clock.Now += RestSeconds;
            day.BeforeService();
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Open));
        }

        private static Vector2 ScreenCenter(Transform target)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)target;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private static IEnumerator Tap(Mouse mouse, Vector2 screenPoint)
        {
            Canvas.ForceUpdateCanvases();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screenPoint }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screenPoint });
            yield return null;
            yield return null;
        }

        private static void AssertSubscriptions(CafeLoopController owner, ReportWidgets ui, int expected)
        {
            // Resource assertion catches duplicated/retained subscriptions even when Text writes are idempotent.
            var backingField = typeof(CafeLoopController).GetField(nameof(CafeLoopController.EconomyChanged),
                BindingFlags.Instance | BindingFlags.NonPublic);
            var listeners = ((Action)backingField.GetValue(owner))?.GetInvocationList() ?? Array.Empty<Delegate>();
            Assert.That(listeners.Count(d => ReferenceEquals(d.Target, ui.Status)), Is.EqualTo(expected));
            Assert.That(listeners.Count(d => ReferenceEquals(d.Target, ui.Report)), Is.EqualTo(expected));
        }

        private sealed class ReportWidgets
        {
            public GameObject Host { get; }
            public GameObject Panel { get; }
            public RectTransform SafeArea { get; }
            public Text Balance { get; }
            public Text Day { get; }
            public Text Sold { get; }
            public Text Revenue { get; }
            public Button Open { get; }
            public Button Previous { get; }
            public Button Next { get; }
            public Button Close { get; }
            public EconomyStatusView Status { get; }
            public DailyReportView Report { get; }
            private readonly Font font;

            public ReportWidgets(CafeLoopController loop)
            {
                var canvas = new GameObject("P16 report UI fixture", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UiGraphicRegistration));
                var canvasComponent = canvas.GetComponent<Canvas>();
                canvasComponent.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasComponent.sortingOrder = 5000;
                var scaler = canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(960, 540);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

                SafeArea = Add<RectTransform>(canvas.transform, "Safe area");
                SafeArea.gameObject.AddComponent<SafeAreaContainer>();
                Host = SafeArea.gameObject;
                Host.SetActive(false);
                font = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Phase5/Fonts/NotoSansSC-Regular.otf");
                Assert.That(font, Is.Not.Null);

                var hud = Add<RectTransform>(SafeArea, "Balance and report entry");
                hud.anchorMin = hud.anchorMax = new Vector2(.5f, 1);
                hud.pivot = new Vector2(.5f, 1);
                hud.anchoredPosition = new Vector2(0, -8);
                hud.sizeDelta = new Vector2(400, 44);
                AddRow(hud);
                Balance = Label(hud, "Balance", "Uninitialized");
                Open = MakeButton(hud, "Report entry", "日报");

                var card = Add<Image>(SafeArea, "Daily report panel");
                card.rectTransform.sizeDelta = new Vector2(400, 200);
                Panel = card.gameObject;
                Panel.SetActive(false);
                var layout = Panel.AddComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(12, 12, 10, 10);
                layout.spacing = 3;
                Day = Label(card.transform, "Day", "Uninitialized");
                Sold = Label(card.transform, "Sold", "Uninitialized");
                Revenue = Label(card.transform, "Net revenue", "Uninitialized");
                var controls = Add<RectTransform>(card.transform, "Report controls");
                AddRow(controls);
                Previous = MakeButton(controls, "Previous", "上一天");
                Next = MakeButton(controls, "Next", "下一天");
                Close = MakeButton(controls, "Close", "关闭");

                Status = Host.AddComponent<EconomyStatusView>();
                Report = Host.AddComponent<DailyReportView>();
                Assign(Status, ("owner", loop), ("balanceText", Balance));
                Assign(Report, ("owner", loop), ("panel", Panel), ("dayText", Day), ("soldText", Sold),
                    ("revenueText", Revenue), ("openButton", Open), ("previousButton", Previous),
                    ("nextButton", Next), ("closeButton", Close));
                Host.SetActive(true);
            }

            public void Bind(CafeLoopController loop)
            {
                Status.Bind(loop);
                Report.Bind(loop);
            }

            public void AssertReport(long day, long sold, long revenue)
            {
                Assert.That(Panel.activeInHierarchy, Is.True);
                Assert.That(Day.text, Is.EqualTo($"Day {day}"));
                Assert.That(Sold.text, Is.EqualTo($"卖出 {sold} 杯"));
                Assert.That(Revenue.text, Is.EqualTo($"收益 {revenue} Coins"));
                var businessText = Panel.GetComponentsInChildren<Text>().Where(label =>
                    label != Day && label.GetComponentInParent<Button>() == null);
                CollectionAssert.AreEquivalent(new[] { Sold, Revenue }, businessText);
            }

            private Text Label(Transform parent, string name, string content)
            {
                var label = Add<Text>(parent, name);
                label.font = font;
                label.fontSize = 22;
                label.alignment = TextAnchor.MiddleCenter;
                label.raycastTarget = false;
                label.text = content;
                return label;
            }

            private Button MakeButton(Transform parent, string name, string content)
            {
                var image = Add<Image>(parent, name);
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var label = Label(button.transform, "Label", content);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                return button;
            }

            private static void AddRow(RectTransform parent)
            {
                var layout = parent.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.spacing = 8;
                layout.childControlWidth = layout.childControlHeight = true;
            }

            private static T Add<T>(Transform parent, string name) where T : Component
            {
                var child = new GameObject(name, typeof(RectTransform));
                child.transform.SetParent(parent, false);
                return typeof(T) == typeof(RectTransform) ? child.GetComponent<T>() : child.AddComponent<T>();
            }

            private static void Assign(Object owner, params (string field, Object value)[] refs)
            {
                var data = new SerializedObject(owner);
                foreach (var (field, value) in refs)
                    data.FindProperty(field).objectReferenceValue = value;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private sealed class InputFocusScope : IDisposable
        {
            private readonly InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
            private readonly InputSettings.EditorInputBehaviorInPlayMode editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            private readonly bool runInBackground = Application.runInBackground;

            public InputFocusScope()
            {
                Application.runInBackground = true;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode =
                    InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            }

            public void Dispose()
            {
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editor;
                Application.runInBackground = runInBackground;
            }
        }
    }
}
#endif
