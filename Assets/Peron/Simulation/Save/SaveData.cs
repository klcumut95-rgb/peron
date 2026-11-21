using System;

namespace Peron.Simulation
{
    /// <summary>
    /// Kayıt dosyasının içeriği (format 1): JsonUtility ile yazılabilsin diye düz alanlar ve diziler; enum'lar adıyla.
    /// Şehir haritası kayda girmez, şehir paketinden yüklenir.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentFormat = 1;

        public int format;
        public string gameVersion, savedAtUtc, cityId, mode;
        public int year, day;
        public long yearRevenue, yearExpenses, yearRiders, balance;
        public int nextStation, nextLine, nextDepot;
        public StationDto[] stations;
        public LineDto[] lines;
        public DepotDto[] depots;
        public CountDto[] idle, inherited;
        public LineCountDto[] onLine;
        public YearReportDto[] reports;
    }

    [Serializable] public sealed class StationDto { public int id; public double x, y; }

    [Serializable]
    public sealed class LineDto
    {
        public int id;
        public string mode, elevation;
        public int[] stops;
        public double targetHeadwayMinutes;
        public long paidCost;
        public string name, colorHex;
    }

    [Serializable] public sealed class DepotDto { public int id, station; public string mode; public int level; public bool inherited; }

    [Serializable] public sealed class CountDto { public int depot; public string model; public int count; }

    [Serializable] public sealed class LineCountDto { public int depot; public string model; public int line; public int count; }

    [Serializable]
    public sealed class YearReportDto
    {
        public int year;
        public long revenue, expenses, averageDailyRiders, endBalance;
    }
}
