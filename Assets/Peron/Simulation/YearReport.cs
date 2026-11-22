namespace Peron.Simulation
{
    /// <summary>Revenue/Expenses işletme sonucudur; Investment yıl içinde ödenen inşaat taksitleri.</summary>
    public sealed record YearReport(int Year, long Revenue, long Expenses, long AverageDailyRiders, long EndBalance,
        long Investment = 0, CareerYear Career = null);
}
