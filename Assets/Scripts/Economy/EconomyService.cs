using System;
using System.Collections.Generic;
using AnimalCafe.CafeLoop;

namespace AnimalCafe.Economy
{
    public sealed class EconomyService
    {
        private const string Coffee = "coffee";

        private readonly EconomySettings settings;
        private readonly Dictionary<CafeOrderKey, Payment> payments = new Dictionary<CafeOrderKey, Payment>(new OrderKeyComparer());
        private readonly Dictionary<string, SessionLedger> sessions = new Dictionary<string, SessionLedger>(StringComparer.Ordinal);
        private IReadOnlyList<DailyReportSnapshot> reports = Array.AsReadOnly(Array.Empty<DailyReportSnapshot>());

        private long balance;
        private long day;
        private bool dayOpen;
        private long grossRevenue;
        private long refundedRevenue;
        private long soldCount;
        private long pendingCount;

        public EconomyService(EconomySettings settings)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            balance = settings.InitialCoins;
        }

        public EconomySnapshot Snapshot => new EconomySnapshot(balance, day, soldCount, NetRevenue);
        public IReadOnlyList<DailyReportSnapshot> Reports => reports;
        public bool HasHistory => payments.Count > 0 || reports.Count > 0;

        private long NetRevenue => checked(grossRevenue - refundedRevenue);

        public EconomyResult BeginDay(long dayNumber)
        {
            if (dayOpen && dayNumber == day)
                return EconomyResult.Unchanged;
            if (dayOpen || day == long.MaxValue || dayNumber != checked(day + 1))
                return EconomyResult.Rejected("The next day must follow the last closed day.");

            day = dayNumber;
            dayOpen = true;
            grossRevenue = 0;
            refundedRevenue = 0;
            soldCount = 0;
            return EconomyResult.Committed;
        }

        public EconomyResult CloseDay(long dayNumber)
        {
            if (dayNumber <= 0 || dayNumber != day)
                return EconomyResult.Rejected("Only the current day can close.");
            if (!dayOpen)
                return EconomyResult.Unchanged;
            if (pendingCount != 0)
                return EconomyResult.Rejected("Collect or refund all paid orders before closing the day.");

            // 归档时复制，之前读取的列表不会随下一次日结变化 / Each archive publishes a stable list.
            var archived = new List<DailyReportSnapshot>(reports)
            {
                new DailyReportSnapshot(day, soldCount, NetRevenue)
            };
            reports = archived.AsReadOnly();
            dayOpen = false;
            return EconomyResult.Committed;
        }

        public EconomyResult CheckPayment(long dayNumber) => PreparePayment(dayNumber, out _, out _, out _);

        // 同一 epoch 的已付款记录只会增加；成功清场时，双方一起归零。
        // This checks for foreign payment identities before P9 allocates an order.
        internal EconomyResult CheckLoopPayment(string sessionId, long epoch, int ownedPaymentCount, long dayNumber)
        {
            sessions.TryGetValue(sessionId, out var session);
            if (epoch != (session?.Epoch ?? 1))
                return EconomyResult.Rejected("The order epoch is not active.");
            if (ownedPaymentCount != (session?.ActivePaymentCount ?? 0))
                return EconomyResult.Rejected("The active epoch payment count does not match the cafe loop.");
            return CheckPayment(dayNumber);
        }

        public EconomyResult RecordPayment(CafeOrderKey key, long dayNumber, string productId)
        {
            if (key.SessionId == null || key.Epoch <= 0 || key.OrderId <= 0 || productId != Coffee)
                return EconomyResult.Rejected("A valid Coffee order key is required.");
            if (payments.TryGetValue(key, out var existing))
                return existing.DayNumber == dayNumber && existing.ProductId == productId
                    ? EconomyResult.Unchanged
                    : EconomyResult.Rejected("The order already has a different payment.");

            sessions.TryGetValue(key.SessionId, out var session);
            if (key.Epoch != (session?.Epoch ?? 1))
                return EconomyResult.Rejected("The order epoch is not active.");

            var check = PreparePayment(dayNumber, out var nextBalance, out var nextGross, out var nextPending);
            if (!check.Succeeded)
                return check;

            // payments is an int-sized dictionary, so its per-epoch count is bounded by Count.
            var nextActiveCount = checked((session?.ActivePaymentCount ?? 0L) + 1);
            if (session == null)
            {
                session = new SessionLedger();
                sessions.Add(key.SessionId, session);
            }
            var payment = new Payment(dayNumber, productId, settings.CoffeePrice);
            payments.Add(key, payment);
            session.Pending.Add(payment);
            session.ActivePaymentCount = nextActiveCount;
            balance = nextBalance;
            grossRevenue = nextGross;
            pendingCount = nextPending;
            return EconomyResult.Committed;
        }

        public EconomyResult CheckCollection(CafeOrderKey key)
        {
            payments.TryGetValue(key, out var payment);
            return PrepareCollection(payment, out _, out _);
        }

        public EconomyResult RecordCollection(CafeOrderKey key)
        {
            payments.TryGetValue(key, out var payment);
            if (payment?.Status == PaymentStatus.Collected)
                return EconomyResult.Unchanged;

            var check = PrepareCollection(payment, out var nextSold, out var nextPending);
            if (!check.Succeeded)
                return check;

            sessions[key.SessionId].Pending.Remove(payment);
            payment.Status = PaymentStatus.Collected;
            soldCount = nextSold;
            pendingCount = nextPending;
            return EconomyResult.Committed;
        }

        public EconomyResult RefundUncollected(string sessionId, long epoch, long layoutVersion)
        {
            if (string.IsNullOrWhiteSpace(sessionId) || sessionId != sessionId.Trim() || epoch <= 0 || layoutVersion <= 0)
                return EconomyResult.Rejected("A valid session, epoch and layout version are required.");

            var hasSession = sessions.TryGetValue(sessionId, out var session);
            session = session ?? new SessionLedger();
            if (session.CompletedRefunds.TryGetValue(epoch, out var recordedVersion))
                return layoutVersion == recordedVersion
                    ? EconomyResult.Unchanged
                    : EconomyResult.Rejected("The order epoch has already been retired.");
            if (epoch != session.Epoch || epoch == long.MaxValue || layoutVersion <= session.LastLayoutVersion)
                return EconomyResult.Rejected("The order epoch or layout version is out of sequence.");

            long nextBalance;
            long nextRefunded;
            long nextPending;
            long nextEpoch;
            try
            {
                // 清场只遍历当前批次未取餐订单，先验证整个批次 / Validate the whole pending batch before changing it.
                var amount = 0L;
                foreach (var payment in session.Pending)
                    amount = checked(amount + payment.Amount);
                nextBalance = checked(balance - amount);
                nextRefunded = checked(refundedRevenue + amount);
                nextPending = checked(pendingCount - session.Pending.Count);
                nextEpoch = checked(epoch + 1);
            }
            catch (OverflowException)
            {
                return EconomyResult.Rejected("The refund exceeds the economy limit.");
            }
            if (nextBalance < 0 || nextRefunded > grossRevenue || nextPending < 0)
                return EconomyResult.Rejected("The refund exceeds the paid order totals.");

            session.CompletedRefunds.Add(epoch, layoutVersion);
            if (!hasSession)
                sessions.Add(sessionId, session);
            foreach (var payment in session.Pending)
                payment.Status = PaymentStatus.Refunded;
            session.Pending.Clear();
            session.Epoch = nextEpoch;
            session.ActivePaymentCount = 0;
            session.LastLayoutVersion = layoutVersion;
            balance = nextBalance;
            refundedRevenue = nextRefunded;
            pendingCount = nextPending;
            return EconomyResult.Committed;
        }

        public bool TryGetReport(long dayNumber, out DailyReportSnapshot report)
        {
            if (dayNumber > 0 && dayNumber <= reports.Count)
            {
                // 营业日从 1 连续归档 / Day numbers are contiguous and one-based.
                report = reports[checked((int)(dayNumber - 1))];
                return true;
            }
            report = default;
            return false;
        }

        private EconomyResult PreparePayment(long dayNumber, out long nextBalance, out long nextGross, out long nextPending)
        {
            nextBalance = nextGross = nextPending = 0;
            if (!dayOpen || dayNumber != day)
                return EconomyResult.Rejected("Payment requires the current open day.");

            try
            {
                nextBalance = checked(balance + settings.CoffeePrice);
                nextGross = checked(grossRevenue + settings.CoffeePrice);
                nextPending = checked(pendingCount + 1);
                return EconomyResult.Unchanged;
            }
            catch (OverflowException)
            {
                return EconomyResult.Rejected("The payment exceeds the economy limit.");
            }
        }

        private EconomyResult PrepareCollection(Payment payment, out long nextSold, out long nextPending)
        {
            nextSold = nextPending = 0;
            if (payment == null || payment.Status != PaymentStatus.Paid || !dayOpen || payment.DayNumber != day)
                return EconomyResult.Rejected("Collection requires an uncollected payment from the current open day.");

            try
            {
                nextSold = checked(soldCount + 1);
                nextPending = checked(pendingCount - 1);
                return EconomyResult.Unchanged;
            }
            catch (OverflowException)
            {
                return EconomyResult.Rejected("The collection exceeds the economy limit.");
            }
        }

        private enum PaymentStatus { Paid, Collected, Refunded }

        private sealed class Payment
        {
            public long DayNumber { get; }
            public string ProductId { get; }
            public long Amount { get; }
            public PaymentStatus Status { get; set; }

            public Payment(long dayNumber, string productId, long amount)
            {
                DayNumber = dayNumber;
                ProductId = productId;
                Amount = amount;
                Status = PaymentStatus.Paid;
            }
        }

        private sealed class SessionLedger
        {
            public long Epoch { get; set; } = 1;
            public long LastLayoutVersion { get; set; }
            public long ActivePaymentCount { get; set; }
            public readonly HashSet<Payment> Pending = new HashSet<Payment>();
            public readonly Dictionary<long, long> CompletedRefunds = new Dictionary<long, long>();
        }

        private sealed class OrderKeyComparer : IEqualityComparer<CafeOrderKey>
        {
            public bool Equals(CafeOrderKey first, CafeOrderKey second) =>
                first.SessionId == second.SessionId && first.Epoch == second.Epoch && first.OrderId == second.OrderId;

            // 全部字段参与哈希，避免单店历史只落入一个 bucket / Hash every part of the order key.
            public int GetHashCode(CafeOrderKey key) => HashCode.Combine(key.SessionId, key.Epoch, key.OrderId);
        }
    }
}
