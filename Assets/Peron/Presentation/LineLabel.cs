using System.Linq;
using Peron.Game;
using Peron.Simulation;

namespace Peron.Presentation
{
    /// <summary>Hat etiketi: devralınan hatta adı; oyuncu hattında tür adı + o türdeki oyuncu hatları içinde sıra (1'den).</summary>
    public static class LineLabel
    {
        public static string For(Line line, TransitNetwork n)
        {
            if (!string.IsNullOrEmpty(line.Name)) return line.Name;
            return Loc.Get(TextKeys.For(line.Mode)) + " " + PlayerNumber(line, n);
        }

        /// <summary>Aynı türdeki adsız hatlar içinde Id sırasıyla 1 tabanlı sıra; adlı hat için 0.</summary>
        public static int PlayerNumber(Line line, TransitNetwork n)
        {
            if (!string.IsNullOrEmpty(line.Name)) return 0;
            return n.Lines.Count(l => l.Mode == line.Mode && string.IsNullOrEmpty(l.Name) && l.Id.Value < line.Id.Value) + 1;
        }
    }
}
