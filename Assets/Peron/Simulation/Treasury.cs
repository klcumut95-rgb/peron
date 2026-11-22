using System;

namespace Peron.Simulation
{
    /// <summary>Oyuncunun bütçesi (tam ₺).</summary>
    public sealed class Treasury
    {
        public const long DefaultStartingBalance = 50_000_000_000;
        /// <summary>Bugünkü ağ modunda başlangıç bütçesi (devralınan ağ bedava).</summary>
        public const long TodayStartingBalance = 70_000_000_000;

        public long Balance { get; private set; }

        public Treasury(long startingBalance) { Balance = startingBalance; }

        /// <summary>Bakiye yetmezse false döner ve bakiyeyi değiştirmez.</summary>
        public bool TrySpend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount > Balance) return false;
            Balance -= amount;
            return true;
        }

        public void Earn(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Balance += amount;
        }

        /// <summary>İşletme giderleri gibi zorunlu ödemeler; bakiye eksiye düşebilir.</summary>
        public void Charge(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Balance -= amount;
        }
    }
}
