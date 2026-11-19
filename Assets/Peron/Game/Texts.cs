using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Oyuncuya gösterilen geçici Türkçe metinler (Plan 4'te Unity Localization'a taşınır).</summary>
    public static class Texts
    {
        public static string For(CommitResult r)
        {
            switch (r)
            {
                case CommitResult.Built: return "Hat açıldı";
                case CommitResult.TooFewStops: return "Hat için en az iki durak gerekir";
                case CommitResult.Geography: return "Güzergâh bu coğrafyaya uymuyor";
                case CommitResult.NotEnoughMoney: return "Bütçe yetmiyor";
                case CommitResult.Invalid: return "Bu taşıma türü bu seviyede kurulamaz";
                default: return r.ToString();
            }
        }

        public static string For(GeographyIssue g)
        {
            switch (g)
            {
                case GeographyIssue.None: return "Güzergâh uygun";
                case GeographyIssue.StationInWater: return "Durak suya kurulamaz";
                case GeographyIssue.FerryStationNotCoastal: return "İskele kıyıda olmalı";
                case GeographyIssue.SurfaceCrossesWater: return "Yüzey hattı suyu geçemez — tünel ya da viyadük seçin";
                case GeographyIssue.BridgeTooLong: return "Viyadük en fazla 2 km su geçebilir — tünel seçin";
                case GeographyIssue.FerryRouteOverLand: return "Vapur güzergâhı büyük ölçüde suda olmalı";
                default: return g.ToString();
            }
        }

        public static string For(TransitMode m)
        {
            switch (m)
            {
                case TransitMode.Metro: return "Metro";
                case TransitMode.Tram: return "Tramvay";
                case TransitMode.Metrobus: return "Metrobüs";
                case TransitMode.CommuterRail: return "Banliyö";
                case TransitMode.Funicular: return "Füniküler";
                case TransitMode.Ferry: return "Vapur";
                default: return m.ToString();
            }
        }

        public static string For(Elevation e)
        {
            switch (e)
            {
                case Elevation.Surface: return "Yüzey";
                case Elevation.Viaduct: return "Viyadük";
                case Elevation.Underground: return "Yer altı";
                default: return e.ToString();
            }
        }
    }
}
