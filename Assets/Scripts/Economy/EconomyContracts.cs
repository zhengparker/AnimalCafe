using System;

namespace AnimalCafe.Economy
{
    public sealed class EconomySettings
    {
        public long InitialCoins { get; }
        public long CoffeePrice { get; }

        public EconomySettings(long initialCoins = 0, long coffeePrice = 10)
        {
            if (initialCoins < 0)
                throw new ArgumentOutOfRangeException(nameof(initialCoins), "Initial coins must be nonnegative.");
            if (coffeePrice <= 0)
                throw new ArgumentOutOfRangeException(nameof(coffeePrice), "Coffee price must be positive.");

            InitialCoins = initialCoins;
            CoffeePrice = coffeePrice;
        }
    }

    public readonly struct EconomyResult
    {
        public bool Succeeded { get; }
        public bool Changed { get; }
        public string Reason { get; }

        private EconomyResult(bool succeeded, bool changed, string reason)
        {
            Succeeded = succeeded;
            Changed = changed;
            Reason = reason;
        }

        internal static EconomyResult Committed => new EconomyResult(true, true, string.Empty);
        internal static EconomyResult Unchanged => new EconomyResult(true, false, string.Empty);
        internal static EconomyResult Rejected(string reason) => new EconomyResult(false, false, reason);
    }

    public readonly struct EconomySnapshot
    {
        public long Balance { get; }
        public long DayNumber { get; }
        public long SoldCount { get; }
        public long NetRevenue { get; }

        internal EconomySnapshot(long balance, long dayNumber, long soldCount, long netRevenue)
        {
            Balance = balance;
            DayNumber = dayNumber;
            SoldCount = soldCount;
            NetRevenue = netRevenue;
        }
    }

    public readonly struct DailyReportSnapshot
    {
        public long DayNumber { get; }
        public long SoldCount { get; }
        public long NetRevenue { get; }

        internal DailyReportSnapshot(long dayNumber, long soldCount, long netRevenue)
        {
            DayNumber = dayNumber;
            SoldCount = soldCount;
            NetRevenue = netRevenue;
        }
    }
}
