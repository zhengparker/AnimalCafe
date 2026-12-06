using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AnimalCafe.CafeLoop;
using AnimalCafe.Capacity;
using AnimalCafe.Customers;
using AnimalCafe.Economy;
using AnimalCafe.Employees;
using AnimalCafe.Layout;
using AnimalCafe.Orders;
using AnimalCafe.Tests.EditMode.Phase14;
using NUnit.Framework;
using UnityEngine;

namespace AnimalCafe.Tests.EditMode.Phase16
{
    public sealed class EconomyBusinessCommitTests
    {
        private const string Visit = "a";
        private CafeLoopEnvironmentFake environment;
        private CafeLoopService service;
        private EconomyService economy;

        [TearDown]
        public void Cleanup()
        {
            if (environment != null) environment.OnProject = null;
            service?.Dispose();
        }

        [Test]
        public void PickupMovementRestoreAndCashierReplayKeepOnePayment()
        {
            StartCafe();
            environment.MoveAllowed = false;
            var finished = FinishCashier();
            Assert.That(service.Snapshot.PaidVisitIds, Is.EqualTo(new[] { Visit }));
            AssertEconomy(10, 0, 10);

            environment.MoveAllowed = true;
            service.ResumeBlocked();
            service.ReportTask(finished);
            service.Tick(0.1f);

            Assert.That(environment.PickupMoves, Is.EqualTo(new[] { Visit }));
            Assert.That(service.Snapshot.Orders.Count, Is.EqualTo(1));
            AssertEconomy(10, 0, 10);
        }

        [Test]
        public void SaleCountChangesOnlyWhenReadyOrderIsActuallyCollected()
        {
            StartCafe();
            FinishCashier();
            AssertEconomy(10, 0, 10);
            MakeReadyAtPickup();
            AssertEconomy(10, 0, 10);

            environment.CollectionAllowed = true;
            Assert.That(service.TryCollect(Visit, out var reason), Is.True, reason);
            Assert.That(service.Snapshot.Orders.Single().Value.State, Is.EqualTo(OrderState.Completed));
            AssertEconomy(10, 1, 10);
            Assert.That(service.TryCollect(Visit, out _), Is.False);
            AssertEconomy(10, 1, 10);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PaymentPreflightRejectsUnopenedDayOrOverflowBeforeOrderCreation(bool overflow)
        {
            var initialCoins = overflow ? long.MaxValue - 9 : 0;
            StartCafe(initialCoins, openDay: overflow);
            FinishCashier();

            Assert.That(service.Snapshot.Orders, Is.Empty);
            Assert.That(service.Snapshot.PaidVisitIds, Is.Empty);
            Assert.That(service.Snapshot.Employees.Single().Stage, Is.EqualTo(CafeWorkStage.Finished));
            Assert.That(environment.PickupMoves, Is.Empty);
            AssertEconomy(initialCoins, 0, 0);
        }

        [Test]
        public void RejectedCreateLeavesNoPaymentAndRestoredFinishedCashierChargesOnce()
        {
            StartCafe();
            var create = ReplaceOrderOperation("createOrder",
                new Func<OrderService, string, string, OrderResult>((orders, visit, product) => orders.Create("", product)));
            var finished = FinishCashier();

            Assert.That(service.Snapshot.Orders, Is.Empty);
            Assert.That(service.Snapshot.PaidVisitIds, Is.Empty);
            Assert.That(environment.PickupMoves, Is.Empty);
            AssertEconomy(0, 0, 0);

            ReplaceOrderOperation("createOrder", create);
            service.ResumeBlocked();
            var restored = environment.StartedCheckpoints.Last(checkpoint => checkpoint.Role == EmployeeRole.Cashier);
            Assert.That(restored.Stage, Is.EqualTo(CafeWorkStage.Finished));
            Assert.That(restored.RemainingWorkSeconds, Is.Zero);
            FinishCashier();
            service.ReportTask(finished);
            service.Tick(0.1f);

            Assert.That(service.Snapshot.Orders.Count, Is.EqualTo(1));
            AssertEconomy(10, 0, 10);
        }

        [Test]
        public void RejectedCompleteKeepsReadyDeliveryCapacityAndSaleCount()
        {
            var capacity = new CapacityService(64);
            Assert.That(CustomerAdmission.TryCreate(capacity, Visit, out var lease), Is.True);
            using (lease)
            {
                lease.MarkInside();
                lease.MarkQueued();
                lease.LeaveQueue();
                lease.MarkPickupWaiting();
                StartCafe();
                FinishCashier();
                MakeReadyAtPickup();
                var delivery = service.Snapshot.Delivery.Single();
                var complete = ReplaceOrderOperation("completeOrder",
                    new Func<OrderService, long, string, OrderResult>((orders, id, visit) => orders.Complete(id, "wrong-owner")));

                environment.CollectionAllowed = true;
                Assert.That(service.TryCollect(Visit, out _), Is.False);
                Assert.That(service.Snapshot.Orders.Single().Value.State, Is.EqualTo(OrderState.ReadyForPickup));
                Assert.That(service.Snapshot.Delivery.Single(), Is.EqualTo(delivery));
                Assert.That(service.Snapshot.CollectedExitVisitIds, Is.Empty);
                Assert.That(environment.ReservedVisits, Does.Contain(Visit));
                Assert.That(environment.ExitMoves, Is.Empty);
                Assert.That(capacity.GetCapacities().Select(value => value.Used), Is.EqualTo(new[] { 1, 0, 1 }));
                AssertEconomy(10, 0, 10);

                ReplaceOrderOperation("completeOrder", complete);
                service.ResumeBlocked();
                Assert.That(service.TryCollect(Visit, out var reason), Is.True, reason);
                AssertEconomy(10, 1, 10);
            }
        }

        [Test]
        public void RejectedCompleteLeavesReadyPaymentEligibleForDecorationRefund()
        {
            StartCafe();
            FinishCashier();
            MakeReadyAtPickup();
            ReplaceOrderOperation("completeOrder",
                new Func<OrderService, long, string, OrderResult>((orders, id, visit) => orders.Complete(id, "wrong-owner")));
            environment.CollectionAllowed = true;
            Assert.That(service.TryCollect(Visit, out var reason), Is.False);
            Assert.That(reason, Does.Contain("Complete"));
            Assert.That(service.Snapshot.Orders.Single().Value.State, Is.EqualTo(OrderState.ReadyForPickup));
            AssertEconomy(10, 0, 10);

            service.ClearOrdersForDecoration(1);

            Assert.That(service.Snapshot.Orders, Is.Empty);
            Assert.That(service.Snapshot.Delivery, Is.Empty);
            AssertEconomy(0, 0, 0);
        }

        [Test]
        public void CollectionPreflightPreservesReadyOrderIfLedgerPaymentWasAlreadyRefunded()
        {
            StartCafe();
            FinishCashier();
            MakeReadyAtPickup();
            var delivery = service.Snapshot.Delivery.Single();
            var key = delivery.Key;
            // 故障注入 / Give the loop a rejected ledger preflight while its local order is still Ready.
            Assert.That(economy.RefundUncollected(key.SessionId, key.Epoch, 1).Changed, Is.True);
            environment.CollectionAllowed = true;

            Assert.That(service.TryCollect(Visit, out _), Is.False);
            Assert.That(service.Snapshot.Orders.Single().Value.State, Is.EqualTo(OrderState.ReadyForPickup));
            Assert.That(service.Snapshot.Delivery.Single(), Is.EqualTo(delivery));
            Assert.That(service.Snapshot.CollectedExitVisitIds, Is.Empty);
            Assert.That(environment.ExitMoves, Is.Empty);
            AssertEconomy(0, 0, 0);
        }

        [Test]
        public void ThrowingCollectionProjectionSeesSaleAndVisualRetryKeepsOnePayment()
        {
            StartCafe();
            FinishCashier();
            MakeReadyAtPickup();
            environment.CollectionAllowed = true;
            EconomySnapshot atProjection = default;
            CafeLoopSnapshot atProjectionLoop = null;
            environment.OnProject = () =>
            {
                atProjection = economy.Snapshot;
                atProjectionLoop = service.Snapshot;
                throw new InvalidOperationException("renderer unavailable");
            };

            Assert.That(service.TryCollect(Visit, out var reason), Is.True, reason);
            Assert.That(atProjectionLoop.Orders.Single().Value.State, Is.EqualTo(OrderState.Completed));
            Assert.That(atProjectionLoop.Delivery, Is.Empty);
            Assert.That(atProjection.SoldCount, Is.EqualTo(1));
            Assert.That(service.Snapshot.Failure, Does.Contain("renderer unavailable"));

            environment.OnProject = null;
            service.Tick(0.1f);
            Assert.That(service.Snapshot.Failure, Is.Empty);
            Assert.That(environment.LastProjection, Is.Empty);
            Assert.That(service.TryCollect(Visit, out _), Is.False);
            AssertEconomy(10, 1, 10);

            service.ClearOrdersForDecoration(1);
            Assert.That(service.Snapshot.Orders, Is.Empty);
            Assert.That(service.Snapshot.CollectedExitVisitIds, Does.Contain(Visit));
            AssertEconomy(10, 1, 10);
        }

        [Test]
        public void CollectionProjectionPublishesSaleBeforeSynchronousDecoration()
        {
            StartCafe();
            FinishCashier();
            MakeReadyAtPickup();
            environment.CollectionAllowed = true;
            CafeLoopSnapshot atProjection = null;
            EconomySnapshot economyAtProjection = default;
            environment.OnProject = () =>
            {
                if (atProjection != null) return;
                atProjection = service.Snapshot;
                economyAtProjection = economy.Snapshot;
                service.ClearOrdersForDecoration(1);
            };

            Assert.That(service.TryCollect(Visit, out var reason), Is.True, reason);

            Assert.That(atProjection.Orders.Single().Value.State, Is.EqualTo(OrderState.Completed));
            Assert.That(atProjection.CollectedExitVisitIds, Does.Contain(Visit));
            Assert.That(economyAtProjection.SoldCount, Is.EqualTo(1));
            Assert.That(service.Snapshot.Epoch, Is.EqualTo(2));
            Assert.That(service.Snapshot.CollectedExitVisitIds, Does.Contain(Visit));
            Assert.That(environment.ExitMoves, Is.Empty);
            AssertEconomy(10, 1, 10);
        }

        [Test]
        public void PickupMovementCanSeePendingPaymentBeforeSynchronousDecoration()
        {
            CafeLoopSnapshot atMove = null;
            EconomySnapshot economyAtMove = default;
            EconomyResult pendingAtMove = default;
            StartCafe(onPickup: () =>
            {
                atMove = service.Snapshot;
                economyAtMove = economy.Snapshot;
                pendingAtMove = economy.CheckCollection(atMove.Orders.Single().Key);
                service.ClearOrdersForDecoration(1);
            });

            FinishCashier();

            Assert.That(atMove.PaidVisitIds, Is.EqualTo(new[] { Visit }));
            Assert.That(economyAtMove.Balance, Is.EqualTo(10));
            Assert.That(economyAtMove.SoldCount, Is.Zero);
            Assert.That(economyAtMove.NetRevenue, Is.EqualTo(10));
            Assert.That(pendingAtMove.Succeeded, Is.True, pendingAtMove.Reason);
            Assert.That(service.Snapshot.Epoch, Is.EqualTo(2));
            Assert.That(service.Snapshot.Orders, Is.Empty);
            AssertEconomy(0, 0, 0);
        }

        [Test]
        public void ChangedDecorationRefundsOnlyTwoUncollectedPaymentsInMixedBatch()
        {
            StartCafe();
            FinishCashier();
            MakeReadyAtPickup();
            environment.CollectionAllowed = true;
            Assert.That(service.TryCollect(Visit, out var reason), Is.True, reason);
            environment.CollectionAllowed = false;
            QueueVisit("b");
            FinishCashier();
            QueueVisit("c");
            FinishCashier();
            Assert.That(service.Snapshot.Orders.Values.Count(order => order.State == OrderState.Waiting), Is.EqualTo(2));
            Assert.That(service.Snapshot.Orders.Values.Count(order => order.State == OrderState.Completed), Is.EqualTo(1));
            AssertEconomy(30, 1, 30);

            service.ClearOrdersForDecoration(2);

            Assert.That(service.Snapshot.Epoch, Is.EqualTo(2));
            Assert.That(service.Snapshot.Orders, Is.Empty);
            Assert.That(service.Snapshot.CollectedExitVisitIds, Is.EqualTo(new[] { Visit }));
            AssertEconomy(10, 1, 10);
        }

        [Test]
        public void ChangedDecorationRefundsClaimedOrderWhenBaristaDispatchWasRejected()
        {
            StartCafe();
            environment.StartAllowed = false;
            FinishCashier();
            Assert.That(service.Snapshot.Orders.Values.Single().State, Is.EqualTo(OrderState.Claimed));
            Assert.That(service.Snapshot.Status, Is.EqualTo("Blocked"));
            AssertEconomy(10, 0, 10);

            service.ClearOrdersForDecoration(1);

            Assert.That(service.Snapshot.Orders, Is.Empty);
            AssertEconomy(0, 0, 0);
        }

        [Test]
        public void RefundRetiresOldEpochDespiteSameVersionReentryAndAllowsNewOrderIdOne()
        {
            StartCafe();
            var oldFinished = FinishCashier();
            var oldKey = service.Snapshot.Orders.Keys.Single();
            CafeLoopSnapshot atProjection = null;
            EconomySnapshot economyAtProjection = default;
            environment.OnProject = () =>
            {
                atProjection = service.Snapshot;
                economyAtProjection = economy.Snapshot;
                service.ClearOrdersForDecoration(2);
            };

            service.ClearOrdersForDecoration(2);

            environment.OnProject = null;
            Assert.That(atProjection.Epoch, Is.EqualTo(oldKey.Epoch + 1));
            Assert.That(atProjection.Orders, Is.Empty);
            Assert.That(economyAtProjection.Balance, Is.Zero, "The entire refund must precede external projection.");
            environment.VisitValues.Clear(); // The Scene owner removes old visits after service cleanup.
            QueueVisit("b");
            FinishCashier();
            var newKey = service.Snapshot.Orders.Keys.Single();
            Assert.That(newKey.SessionId, Is.EqualTo(oldKey.SessionId));
            Assert.That(newKey.Epoch, Is.EqualTo(oldKey.Epoch + 1));
            Assert.That(newKey.OrderId, Is.EqualTo(oldKey.OrderId));
            service.ClearOrdersForDecoration(2);
            service.ClearOrdersForDecoration(1);
            service.ReportTask(oldFinished);
            service.Tick(0.1f);

            Assert.That(service.Snapshot.Orders.Keys, Is.EqualTo(new[] { newKey }));
            Assert.That(service.Snapshot.PaidVisitIds, Is.EqualTo(new[] { "b" }));
            Assert.That(economy.CheckCollection(oldKey).Succeeded, Is.False);
            Assert.That(economy.CheckCollection(newKey).Succeeded, Is.True);
            AssertEconomy(10, 0, 10);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DivergedLedgerBlocksCashierBeforeCreatingAnOrder(bool retireEpoch)
        {
            StartCafe();
            var firstKey = new CafeOrderKey(service.Snapshot.SessionId, service.Snapshot.Epoch, 1);
            // 故障前提 / Diverge only the injected ledger through its public API.
            var fault = retireEpoch
                ? economy.RefundUncollected(firstKey.SessionId, firstKey.Epoch, 1)
                : economy.RecordPayment(firstKey, 1, "coffee");
            Assert.That(fault.Changed, Is.True);
            var before = economy.Snapshot;

            Assert.DoesNotThrow(() => FinishCashier());
            for (int i = 0; i < 3; i++) service.Tick(0.1f);

            var cafe = service.Snapshot;
            Assert.That(cafe.Status, Is.EqualTo("Blocked"));
            Assert.That(cafe.Failure, Does.Contain(retireEpoch ? "epoch" : "payment count"));
            Assert.That(cafe.Orders, Is.Empty);
            Assert.That(cafe.PaidVisitIds, Is.Empty);
            Assert.That(cafe.Delivery, Is.Empty);
            Assert.That(environment.PickupMoves, Is.Empty);
            Assert.That(economy.CheckCollection(firstKey).Succeeded, Is.EqualTo(!retireEpoch));
            AssertEconomy(before.Balance, before.SoldCount, before.NetRevenue);
        }

        [Test]
        public void LedgerRefundRejectionPreservesOrdersDeliveryAndEpoch()
        {
            StartCafe();
            FinishCashier();
            MakeReadyAtPickup();
            var before = service.Snapshot;
            // 故障注入 / Diverge the ledger via its public API so the real refund rejects this layout version.
            Assert.That(economy.RefundUncollected(before.SessionId, before.Epoch, 2).Changed, Is.True);

            Assert.That(() => service.ClearOrdersForDecoration(1), Throws.InvalidOperationException.With.Message.Contains("refund"));

            Assert.That(service.Snapshot.Epoch, Is.EqualTo(before.Epoch));
            Assert.That(service.Snapshot.Orders, Is.EqualTo(before.Orders));
            Assert.That(service.Snapshot.Delivery, Is.EqualTo(before.Delivery));
            Assert.That(service.Snapshot.PaidVisitIds, Is.EqualTo(before.PaidVisitIds));
            AssertEconomy(0, 0, 0);
        }

        private void StartCafe(long initialCoins = 0, bool openDay = true, Action onPickup = null)
        {
            environment = new CafeLoopEnvironmentFake { CollectionAllowed = false };
            economy = new EconomyService(new EconomySettings(initialCoins));
            if (openDay) Assert.That(economy.BeginDay(1).Succeeded, Is.True);
            var port = onPickup == null ? (ICafeLoopEnvironment)environment : new PickupProbe(environment, onPickup);
            service = new CafeLoopService("session", port, economy);
            QueueVisit(Visit);
        }

        private void QueueVisit(string id)
        {
            environment.VisitValues.Add(new CafeVisitSnapshot(id, CustomerVisitState.Queued, Vector3.zero,
                counterArrived: true, layoutRevision: 7));
            service.Tick(0.1f);
        }

        private CafeTaskEvent FinishCashier()
        {
            var finished = TaskEvent(EmployeeRole.Cashier, CafeTaskEventKind.ServiceFinished, CafeWorkStage.Finished);
            service.ReportTask(finished);
            environment.IdleRoles.Add(EmployeeRole.Cashier);
            service.Tick(0.1f);
            return finished;
        }

        private void MakeReadyAtPickup()
        {
            environment.VisitValues[0] = new CafeVisitSnapshot(Visit, CustomerVisitState.PickupService, Vector3.zero,
                counterArrived: true, pickupArrived: true, layoutRevision: 7);
            var arrival = TaskEvent(EmployeeRole.Barista, CafeTaskEventKind.DeliveryArrived, CafeWorkStage.Prepared, 71);
            service.ReportTask(arrival);
            Assert.That(service.TryCommitDelivery(arrival, CafeDeliveryStoreTests.Slot, out var reason), Is.True, reason);
        }

        private CafeTaskEvent TaskEvent(EmployeeRole role, CafeTaskEventKind kind, CafeWorkStage stage, long requestId = 0)
        {
            var index = environment.StartedCheckpoints.FindLastIndex(checkpoint => checkpoint.Role == role);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "The real cafe service must dispatch this employee first.");
            var token = environment.StartedTokens[index];
            var saved = environment.StartedCheckpoints[index];
            return new CafeTaskEvent(token, role, environment.EmployeeId(role), token.Sequence * 10 + token.Attempt,
                requestId, 1, 7, kind, new CafeWorkCheckpoint(role, saved.VisitId, saved.Order, stage, 0));
        }

        private Delegate ReplaceOrderOperation(string field, Delegate replacement)
        {
            var info = typeof(CafeLoopService).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(info, Is.Not.Null);
            var original = (Delegate)info.GetValue(service);
            info.SetValue(service, replacement);
            return original;
        }

        private void AssertEconomy(long balance, long sold, long revenue)
        {
            var snapshot = economy.Snapshot;
            Assert.That(snapshot.Balance, Is.EqualTo(balance), "Balance");
            Assert.That(snapshot.SoldCount, Is.EqualTo(sold), "Sold count");
            Assert.That(snapshot.NetRevenue, Is.EqualTo(revenue), "Net revenue");
        }

        private sealed class PickupProbe : ICafeLoopEnvironment
        {
            private readonly CafeLoopEnvironmentFake inner;
            private readonly Action onPickup;

            internal PickupProbe(CafeLoopEnvironmentFake inner, Action onPickup)
            {
                this.inner = inner;
                this.onPickup = onPickup;
            }

            public bool CanProgress => inner.CanProgress;
            public IReadOnlyList<CafeVisitSnapshot> Visits => inner.Visits;
            public bool IsEmployeeIdle(EmployeeRole role) => inner.IsEmployeeIdle(role);
            public string EmployeeId(EmployeeRole role) => inner.EmployeeId(role);
            public bool TryReservePickup(string id, out string reason) => inner.TryReservePickup(id, out reason);
            public void ReleasePickupAssignment(string id) => inner.ReleasePickupAssignment(id);
            public bool TryMoveToPickup(string id, out string reason)
            {
                onPickup();
                return inner.TryMoveToPickup(id, out reason);
            }
            public bool TryMoveToExit(string id, bool collected, out string reason) => inner.TryMoveToExit(id, collected, out reason);
            public bool TryStartWork(CafeTaskToken token, CafeWorkCheckpoint checkpoint, out string reason) =>
                inner.TryStartWork(token, checkpoint, out reason);
            public bool IsCurrentDeliveryArrival(CafeTaskEvent arrival, SurfaceSlotAddress address) =>
                inner.IsCurrentDeliveryArrival(arrival, address);
            public bool CanCollect(string id, CafeOrderKey key) => inner.CanCollect(id, key);
            public void ProjectDeliveries(IReadOnlyList<CafeDeliverySnapshot> deliveries) => inner.ProjectDeliveries(deliveries);
        }
    }
}
