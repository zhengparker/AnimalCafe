#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AnimalCafe.CafeLoop;
using AnimalCafe.Capacity;
using AnimalCafe.Core.Time;
using AnimalCafe.Customers;
using AnimalCafe.Employees;
using AnimalCafe.Navigation;
using AnimalCafe.Orders;
using AnimalCafe.Tests.PlayMode.Phase14;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AnimalCafe.Tests.PlayMode.Phase16
{
    public sealed class EconomyIntegrationTests : EconomyTestSupport
    {
        [UnityTest] public IEnumerator ChangedDecorationRefundsActualWorkingOrder() => RefundAt(CafeWorkStage.Working);
        [UnityTest] public IEnumerator ChangedDecorationRefundsActualPreparedOrder() => RefundAt(CafeWorkStage.Prepared);
        [UnityTest] public IEnumerator ChangedDecorationRefundsActualReadyOrder() => RefundAt(CafeWorkStage.Delivered);

        [UnityTest]
        public IEnumerator RealPaymentCollectionAndExitKeepOneSale()
        {
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "actual cashier payment");
            var visit = loop.Snapshot.PaidVisitIds.Single();
            AssertEconomy(10, 0, 10);
            yield return Until(ReadyOnTable, "actual delivery and visible table cup");
            AssertEconomy(10, 0, 10);

            loop.HoldCollection = false;
            yield return Until(() => loop.Snapshot.CollectedExitVisitIds.Contains(visit), "actual collection before exit");
            Assert.That(loop.Snapshot.Orders.Values.Single().State, Is.EqualTo(OrderState.Completed));
            Assert.That(customers.CafeSnapshot.Single(v => v.VisitId == visit).ExitArrived, Is.False);
            AssertEconomy(10, 1, 10);
            yield return WaitForActualExit(visit);
            AssertEconomy(10, 1, 10);
        }

        [UnityTest]
        public IEnumerator ViewOnlyAndCancelledPreviewKeepTheOriginalPaidReadyOrder()
        {
            yield return Spawn();
            yield return Until(ReadyOnTable, "actual Ready order before either decoration visit");
            var before = loop.Snapshot;
            var revision = adapter.Revision;
            var version = decoration.CompletedLayoutChangeVersion;
            var key = before.Orders.Keys.Single();
            var cup = cups.VisibleOrders[key];

            decoration.EnterDecorationMode();
            decoration.ExitDecorationMode();
            AssertUnchangedReadyOrder();
            decoration.EnterDecorationMode();
            RotateMachinePreview();
            decoration.CancelFunctionalSurfacePreview();
            decoration.ExitDecorationMode();
            AssertUnchangedReadyOrder();

            loop.HoldCollection = false;
            yield return Until(() => loop.Snapshot.CollectedExitVisitIds.Count == 1, "original order collected after Cancel Preview");
            yield return WaitForActualExit(before.PaidVisitIds.Single());
            AssertEconomy(10, 1, 10);

            void AssertUnchangedReadyOrder()
            {
                Assert.That(decoration.CompletedLayoutChangeVersion, Is.EqualTo(version));
                Assert.That(adapter.Revision, Is.EqualTo(revision));
                Assert.That(loop.Snapshot.Epoch, Is.EqualTo(before.Epoch));
                Assert.That(loop.Snapshot.Orders.Keys.Single(), Is.EqualTo(key));
                Assert.That(loop.Snapshot.Delivery.Single(), Is.EqualTo(before.Delivery.Single()));
                Assert.That(cups.VisibleOrders[key], Is.SameAs(cup));
                AssertEconomy(10, 0, 10);
            }
        }

        [UnityTest]
        public IEnumerator ChangedDecorationPreservesCollectedActorCupAndCapacityUntilActualExit()
        {
            yield return Spawn();
            yield return Until(ReadyOnTable, "actual delivery before collection");
            loop.HoldCollection = false;
            yield return Until(() => loop.Snapshot.CollectedExitVisitIds.Count == 1, "actually collected, still inside");
            var visit = loop.Snapshot.CollectedExitVisitIds.Single();
            Assert.That(loop.Snapshot.Orders.Values.Single().State, Is.EqualTo(OrderState.Completed));
            var body = world.RegisteredActors.Single(a => a.ActorId == visit);
            var cup = body.GetComponentsInChildren<Transform>(true).Single(t => t.name == "CustomerHeldCup");
            var capacity = customers.Capacity;
            var token = capacity.GetReservations().Single(r => r.OwnerId == visit && r.Kind == CapacityKind.TotalCustomers).Token;
            var epoch = loop.Snapshot.Epoch;
            var pose = body.transform.position;
            time.SetPaused();
            body.enabled = false;

            for (var round = 0; round < 2; round++)
            {
                ConfirmChangedLayout();
                yield return null;
                Assert.That(loop.Snapshot.Epoch, Is.EqualTo(++epoch));
                Assert.That(loop.Snapshot.Orders, Is.Empty);
                Assert.That(loop.Snapshot.CollectedExitVisitIds, Is.EqualTo(new[] { visit }));
                Assert.That(world.RegisteredActors.Single(a => a.ActorId == visit), Is.SameAs(body));
                Assert.That(body.transform.position, Is.EqualTo(pose));
                Assert.That(body.GetComponentsInChildren<Transform>(true).Single(t => t.name == "CustomerHeldCup"), Is.SameAs(cup));
                Assert.That(cup.gameObject.activeInHierarchy, Is.True);
                Assert.That(customers.Capacity, Is.SameAs(capacity));
                Assert.That(capacity.GetReservations().Single(r => r.Token.Equals(token)).State, Is.EqualTo(ReservationState.Occupied));
                Assert.That(customers.CafeSnapshot.Single(v => v.VisitId == visit).ExitArrived, Is.False);
                AssertEconomy(10, 1, 10);
            }

            body.enabled = true;
            Assert.That(time.TrySetSpeed(GameSpeed.Normal), Is.True, time.ResumeBlockReason);
            yield return WaitForActualExit(visit);
            AssertEconomy(10, 1, 10);
        }

        [UnityTest]
        public IEnumerator BlockedBaristaKeepsPaymentAndRealRecoverySellsExactlyOnce()
        {
            yield return Spawn();
            // Read the live navigation request, then cancel it through its real port. The employee observes the real cancellation.
            var requests = CafeLoopRuntimeProof.Field<IDictionary>(world.Service, "byActor");
            yield return Until(() => Barista().State == EmployeeState.CarryingToPickUp && HasBaristaStage(CafeWorkStage.Prepared) &&
                requests.Contains(Barista().ActorId), "actual paid Prepared task with an active delivery request");
            var before = loop.Snapshot;
            var key = before.Orders.Keys.Single();
            var staff = Barista();
            var body = world.RegisteredActors.Single(a => a.ActorId == staff.ActorId);
            var request = requests[staff.ActorId];
            var requestId = (long)request.GetType().GetField("Id").GetValue(request);
            Assert.That(world.Service.Cancel(requestId), Is.True);
            yield return Until(() => Barista().State == EmployeeState.Blocked, "real employee Blocked state");
            Assert.That(employees.TryCaptureOrderCheckpoint(EmployeeRole.Barista, out var blocked), Is.True);
            Assert.That(blocked.Order, Is.EqualTo(key));
            Assert.That(blocked.Stage, Is.EqualTo(CafeWorkStage.Prepared));
            for (var frame = 0; frame < 300; frame++) yield return null;

            Assert.That(staff.ActorId, Is.EqualTo(Barista().ActorId));
            Assert.That(loop.Snapshot.Orders[key].State, Is.EqualTo(OrderState.Preparing));
            Assert.That(loop.Snapshot.Delivery, Is.Empty);
            Assert.That(loop.Snapshot.CollectedExitVisitIds, Is.Empty);
            Assert.That(employees.TryCaptureOrderCheckpoint(EmployeeRole.Barista, out var afterWait), Is.True);
            Assert.That(afterWait, Is.EqualTo(blocked));
            AssertEconomy(10, 0, 10);

            Assert.That(Barista().State, Is.EqualTo(EmployeeState.Blocked), "Recovery must wait for the explicit command.");
            loop.ResumeBlockedFlow();
            yield return Until(ReadyOnTable, "real recovered delivery");
            Assert.That(world.RegisteredActors.Single(a => a.ActorId == staff.ActorId), Is.SameAs(body));
            Assert.That(loop.Snapshot.Delivery.Single().Key, Is.EqualTo(key));
            Assert.That(loop.Snapshot.PaidVisitIds, Is.EqualTo(before.PaidVisitIds));
            AssertEconomy(10, 0, 10);
            loop.HoldCollection = false;
            yield return Until(() => loop.Snapshot.CollectedExitVisitIds.Count == 1, "actual collection after explicit recovery");
            yield return WaitForActualExit(before.PaidVisitIds.Single());
            AssertEconomy(10, 1, 10);
        }

        [UnityTest]
        public IEnumerator RejectedRefundLeavesRealSceneOrdersAndActorsBehindResumeGate()
        {
            yield return Spawn();
            yield return Until(ReadyOnTable, "real Ready order before refund rejection");
            var before = loop.Snapshot;
            var visit = before.PaidVisitIds.Single();
            var body = world.RegisteredActors.Single(a => a.ActorId == visit);
            var key = before.Orders.Keys.Single();
            var cup = cups.VisibleOrders[key];
            var reserved = customers.Capacity.GetReservations().Select(r => r.Token).ToArray();
            // Fault injection through the real ledger API gives Done a conflicting version for the old epoch.
            var conflicting = economy.RefundUncollected(before.SessionId, before.Epoch, decoration.CompletedLayoutChangeVersion + 2);
            Assert.That(conflicting.Changed, Is.True, conflicting.Reason);
            AssertEconomy(0, 0, 0);

            ConfirmChangedLayout();
            yield return null;
            loop.ResumeBlockedFlow();

            Assert.That(loop.Snapshot.Failure, Does.Contain("refund"));
            Assert.That(time.IsResumeBlocked, Is.True);
            Assert.That(time.TrySetSpeed(GameSpeed.Normal), Is.False);
            Assert.That(loop.CanProgress, Is.False);
            Assert.That(loop.Snapshot.Epoch, Is.EqualTo(before.Epoch));
            Assert.That(loop.Snapshot.Orders.Keys.Single(), Is.EqualTo(key));
            Assert.That(loop.Snapshot.Orders[key].State, Is.EqualTo(OrderState.ReadyForPickup));
            Assert.That(loop.Snapshot.Delivery.Single(), Is.EqualTo(before.Delivery.Single()));
            Assert.That(loop.Snapshot.PaidVisitIds, Is.EqualTo(before.PaidVisitIds));
            Assert.That(world.RegisteredActors.Single(a => a.ActorId == visit), Is.SameAs(body));
            Assert.That(cups.VisibleOrders[key], Is.SameAs(cup));
            CollectionAssert.AreEquivalent(reserved, customers.Capacity.GetReservations().Select(r => r.Token));
            AssertEconomy(0, 0, 0);
        }

        private IEnumerator RefundAt(CafeWorkStage stage)
        {
            CafeTaskEvent oldFinished = default;
            employees.IntegratedTaskEvent += value =>
            {
                if (value.Role == EmployeeRole.Cashier && value.Kind == CafeTaskEventKind.ServiceFinished && oldFinished.HandleId == 0)
                    oldFinished = value;
            };
            yield return Spawn();
            if (stage == CafeWorkStage.Delivered)
                yield return Until(ReadyOnTable, "actual Ready delivery on table");
            else
                yield return Until(() => HasBaristaStage(stage) && Barista().State ==
                    (stage == CafeWorkStage.Working ? EmployeeState.Working : EmployeeState.CarryingToPickUp), "actual Barista " + stage);
            var before = loop.Snapshot;
            var key = before.Orders.Keys.Single();
            var visit = before.PaidVisitIds.Single();
            Assert.That(oldFinished.Token.Epoch, Is.EqualTo(key.Epoch));
            Assert.That(before.Orders[key].State, Is.EqualTo(stage == CafeWorkStage.Delivered ? OrderState.ReadyForPickup : OrderState.Preparing));
            if (stage == CafeWorkStage.Working)
                Assert.That(before.Employees.Single(e => e.Role == EmployeeRole.Barista).RemainingWorkSeconds, Is.GreaterThan(0));
            if (stage == CafeWorkStage.Prepared)
            {
                var hand = world.RegisteredActors.Single(a => a.ActorId == Barista().ActorId);
                Assert.That(hand.GetComponentsInChildren<Transform>().Count(t => t.name == "EmployeeHeldCup"), Is.EqualTo(1));
                Assert.That(before.Delivery, Is.Empty);
            }
            Assert.That(before.CollectedExitVisitIds, Is.Empty);
            AssertEconomy(10, 0, 10);
            TestContext.WriteLine("Before Done: " + stage + ", " + before.Orders[key].State + ", balance 10, no collection.");

            ConfirmChangedLayout();

            Assert.That(loop.Snapshot.Epoch, Is.EqualTo(before.Epoch + 1));
            Assert.That(loop.Snapshot.Orders, Is.Empty);
            Assert.That(loop.Snapshot.Delivery, Is.Empty);
            Assert.That(cups.VisibleOrders, Is.Empty);
            Assert.That(customers.Snapshot, Is.Empty);
            Assert.That(customers.Capacity.GetCapacities().All(c => c.Used == 0), Is.True);
            Assert.That(loop.Economy, Is.SameAs(economy));
            AssertEconomy(0, 0, 0);
            yield return UntilReady();
            yield return Spawn();
            yield return Until(() => loop.Snapshot.PaidVisitIds.Count == 1, "new epoch real payment after refund");
            var next = loop.Snapshot.Orders.Keys.Single();
            Assert.That(next.SessionId, Is.EqualTo(key.SessionId));
            Assert.That(next.Epoch, Is.EqualTo(key.Epoch + 1));
            Assert.That(next.OrderId, Is.EqualTo(key.OrderId));
            Assert.That(loop.TryReplayRetiredTask(oldFinished, out var reason), Is.True, reason);
            yield return null;
            Assert.That(loop.Snapshot.Orders.Keys.Single(), Is.EqualTo(next));
            Assert.That(loop.Snapshot.PaidVisitIds, Does.Not.Contain(visit));
            AssertEconomy(10, 0, 10);
        }

        private bool ReadyOnTable() => loop.Snapshot.Delivery.Count == 1 && cups.VisibleOrders.Count == 1 &&
            loop.Snapshot.Orders.Values.Single().State == OrderState.ReadyForPickup;

        private bool HasBaristaStage(CafeWorkStage stage) => loop.Snapshot.Employees.Any(e => e.Role == EmployeeRole.Barista && e.Stage == stage);

        private EmployeeTaskSnapshot Barista() => employees.Snapshot.Single(e => e.Role == EmployeeRole.Barista);

        private IEnumerator WaitForActualExit(string visit)
        {
            yield return Until(() => customers.Snapshot.Count == 0 && loop.Snapshot.CollectedExitVisitIds.Count == 0, "actual exit and release of collected visit");
            Assert.That(world.RegisteredActors.Any(a => a.ActorId == visit), Is.False);
            Assert.That(customers.Capacity.GetCapacities().All(c => c.Used == 0), Is.True);
        }
    }
}
#endif
