#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Core.Time;
using AnimalCafe.Employees;
using AnimalCafe.Layout;
using AnimalCafe.Orders;
using AnimalCafe.Tests.PlayMode.Phase14;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace AnimalCafe.Tests.PlayMode.Phase16
{
    public sealed class EconomyCupDisableProbe : MonoBehaviour
    {
        public Action Disabled;
        private void OnDisable() => Disabled?.Invoke();
    }

    public sealed class EconomyLifecycleTests : EconomyTestSupport
    {
        [Test]
        public void BoundBusinessDayOpensTheLedgerBeforeAdmission()
        {
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Open));
            Assert.That(economy.Snapshot.DayNumber, Is.EqualTo(1));
            Assert.That(day.CanAdmitNow(), Is.True);
            AssertEconomy(0, 0, 0);
        }

        [Test]
        public void BusinessDayCanBindBeforeCafeConfigurationAndCannotBindAcrossCafes()
        {
            var other = new GameObject("Unconfigured Cafe");
            try
            {
                var newLoop = other.AddComponent<CafeLoopController>();
                var data = new SerializedObject(newLoop);
                data.FindProperty("enableEconomy").boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.Throws<InvalidOperationException>(() => newLoop.RegisterBusinessDay(day));
                var ownDay = other.AddComponent<BusinessDayController>();
                ownDay.Initialize(newLoop, new BusinessDaySettings(OpenSeconds, RestSeconds), clock.Read, true);
                Assert.That(newLoop.Economy, Is.Null);
                Assert.That(ownDay.CanAdmitNow(), Is.False);
                Assert.That(newLoop.Snapshot.Failure, Does.Contain("Economy"));

                newLoop.Configure(null, null, null, null, null, null);
                Assert.That(newLoop.Economy.Snapshot.DayNumber, Is.EqualTo(1));
                Assert.That(newLoop.Economy, Is.Not.SameAs(economy));
                Assert.That(newLoop.Snapshot.Failure, Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(other); }
        }

        [Test]
        public void DestroyedEmptyDayProviderStaysClosedUntilItsReplacementBinds()
        {
            var previous = day;
            UnityEngine.Object.DestroyImmediate(previous);
            var reservations = customers.Capacity.GetReservations().Count;
            Assert.That(customers.TrySpawn(), Is.False);
            Assert.That(customers.Capacity.GetReservations().Count, Is.EqualTo(reservations));
            Assert.That(loop.Snapshot.Failure, Does.Contain("Business Day"));
            Assert.That(loop.GetDrainSnapshot().IsDrained, Is.False);

            day = loop.gameObject.AddComponent<BusinessDayController>();
            day.Initialize(loop, new BusinessDaySettings(OpenSeconds, RestSeconds), clock.Read, true);
            loop.UnregisterBusinessDay(previous);
            Assert.That(day.CanAdmitNow(), Is.True);
            Assert.That(loop.Economy, Is.SameAs(economy));
            Assert.That(economy.Snapshot.DayNumber, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DestroyedClosingProviderCannotRestartWithAnUnpaidLiveVisitor()
        {
            yield return Spawn();
            var visit = customers.Snapshot.Single().VisitId;
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            Assert.That(economy.HasHistory, Is.False);
            var reservations = customers.Capacity.GetReservations().Count;
            Assert.That(reservations, Is.GreaterThan(0));
            clock.Now = OpenSeconds;
            loop.Step(0);
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Closing));
            Assert.That(loop.GetDrainSnapshot().IsDrained, Is.False);

            UnityEngine.Object.DestroyImmediate(day);
            var replacement = loop.gameObject.AddComponent<BusinessDayController>();
            try
            {
                Assert.Throws<InvalidOperationException>(() =>
                    replacement.Initialize(loop, new BusinessDaySettings(OpenSeconds, RestSeconds), clock.Read, true),
                    "A fresh clock would reopen admission while the true Closing visitor is still present.");
                Assert.That(replacement.CanAdmitNow(), Is.False);
                Assert.That(customers.TrySpawn(), Is.False);
                Assert.That(customers.Snapshot.Single().VisitId, Is.EqualTo(visit));
                Assert.That(customers.Capacity.GetReservations().Count, Is.EqualTo(reservations));
                Assert.That(loop.Economy, Is.SameAs(economy));
                AssertEconomy(0, 0, 0);
                Assert.That(economy.Reports, Is.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(replacement); }
        }

        [UnityTest]
        public IEnumerator ClosingPaymentBelongsToClosingDay()
        {
            loop.HoldCollection = false;
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "first real payment in Open");
            AssertEconomy(10, 0, 10);
            yield return Until(() => loop.GetDrainSnapshot().IsDrained, "first customer really exits and staff return");
            AssertEconomy(10, 1, 10);

            loop.HoldCollection = true;
            yield return Spawn();
            var closingVisit = customers.Snapshot.Single().VisitId;
            Assert.That(loop.Snapshot.PaidVisitIds, Does.Not.Contain(closingVisit));
            clock.Now = OpenSeconds;
            loop.Step(0);
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Closing));
            Assert.That(day.CanAdmitNow(), Is.False);
            yield return Until(() => loop.Snapshot.PaidVisitIds.Contains(closingVisit), "second real payment in Closing");
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Closing));
            Assert.That(economy.Snapshot.DayNumber, Is.EqualTo(1));
            AssertEconomy(20, 1, 20);
            Assert.That(economy.Reports, Is.Empty);

            yield return Until(() => cups.VisibleOrders.Count == 1 && employees.Snapshot.Any(e =>
                e.Role == EmployeeRole.Barista && e.State == EmployeeState.Returning), "paid cup and actual returning Barista");
            Assert.That(loop.Snapshot.Orders.Values.Single(o => o.CustomerId == closingVisit).State, Is.EqualTo(OrderState.ReadyForPickup));
            Assert.That(customers.Capacity.GetCapacities().Any(c => c.Used > 0), Is.True);
            Assert.That(loop.GetDrainSnapshot().IsDrained, Is.False);
            Assert.That(economy.Reports, Is.Empty);
            TestContext.WriteLine("Closing before drain: real paid cup, Barista Returning, customer capacity in use.");

            loop.HoldCollection = false;
            yield return Until(() => loop.Snapshot.CollectedExitVisitIds.Contains(closingVisit), "second collection before actual exit");
            AssertEconomy(20, 2, 20);
            Assert.That(economy.Reports, Is.Empty);
            yield return Until(() => day.Snapshot.Phase == BusinessDayPhase.Rest, "first real drain and Rest");
            AssertEmptyCafe();
            AssertReport(1, 2, 20);

            time.SetPaused();
            clock.Now = OpenSeconds + RestSeconds;
            loop.Step(0);
            Assert.That(day.Snapshot.DayNumber, Is.EqualTo(2));
            Assert.That(economy.Snapshot.DayNumber, Is.EqualTo(2));
            Assert.That(time.CurrentSpeed, Is.EqualTo(GameSpeed.Paused));
            AssertEconomy(20, 0, 0);
            AssertReport(1, 2, 20);

            Assert.That(time.TrySetSpeed(GameSpeed.Fast), Is.True);
            yield return null;
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 3, "real Day 2 payment");
            yield return Until(() => loop.GetDrainSnapshot().IsDrained, "Day 2 customer really exits and staff return");
            AssertEconomy(30, 1, 10);
            clock.Now += OpenSeconds;
            loop.Step(0);
            Assert.That(day.Snapshot.Phase, Is.EqualTo(BusinessDayPhase.Rest));
            Assert.That(time.CurrentSpeed, Is.EqualTo(GameSpeed.Fast));
            AssertEmptyCafe();
            Assert.That(economy.Reports.Count, Is.EqualTo(2));
            AssertReport(1, 2, 20);
            AssertReport(2, 1, 10);
        }

        [UnityTest]
        public IEnumerator DisabledOrUnboundBusinessDayStopsPaymentUntilTheSameOwnerReturns()
        {
            yield return Spawn();
            var visit = customers.Snapshot.Single().VisitId;
            var session = loop.Snapshot.SessionId;
            day.enabled = false;
            loop.Step(1);
            Assert.That(loop.CanProgress, Is.False);
            Assert.That(loop.Snapshot.Failure, Does.Contain("Business Day"));
            Assert.That(customers.TrySpawn(), Is.False);
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            AssertEconomy(0, 0, 0);

            day.enabled = true;
            loop.UnregisterBusinessDay(day);
            day.BeforeService(); // Still enabled, but the detached provider cannot drive the current cafe.
            Assert.That(day.CanAdmitNow(), Is.False);
            Assert.That(loop.CanProgress, Is.False);
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            AssertEconomy(0, 0, 0);

            loop.RegisterBusinessDay(day);
            Assert.That(loop.Economy, Is.SameAs(economy));
            Assert.That(loop.Snapshot.SessionId, Is.EqualTo(session));
            yield return Until(() => loop.Snapshot.PaidVisitIds.Contains(visit), "original visitor pays once after real rebind");
            AssertEconomy(10, 0, 10);
        }

        [UnityTest]
        public IEnumerator RejectedLedgerDayClosesAdmissionBeforeAnyOrderOrCapacityReservation()
        {
            Assert.That(economy.CloseDay(1).Changed, Is.True);
            var reservations = customers.Capacity.GetReservations().Count;
            loop.Step(0);
            Assert.That(day.CanAdmitNow(), Is.False);
            Assert.That(loop.CanProgress, Is.False);
            Assert.That(loop.Snapshot.Failure, Does.Contain("Economy"));
            Assert.That(customers.TrySpawn(), Is.False);
            Assert.That(customers.Capacity.GetReservations().Count, Is.EqualTo(reservations));
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            AssertEconomy(0, 0, 0);
            AssertReport(1, 0, 0);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReentrantDayListenerReadsCommittedArchiveAndCannotPublishAnOlderDayAfterReopening()
        {
            yield return Until(() => loop.GetDrainSnapshot().IsDrained, "initial empty runtime ready for genuine drain");
            var observerDays = new List<long>();
            var archiveSeenBeforeReentry = false;
            var gateWasClosedInRest = false;
            var currentDaySeenInReentry = 0L;
            day.SnapshotChanged += value =>
            {
                if (value.Phase != BusinessDayPhase.Rest || value.DayNumber != 1)
                    return;
                archiveSeenBeforeReentry = economy.TryGetReport(1, out _);
                gateWasClosedInRest = !day.CanAdmitNow();
                clock.Now += RestSeconds;
                day.BeforeService();
                currentDaySeenInReentry = economy.Snapshot.DayNumber;
            };
            day.SnapshotChanged += value => observerDays.Add(value.DayNumber);
            clock.Now = OpenSeconds;
            loop.Step(0);

            Assert.That(archiveSeenBeforeReentry, Is.True);
            Assert.That(gateWasClosedInRest, Is.True);
            Assert.That(currentDaySeenInReentry, Is.EqualTo(2));
            Assert.That(observerDays, Is.EqualTo(new[] { 1L, 2L }));
            Assert.That(day.CanAdmitNow(), Is.True);
            AssertReport(1, 0, 0);
        }

        [UnityTest]
        public IEnumerator EconomyChangeListenerCanReconfigureAndThrowAfterTheSinglePaymentCommit()
        {
            var observations = new List<long>();
            var paidOrdersSeen = 0;
            loop.EconomyChanged += () =>
            {
                if (loop == null || loop.Economy?.Snapshot.Balance != 10) return;
                loop.Configure(customers, employees, cups, time, adapter, decoration);
                loop.Step(0);
                throw new InvalidOperationException("P16 test listener failure");
            };
            loop.EconomyChanged += () =>
            {
                var ledger = loop != null ? loop.Economy : null;
                if (ledger == null) return;
                observations.Add(ledger.Snapshot.Balance);
                paidOrdersSeen = loop.Snapshot.PaidVisitIds.Count;
            };
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: P16 test listener failure"));
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "committed payment");
            loop.Step(0);
            Assert.That(observations, Is.EqualTo(new[] { 10L }));
            Assert.That(paidOrdersSeen, Is.EqualTo(1));
            Assert.That(loop.Economy, Is.SameAs(economy));
            AssertEconomy(10, 0, 10);
        }

        [UnityTest]
        public IEnumerator CupDisableRebindCannotPublishRefundBeforeRealSceneCleanup()
        {
            yield return Spawn();
            yield return Until(() => cups.VisibleOrders.Count == 1, "actual paid order ready on its table");
            AssertEconomy(10, 0, 10);
            Assert.That(customers.Snapshot, Has.Count.EqualTo(1));
            Assert.That(customers.Capacity.GetCapacities().Sum(c => c.Used), Is.GreaterThan(0));

            var visitsDuringCupDisable = -1;
            var probe = cups.VisibleOrders.Values.Single().AddComponent<EconomyCupDisableProbe>();
            probe.Disabled = () =>
            {
                visitsDuringCupDisable = customers.Snapshot.Count;
                loop.Configure(customers, employees, cups, time, adapter, decoration);
            };
            var atRefund = new List<(int visits, int usedCapacity, int employeeHandles, int orders, int cups)>();
            loop.EconomyChanged += () =>
            {
                if (loop != null && loop.Economy?.Snapshot.Balance == 0)
                    atRefund.Add((customers.Snapshot.Count, customers.Capacity.GetCapacities().Sum(c => c.Used),
                        employees.Snapshot.Count(e => e.HandleId != 0), loop.Snapshot.Orders.Count, cups.VisibleOrders.Count));
            };

            ConfirmChangedLayout();
            Assert.That(visitsDuringCupDisable, Is.EqualTo(1), "Real cup projection must reenter before customer cleanup.");
            Assert.That(atRefund, Has.Count.EqualTo(1), "The committed refund emits one owner notification.");
            Assert.That(atRefund.Single(), Is.EqualTo((0, 0, 0, 0, 0)),
                "Observers must see the refund after customer, capacity, staff, order and cup cleanup.");
            AssertEconomy(0, 0, 0);
        }

        [UnityTest]
        public IEnumerator EmptyReconfigureRotatesSessionIdentityAndSameConfigurationKeepsTheLedger()
        {
            var original = loop.Snapshot.SessionId;
            loop.Configure(customers, employees, cups, time, adapter, decoration);
            Assert.That(loop.Snapshot.SessionId, Is.EqualTo(original));
            Assert.That(loop.Economy, Is.SameAs(economy));

            ConfirmChangedLayout();
            yield return UntilReady();
            Assert.That(loop.Snapshot.Epoch, Is.EqualTo(2));
            Assert.That(economy.HasHistory, Is.False);

            var replacement = loop.gameObject.AddComponent<PickupCupDisplay>();
            replacement.Configure(CafeLoopRuntimeProof.Field<GameObject>(cups, "cupPrefab"),
                CafeLoopRuntimeProof.Field<Func<SurfaceSlotAddress, Transform>>(cups, "resolveConfirmedModule"));
            loop.Configure(customers, employees, replacement, time, adapter, decoration);
            Assert.That(loop.Snapshot.SessionId, Is.Not.EqualTo(original));
            Assert.That(loop.Snapshot.Epoch, Is.EqualTo(1));
            Assert.That(loop.Economy, Is.SameAs(economy));
            yield return UntilReady();
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "first real payment after empty rebuild");
            AssertEconomy(10, 0, 10);
            yield return Until(() => replacement.VisibleOrders.Count == 1, "real delivery to the newly configured display");
        }

        [UnityTest]
        public IEnumerator DisableEnableAndLayoutKeepHistoryWhileReplacementRemainsRejected()
        {
            yield return Spawn();
            var replacement = loop.gameObject.AddComponent<PickupCupDisplay>();
            var original = loop.Snapshot.SessionId;
            Assert.Throws<InvalidOperationException>(() => loop.Configure(customers, employees, replacement, time, adapter, decoration));
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "actual payment before rebinding");
            AssertEconomy(10, 0, 10);

            loop.enabled = false;
            loop.enabled = true;
            loop.Configure(customers, employees, cups, time, adapter, decoration);
            loop.ResumeBlockedFlow();
            Assert.That(loop.Economy, Is.SameAs(economy));
            Assert.That(loop.Snapshot.SessionId, Is.EqualTo(original));
            AssertEconomy(10, 0, 10);

            ConfirmChangedLayout();
            yield return UntilReady();
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            Assert.That(economy.HasHistory, Is.True);
            AssertEconomy(0, 0, 0);
            Assert.Throws<InvalidOperationException>(() => loop.Configure(customers, employees, replacement, time, adapter, decoration));
            Assert.That(loop.Snapshot.SessionId, Is.EqualTo(original));
            Assert.That(loop.Economy, Is.SameAs(economy));

            day.enabled = false;
            var wrongDay = loop.gameObject.AddComponent<BusinessDayController>();
            Assert.Throws<InvalidOperationException>(() =>
                wrongDay.Initialize(loop, new BusinessDaySettings(OpenSeconds, RestSeconds), clock.Read, true));
            UnityEngine.Object.DestroyImmediate(wrongDay);
            day.enabled = true;
            Assert.That(day.CanAdmitNow(), Is.True);
            Assert.That(economy.Snapshot.DayNumber, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SerializedPriceEditPreservesExistingRefundAndAppliesToANewCafe()
        {
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "paid before serialized price edit");
            AssertEconomy(10, 0, 10);
            var data = new SerializedObject(loop);
            data.FindProperty("coffeePrice").longValue = 25;
            data.ApplyModifiedPropertiesWithoutUndo();
            loop.Configure(customers, employees, cups, time, adapter, decoration);
            Assert.That(loop.Economy, Is.SameAs(economy));

            ConfirmChangedLayout();
            AssertEconomy(0, 0, 0);
            yield return UntilReady();
            var oldEconomy = economy;
            var oldSession = loop.Snapshot.SessionId;
            var host = loop.gameObject;
            UnityEngine.Object.DestroyImmediate(day);
            UnityEngine.Object.DestroyImmediate(loop);
            ConfigureRuntimeCafe(host, 25);
            yield return UntilReady();
            loop.ResumeBlockedFlow(); // Retiring the old owner held the reused runtime components.
            yield return null;
            yield return Spawn();
            var newVisit = customers.Snapshot.Single().VisitId;
            yield return Until(() => loop.Snapshot.PaidVisitIds.Contains(newVisit), "actual new Cafe cashier payment");
            var order = loop.Snapshot.Orders.Values.Single();
            Assert.That(order.CustomerId, Is.EqualTo(newVisit));
            Assert.That(order.ProductId, Is.EqualTo("coffee"));
            Assert.That(loop.Snapshot.SessionId, Is.Not.EqualTo(oldSession));
            Assert.That(economy, Is.Not.SameAs(oldEconomy));
            Assert.That(oldEconomy.Snapshot.Balance, Is.Zero);
            AssertEconomy(25, 0, 25);
        }

        private void AssertEmptyCafe()
        {
            Assert.That(loop.GetDrainSnapshot().IsDrained, Is.True, loop.GetDrainSnapshot().Reason);
            Assert.That(customers.Snapshot, Is.Empty);
            Assert.That(customers.Capacity.GetCapacities().All(value => value.Used == 0), Is.True);
            Assert.That(employees.AreEmployeesAtWorkStations(out var reason), Is.True, reason);
        }

        private void AssertReport(long number, long sold, long revenue)
        {
            Assert.That(economy.TryGetReport(number, out var report), Is.True, "Archived Day " + number);
            Assert.That(report.DayNumber, Is.EqualTo(number));
            Assert.That(report.SoldCount, Is.EqualTo(sold));
            Assert.That(report.NetRevenue, Is.EqualTo(revenue));
        }
    }
}
#endif

