using System;

namespace Peron.Simulation
{
    /// <summary>
    /// Kayıt dosyasının içeriği (format 2; format 1 SaveFile geçişiyle yükseltilir): JsonUtility ile yazılabilsin diye düz alanlar ve diziler; enum'lar adıyla.
    /// Şehir haritası kayda girmez, şehir paketinden yüklenir.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentFormat = 3;

        public int format;
        public string gameVersion, savedAtUtc, cityId, mode;
        public int year, day;
        /// <summary>Günün geçen kesri (gece/gündüz); eski kayıtlarda 0 = sabah.</summary>
        public double dayFraction;
        public long yearRevenue, yearExpenses, yearRiders, balance;
        public int nextStation, nextLine, nextDepot;
        public StationDto[] stations;
        public LineDto[] lines;
        public DepotDto[] depots;
        public CountDto[] idle, inherited;
        public LineCountDto[] onLine;
        public YearReportDto[] reports;

        // format 2: inşaat yatırımı ve kariyer
        public long yearInvestment;
        public bool career;
        public double support, supportAtYearStart;
        public int careerOpened, careerApproved, careerRejected;
        public double[] supportHistory;
        public CooldownDto[] cooldowns;

        // format 3: kariyer hikâyesi ve kilitler (storyChapter 0 = hikâye yok)
        public int storyChapter, storyChapterStart, storyApproved;
        public bool[] storyKept;
        public string[] storyApprovedModes;
        public long storyBestProfit;
        public bool storyHasProfit, storyComplete;
        public string[] unlockedModes, unlockedTiers;
    }

    [Serializable] public sealed class CooldownDto { public string key; public int untilDay; }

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
        // format 2
        public string status;
        public int buildDaysTotal, buildDaysDone;
        public long totalCost;
        public string projectName;
    }

    [Serializable] public sealed class DepotDto { public int id, station; public string mode; public int level; public bool inherited; }

    [Serializable] public sealed class CountDto { public int depot; public string model; public int count; }

    [Serializable] public sealed class LineCountDto { public int depot; public string model; public int line; public int count; }

    [Serializable]
    public sealed class YearReportDto
    {
        public int year;
        public long revenue, expenses, averageDailyRiders, endBalance;
        // format 2
        public long investment;
        public bool hasCareer;
        public double careerSupportStart, careerSupportEnd;
        public int careerOpened, careerApproved, careerRejected;
    }
}
