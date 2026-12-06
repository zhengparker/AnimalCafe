using System.Collections.Generic;
using AnimalCafe.Economy;
using NUnit.Framework;
using static AnimalCafe.Tests.EditMode.Phase16.EconomyServiceTests;

namespace AnimalCafe.Tests.EditMode.Phase16
{
    public sealed class EconomyDayBoundaryTests
    {
        [Test]
        public void CloseArchivesTheCurrentDayOnceAndNextDayStartsFresh()
        {
            var economy = OpenLedger();
            AssertChanged(economy.RecordPayment(Key(1), 1, "coffee"));
            AssertChanged(economy.RecordCollection(Key(1)));

            // P15 Open/Closing 都同步同一个 Day；接点在 Task 4 测试。
            AssertUnchanged(economy.BeginDay(1));
            AssertChanged(economy.RecordPayment(Key(2), 1, "coffee"));
            AssertChanged(economy.RecordCollection(Key(2)));
            Assert.That(economy.Reports, Is.Empty);
            AssertChanged(economy.CloseDay(1));
            AssertUnchanged(economy.CloseDay(1));
            Assert.That(economy.Reports.Count, Is.EqualTo(1));
            AssertReport(economy, 1, 2, 20);

            AssertChanged(economy.BeginDay(2));
            AssertUnchanged(economy.BeginDay(2));
            AssertSnapshot(economy, 20, 2, 0, 0);
            AssertFailure(economy.RecordPayment(Key(3), 1, "coffee"));
            AssertUnchanged(economy.RecordPayment(Key(2), 1, "coffee"));
            AssertChanged(economy.RecordPayment(Key(3), 2, "coffee"));
            AssertSnapshot(economy, 30, 2, 0, 10);
            AssertReport(economy, 1, 2, 20);
        }

        [Test]
        public void DayTransitionsRejectSkipsAndReopening()
        {
            var economy = new EconomyService(new EconomySettings());
            AssertFailure(economy.BeginDay(0));
            AssertFailure(economy.BeginDay(2));
            AssertFailure(economy.CloseDay(1));
            AssertSnapshot(economy, 0, 0, 0, 0);
            Assert.That(economy.Reports, Is.Empty);
            AssertChanged(economy.BeginDay(1));
            AssertFailure(economy.BeginDay(2));
            AssertFailure(economy.CloseDay(2));
            AssertSnapshot(economy, 0, 1, 0, 0);

            AssertChanged(economy.CloseDay(1));
            AssertFailure(economy.BeginDay(1));
            AssertFailure(economy.BeginDay(3));
            AssertFailure(economy.CheckPayment(1));
            Assert.That(economy.HasHistory, Is.True);
            AssertReport(economy, 1, 0, 0);
            AssertSnapshot(economy, 0, 1, 0, 0);

            AssertChanged(economy.BeginDay(2));
            AssertFailure(economy.BeginDay(1));
            AssertFailure(economy.CloseDay(1));
            Assert.That(economy.Reports.Count, Is.EqualTo(1));
            AssertSnapshot(economy, 0, 2, 0, 0);
        }

        [Test]
        public void CloseWaitsForEveryPaidOrderToBeCollectedOrRefunded()
        {
            var economy = OpenLedger();
            AssertChanged(economy.RecordPayment(Key(1), 1, "coffee"));
            AssertChanged(economy.RecordPayment(Key(2), 1, "coffee"));
            AssertChanged(economy.RecordCollection(Key(1)));

            AssertFailure(economy.CloseDay(1));
            Assert.That(economy.Reports, Is.Empty);
            AssertUnchanged(economy.CheckCollection(Key(2)));
            AssertSnapshot(economy, 20, 1, 1, 20);

            AssertChanged(economy.RefundUncollected("cafe", 1, 1));
            AssertChanged(economy.CloseDay(1));
            AssertFailure(economy.RecordCollection(Key(2)));
            AssertReport(economy, 1, 1, 10);
            AssertSnapshot(economy, 10, 1, 1, 10);
        }

        [Test]
        public void ClosedDayIsImmutable()
        {
            var economy = OpenLedger();
            var firstOrder = Key(1);
            var refunded = Key(2);
            AssertChanged(economy.RecordPayment(firstOrder, 1, "coffee"));
            AssertChanged(economy.RecordPayment(refunded, 1, "coffee"));
            AssertChanged(economy.RecordCollection(firstOrder));
            AssertChanged(economy.RefundUncollected("cafe", 1, 4));
            AssertChanged(economy.CloseDay(1));

            var firstSnapshot = economy.Snapshot;
            var firstReports = economy.Reports;
            Assert.That(economy.TryGetReport(1, out var firstReport), Is.True);
            if (firstReports is IList<DailyReportSnapshot> list)
                Assert.Throws<System.NotSupportedException>(() => list.Clear());
            Assert.That(economy.TryGetReport(2, out _), Is.False);
            AssertUnchanged(economy.RecordPayment(firstOrder, 1, "coffee"));
            AssertFailure(economy.CheckCollection(firstOrder));
            AssertUnchanged(economy.RecordCollection(firstOrder));
            AssertFailure(economy.RecordCollection(refunded));
            AssertUnchanged(economy.RefundUncollected("cafe", 1, 4));
            AssertFailure(economy.RefundUncollected("cafe", 1, 5));
            AssertSnapshot(economy, 10, 1, 1, 10);

            AssertChanged(economy.BeginDay(2));
            AssertChanged(economy.RecordPayment(Key(1, 2), 2, "coffee"));
            AssertChanged(economy.RecordPayment(Key(2, 2), 2, "coffee"));
            AssertChanged(economy.RecordCollection(Key(1, 2)));
            AssertChanged(economy.RecordCollection(Key(2, 2)));
            AssertChanged(economy.CloseDay(2));

            Assert.That(firstSnapshot.Balance, Is.EqualTo(10));
            Assert.That(firstSnapshot.DayNumber, Is.EqualTo(1));
            Assert.That(firstSnapshot.SoldCount, Is.EqualTo(1));
            Assert.That(firstSnapshot.NetRevenue, Is.EqualTo(10));
            Assert.That(firstReports.Count, Is.EqualTo(1));
            Assert.That(firstReport.DayNumber, Is.EqualTo(1));
            Assert.That(firstReport.SoldCount, Is.EqualTo(1));
            Assert.That(firstReport.NetRevenue, Is.EqualTo(10));
            Assert.That(economy.Reports.Count, Is.EqualTo(2));
            AssertReport(economy, 1, 1, 10);
            AssertReport(economy, 2, 2, 20);
        }

        [Test]
        public void EmptyCleanupRetiresEpochBeforeOpeningAndDuringRest()
        {
            var economy = new EconomyService(new EconomySettings());
            AssertChanged(economy.RefundUncollected("cafe", 1, 4));
            AssertUnchanged(economy.RefundUncollected("cafe", 1, 4));
            Assert.That(economy.HasHistory, Is.False);
            AssertSnapshot(economy, 0, 0, 0, 0);

            AssertChanged(economy.BeginDay(1));
            AssertFailure(economy.RecordPayment(Key(1), 1, "coffee"));
            AssertChanged(economy.RecordPayment(Key(1, 2), 1, "coffee"));
            AssertChanged(economy.RecordCollection(Key(1, 2)));
            AssertChanged(economy.CloseDay(1));

            AssertChanged(economy.RefundUncollected("cafe", 2, 5));
            AssertSnapshot(economy, 10, 1, 1, 10);
            AssertReport(economy, 1, 1, 10);
            AssertChanged(economy.BeginDay(2));
            AssertFailure(economy.RecordPayment(Key(2, 2), 2, "coffee"));
            AssertChanged(economy.RecordPayment(Key(1, 3), 2, "coffee"));
            AssertSnapshot(economy, 20, 2, 0, 10);
        }

        [Test]
        public void ReadingGrowingHistoryDuringTheNextDayDoesNotChangeTheLedger()
        {
            var economy = OpenLedger();
            for (var day = 1; day <= 60; day++)
            {
                if (day > 1)
                    AssertChanged(economy.BeginDay(day));
                AssertChanged(economy.RecordPayment(Key(day * 2 - 1), day, "coffee"));
                AssertChanged(economy.RecordPayment(Key(day * 2), day, "coffee"));
                AssertChanged(economy.RecordCollection(Key(day * 2 - 1)));
                AssertChanged(economy.RecordCollection(Key(day * 2)));
                AssertChanged(economy.CloseDay(day));
            }

            AssertChanged(economy.BeginDay(61));
            AssertChanged(economy.RecordPayment(Key(121), 61, "coffee"));
            for (var read = 0; read < 4; read++)
            {
                Assert.That(economy.Reports.Count, Is.EqualTo(60));
                Assert.That(economy.Reports[0].DayNumber, Is.EqualTo(1));
                Assert.That(economy.Reports[59].DayNumber, Is.EqualTo(60));
                AssertReport(economy, 30, 2, 20);
                Assert.That(economy.TryGetReport(0, out _), Is.False);
                Assert.That(economy.TryGetReport(61, out _), Is.False);
                Assert.That(economy.TryGetReport(long.MaxValue, out _), Is.False);
                AssertSnapshot(economy, 1210, 61, 0, 10);
            }

            AssertUnchanged(economy.RecordPayment(Key(1), 1, "coffee"));
            AssertChanged(economy.RecordCollection(Key(121)));
            AssertChanged(economy.CloseDay(61));
            AssertReport(economy, 61, 1, 10);
            AssertSnapshot(economy, 1210, 61, 1, 10);
        }

        private static void AssertReport(EconomyService economy, long day, long sold, long revenue)
        {
            Assert.That(economy.TryGetReport(day, out var report), Is.True);
            Assert.That(report.DayNumber, Is.EqualTo(day));
            Assert.That(report.SoldCount, Is.EqualTo(sold));
            Assert.That(report.NetRevenue, Is.EqualTo(revenue));
        }
    }
}
