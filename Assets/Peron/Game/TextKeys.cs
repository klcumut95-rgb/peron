using System.Text;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Oyun durumlarının strings.csv anahtarları. Metnin kendisi Loc'tan (Presentation) alınır.</summary>
    public static class TextKeys
    {
        public const string LineRemoved = "msg.line_removed";
        public const string NoLineHere = "msg.no_line_here";
        public const string ModeSelected = "msg.mode_selected";
        public const string HeadwaySet = "msg.headway_set";
        public const string LanguageChanged = "msg.language_changed";
        public const string BuiltNeedsVehicles = "commit.built_needs_vehicles";
        public const string DepotBuilt = "depot.built";
        public const string DepotUpgraded = "depot.upgraded";
        public const string DepotRemoved = "depot.removed";
        public const string VehicleBought = "fleet.bought";
        public const string VehicleSold = "fleet.sold";
        public const string HeadwayLimited = "line.headway_limited";
        public const string LockedMode = "career.locked_mode";
        public const string LockedModel = "career.locked_model";

        /// <summary>Kodda doğrudan kullanılan sabit anahtarlar (katalog testi hepsinin var olduğunu denetler).</summary>
        public static readonly string[] Fixed =
        {
            LineRemoved, NoLineHere, ModeSelected, HeadwaySet, LanguageChanged, BuiltNeedsVehicles, DepotBuilt, DepotUpgraded,
            DepotRemoved, VehicleBought, VehicleSold, HeadwayLimited, LockedMode, LockedModel,
        };

        public static string For(CommitResult r) => "commit." + Snake(r.ToString());
        public static string For(GeographyIssue g) => "geo." + Snake(g.ToString());
        public static string For(TransitMode m) => "mode." + Snake(m.ToString());
        public static string For(Elevation e) => "elev." + Snake(e.ToString());
        public static string For(FleetResult r) => "fleet." + Snake(r.ToString());

        /// <summary>"CommuterRail" → "commuter_rail".</summary>
        public static string Snake(string pascal)
        {
            var sb = new StringBuilder(pascal.Length + 4);
            for (int i = 0; i < pascal.Length; i++)
            {
                char c = pascal[i];
                if (char.IsUpper(c))
                {
                    if (i > 0) sb.Append('_');
                    sb.Append(char.ToLowerInvariant(c));
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
