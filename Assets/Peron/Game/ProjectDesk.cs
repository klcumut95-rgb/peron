using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Kariyerde taslaktan çıkan proje: kart bilgileri ve bekleme anahtarı. Ad Loc'suz (anahtar + argüman).</summary>
    public sealed record ProjectProposal(TransitMode Mode, Elevation Elevation, IReadOnlyList<DraftStop> Stops,
        double LengthMeters, long Cost, int BuildDays, long ExpectedRiders, IReadOnlyList<string> Districts, string NameKey,
        object[] NameArgs, string Key);

    public enum SubmitOutcome { Approved, Rejected, CoolingDown }

    /// <summary>
    /// Projeyi meclise sunar: önizleme (kartın eğilimi) ile sunuş aynı formülü kullanır. Onayda taslak inşaattaki
    /// hat olur (para çekilmez); retde taslak kalır ve aynı çizim 30 gün sunulamaz.
    /// </summary>
    public sealed class ProjectDesk
    {
        public const int CooldownDays = 30;

        readonly SimulationState _state;
        readonly TransitNetwork _network;
        readonly Treasury _treasury;
        readonly LineEditor _editor;

        public CityGrid Grid { get; }
        public LineEditor Editor => _editor;
        public DistrictMap Districts { get; }

        public ProjectDesk(SimulationState state, TransitNetwork network, Treasury treasury, LineEditor editor,
            CityGrid grid, DistrictMap districts)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _treasury = treasury ?? throw new ArgumentNullException(nameof(treasury));
            _editor = editor ?? throw new ArgumentNullException(nameof(editor));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Districts = districts ?? DistrictMap.Empty;
            if (_state.Career == null) throw new ArgumentException("Kariyer durumu yok", nameof(state));
        }

        CareerState Career => _state.Career;
        int Today => CareerState.AbsoluteDay(_state.Year, _state.Day);

        /// <summary>Taslaktan proje (editör + bu masanın ızgarası ve ilçeleri). Kart açılırken çağrılır.</summary>
        /// <summary>Kariyer kilidindeki tür önerilemez (Locked); mevcut hatlar etkilenmez.</summary>
        public CommitResult Propose(out ProjectProposal p)
        {
            if (!CareerRules.CanDraw(_state, _editor.Mode)) { p = null; return CommitResult.Locked; }
            return _editor.Propose(Districts, Grid, out p, _state.LastRiders.TotalDailyRiders);
        }

        public CouncilVerdict Preview(ProjectProposal p)
        {
            var building = _network.Lines.Where(l => l.Status == LineStatus.Construction).ToList();
            long remaining = building.Sum(l => l.TotalCost - l.PaidCost);
            return Council.Evaluate(Career.Support, p.ExpectedRiders, p.Cost, _treasury.Balance, remaining, building.Count + 1);
        }

        public bool IsCoolingDown(string key, out int daysLeft)
        {
            daysLeft = Career.CooldownLeft(key, Today);
            return daysLeft > 0;
        }

        public SubmitOutcome Submit(ProjectProposal p, string displayName, out CouncilVerdict verdict, out LineId id)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            id = default;
            verdict = null;
            if (IsCoolingDown(p.Key, out _)) return SubmitOutcome.CoolingDown;
            verdict = Preview(p);
            if (!verdict.Passed)
            {
                Career.OnRejected();
                Career.StartCooldown(p.Key, Today + CooldownDays);
                return SubmitOutcome.Rejected;
            }
            if (_editor.CommitProject(p, displayName, out id) != CommitResult.Built)
                throw new InvalidOperationException("Onaylanan proje ağa eklenemedi");
            Career.OnApproved();
            _state.Story?.OnApproved(p.Mode);
            return SubmitOutcome.Approved;
        }
    }
}
