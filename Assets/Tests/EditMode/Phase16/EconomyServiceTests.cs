using System;
using AnimalCafe.CafeLoop;
using AnimalCafe.Economy;
using NUnit.Framework;

namespace AnimalCafe.Tests.EditMode.Phase16
{
    public sealed class EconomyServiceTests
    {
        private const string CafeSession = "cafe";
        private const string Coffee = "coffee";

        [Test]
        public void NewSessionRequiresAnOpenDayToTakeCoins()
        {
            var economy = new EconomyService(new EconomySettings());
            var key = Key(1);
            AssertSnapshot(economy, 0, 0, 0, 0);
            Assert.That(economy.HasHistory, Is.False);
            Assert.That(economy.Reports, Is.Empty);
            AssertFailure(economy.CheckPayment(1));
            AssertFailure(economy.RecordPayment(key, 1, Coffee));
            AssertSnapshot(economy, 0, 0, 0, 0);
            Assert.That(economy.HasHistory, Is.False);

            AssertChanged(economy.BeginDay(1));
            Assert.That(economy.HasHistory, Is.False);
            AssertUnchanged(economy.CheckPayment(1));
            AssertUnchanged(economy.CheckPayment(1));
            AssertSnapshot(economy, 0, 1, 0, 0);
            AssertChanged(economy.RecordPayment(key, 1, Coffee));
            AssertSnapshot(economy, 10, 1, 0, 10);
            Assert.That(economy.HasHistory, Is.True);
        }

        [Test]
        public void PaymentIsIdempotent()
        {
            var economy = OpenLedger();
            var key = Key(1);

            AssertChanged(economy.RecordPayment(key, 1, Coffee));
            AssertSnapshot(economy, 10, 1, 0, 10);
            AssertUnchanged(economy.RecordPayment(key, 1, Coffee));
            AssertFailure(economy.RecordPayment(key, 1, "tea"));
            AssertFailure(economy.RecordPayment(key, 2, Coffee));
            AssertSnapshot(economy, 10, 1, 0, 10);
        }

        [Test]
        public void OnlyPaidCollectionIncreasesTheSoldCount()
        {
            var economy = OpenLedger();
            var key = Key(1);
            AssertFailure(economy.CheckCollection(key));
            AssertFailure(economy.RecordCollection(key));
            AssertChanged(economy.RecordPayment(key, 1, Coffee));
            AssertSnapshot(economy, 10, 1, 0, 10);

            AssertUnchanged(economy.CheckCollection(key));
            AssertUnchanged(economy.CheckCollection(key));
            AssertSnapshot(economy, 10, 1, 0, 10);
            AssertChanged(economy.RecordCollection(key));
            AssertFailure(economy.CheckCollection(key));
            AssertUnchanged(economy.RecordCollection(key));
            AssertSnapshot(economy, 10, 1, 1, 10);
        }

        [Test]
        public void RefundClearsAllUncollectedPayments()
        {
            var economy = OpenLedger();
            for (var orderId = 1; orderId <= 5; orderId++)
                AssertChanged(economy.RecordPayment(Key(orderId), 1, Coffee));
            AssertSnapshot(economy, 50, 1, 0, 50);

            // 纯 ledger 只认真实领取事实，制作或配送阶段由 CafeLoop 持有。
            AssertChanged(economy.RefundUncollected(CafeSession, 1, 1));
            AssertSnapshot(economy, 0, 1, 0, 0);
            Assert.That(economy.HasHistory, Is.True);
            AssertUnchanged(economy.RecordPayment(Key(1), 1, Coffee));
            AssertFailure(economy.CheckCollection(Key(1)));
            for (var orderId = 1; orderId <= 5; orderId++)
                AssertFailure(economy.RecordCollection(Key(orderId)));
            AssertSnapshot(economy, 0, 1, 0, 0);
            AssertChanged(economy.CloseDay(1));
        }

        [Test]
        public void MixedRefundKeepsCollectedSale()
        {
            var economy = OpenLedger();
            AssertChanged(economy.RecordPayment(Key(1), 1, Coffee));
            AssertChanged(economy.RecordPayment(Key(2), 1, Coffee));
            AssertChanged(economy.RecordPayment(Key(3), 1, Coffee));
            AssertChanged(economy.RecordCollection(Key(2)));

            AssertChanged(economy.RefundUncollected(CafeSession, 1, 8));
            AssertSnapshot(economy, 10, 1, 1, 10);
            AssertUnchanged(economy.RecordCollection(Key(2)));
            AssertFailure(economy.RecordCollection(Key(1)));
            AssertFailure(economy.RecordCollection(Key(3)));
            AssertSnapshot(economy, 10, 1, 1, 10);
        }

        [Test]
        public void DuplicateAndStaleCleanupCannotRefundNewOrders()
        {
            var economy = OpenLedger();
            AssertChanged(economy.RecordPayment(Key(1), 1, Coffee));
            AssertChanged(economy.RefundUncollected(CafeSession, 1, 4));
            AssertChanged(economy.RecordPayment(Key(1, 2), 1, Coffee));
            AssertChanged(economy.RecordPayment(Key(2, 2), 1, Coffee));

            AssertUnchanged(economy.RefundUncollected(CafeSession, 1, 4));
            AssertFailure(economy.RefundUncollected(CafeSession, 2, 4));
            AssertFailure(economy.RefundUncollected(CafeSession, 2, 3));
            AssertFailure(economy.RefundUncollected(CafeSession, 1, 5));
            AssertFailure(economy.RefundUncollected(CafeSession, 3, 5));
            AssertSnapshot(economy, 20, 1, 0, 20);

            AssertChanged(economy.RecordCollection(Key(1, 2)));
            AssertChanged(economy.RefundUncollected(CafeSession, 2, 5));
            AssertUnchanged(economy.RefundUncollected(CafeSession, 1, 4));
            AssertSnapshot(economy, 10, 1, 1, 10);
            AssertFailure(economy.RecordCollection(Key(2, 2)));
        }

        [Test]
        public void PaymentAndCollectionUseFullSessionEpochAndOrderId()
        {
            var economy = OpenLedger();
            var oldKey = Key(1);
            var newEpochKey = Key(1, 2);
            var otherSessionKey = new CafeOrderKey("another-cafe", 1, 1);
            AssertChanged(economy.RecordPayment(oldKey, 1, Coffee));
            AssertChanged(economy.RefundUncollected(CafeSession, 1, 4));
            AssertChanged(economy.RecordPayment(newEpochKey, 1, Coffee));
            AssertChanged(economy.RecordPayment(otherSessionKey, 1, Coffee));

            AssertFailure(economy.RecordPayment(Key(2), 1, Coffee));
            AssertFailure(economy.RecordCollection(oldKey));
            AssertChanged(economy.RefundUncollected(CafeSession, 2, 5));
            AssertChanged(economy.RecordCollection(otherSessionKey));
            AssertChanged(economy.RefundUncollected("another-cafe", 1, 1));
            AssertSnapshot(economy, 10, 1, 1, 10);
            AssertFailure(economy.RecordCollection(newEpochKey));
        }

        [Test]
        public void InvalidFactsLeaveAnExistingPaymentCollectible()
        {
            var economy = OpenLedger();
            var key = Key(1);
            AssertChanged(economy.RecordPayment(key, 1, Coffee));

            AssertFailure(economy.RecordPayment(default, 1, Coffee));
            AssertFailure(economy.RecordPayment(Key(2), 0, Coffee));
            AssertFailure(economy.RecordPayment(Key(2), 2, Coffee));
            AssertFailure(economy.RecordPayment(Key(2), 1, null));
            AssertFailure(economy.RecordPayment(Key(2), 1, "Coffee"));
            AssertFailure(economy.CheckCollection(default));
            AssertFailure(economy.RecordCollection(default));
            AssertFailure(economy.RefundUncollected(null, 1, 1));
            AssertFailure(economy.RefundUncollected(" cafe ", 1, 1));
            AssertFailure(economy.RefundUncollected(CafeSession, 0, 1));
            AssertFailure(economy.RefundUncollected(CafeSession, 1, 0));

            AssertSnapshot(economy, 10, 1, 0, 10);
            Assert.That(economy.Reports, Is.Empty);
            AssertChanged(economy.RecordCollection(key));
            AssertSnapshot(economy, 10, 1, 1, 10);
        }

        [TestCase(-1, 10)]
        [TestCase(0, 0)]
        [TestCase(0, -1)]
        public void SettingsRejectNegativeCoinsOrNonpositivePrice(long initialCoins, long price)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new EconomySettings(initialCoins, price));
        }

        [Test]
        public void BalanceCanReachLongMaxButCannotWrap()
        {
            var economy = OpenLedger(new EconomySettings(long.MaxValue - 10));

            AssertUnchanged(economy.CheckPayment(1));
            AssertChanged(economy.RecordPayment(Key(1), 1, Coffee));
            AssertFailure(economy.CheckPayment(1));
            AssertFailure(economy.RecordPayment(Key(2), 1, Coffee));
            AssertUnchanged(economy.RecordPayment(Key(1), 1, Coffee));
            AssertFailure(economy.RecordCollection(Key(2)));
            AssertSnapshot(economy, long.MaxValue, 1, 0, 10);

            AssertChanged(economy.RefundUncollected(CafeSession, 1, 1));
            AssertSnapshot(economy, long.MaxValue - 10, 1, 0, 0);
        }

        [Test]
        public void DailyGrossCannotOverflowAfterAMaximumPriceRefund()
        {
            var economy = OpenLedger(new EconomySettings(coffeePrice: long.MaxValue));
            AssertChanged(economy.RecordPayment(Key(1), 1, Coffee));
            AssertChanged(economy.RefundUncollected(CafeSession, 1, 1));
            AssertSnapshot(economy, 0, 1, 0, 0);

            AssertFailure(economy.CheckPayment(1));
            AssertFailure(economy.RecordPayment(Key(1, 2), 1, Coffee));
            AssertFailure(economy.RecordCollection(Key(1, 2)));
            AssertSnapshot(economy, 0, 1, 0, 0);
            AssertChanged(economy.CloseDay(1));
            AssertChanged(economy.BeginDay(2));
            AssertChanged(economy.RecordPayment(Key(1, 2), 2, Coffee));
            AssertSnapshot(economy, long.MaxValue, 2, 0, long.MaxValue);
        }

        [Test]
        public void RefundUsesTheOriginalAmountForEachConfiguredLedger()
        {
            var previous = OpenLedger(new EconomySettings(11, 7));
            var next = OpenLedger(new EconomySettings(11, 31));
            AssertChanged(previous.RecordPayment(Key(1), 1, Coffee));
            AssertChanged(previous.RecordPayment(Key(2), 1, Coffee));
            AssertChanged(previous.RecordCollection(Key(1)));
            AssertChanged(next.RecordPayment(Key(1), 1, Coffee));

            AssertSnapshot(previous, 25, 1, 1, 14);
            AssertSnapshot(next, 42, 1, 0, 31);
            AssertChanged(previous.RefundUncollected(CafeSession, 1, 1));
            AssertSnapshot(previous, 18, 1, 1, 7);
            AssertSnapshot(next, 42, 1, 0, 31);
            AssertChanged(next.RefundUncollected(CafeSession, 1, 1));
            AssertSnapshot(next, 11, 1, 0, 0);
        }

        internal static EconomyService OpenLedger(EconomySettings settings = null)
        {
            var economy = new EconomyService(settings ?? new EconomySettings());
            AssertChanged(economy.BeginDay(1));
            return economy;
        }

        internal static CafeOrderKey Key(long orderId, long epoch = 1) => new CafeOrderKey(CafeSession, epoch, orderId);

        internal static void AssertSnapshot(EconomyService economy, long balance, long day, long sold, long revenue)
        {
            var snapshot = economy.Snapshot;
            Assert.That(snapshot.Balance, Is.EqualTo(balance), "Balance");
            Assert.That(snapshot.DayNumber, Is.EqualTo(day), "Day");
            Assert.That(snapshot.SoldCount, Is.EqualTo(sold), "Sold");
            Assert.That(snapshot.NetRevenue, Is.EqualTo(revenue), "Net revenue");
        }

        internal static void AssertChanged(EconomyResult result)
        {
            Assert.That(result.Succeeded, Is.True, result.Reason);
            Assert.That(result.Changed, Is.True);
        }

        internal static void AssertUnchanged(EconomyResult result)
        {
            Assert.That(result.Succeeded, Is.True, result.Reason);
            Assert.That(result.Changed, Is.False);
        }

        internal static void AssertFailure(EconomyResult result)
        {
            Assert.That(result.Succeeded, Is.False, "The invalid operation must be rejected.");
            Assert.That(result.Changed, Is.False);
            Assert.That(result.Reason, Is.Not.Null.And.Not.Empty);
        }
    }
}
