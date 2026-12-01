using System;
using Peron.Game;
using Peron.Simulation;

namespace Peron.UI
{
    /// <summary>
    /// Kariyer proje akışı: kart açılınca oyun durur, kapanınca eski hızına döner. Sun → meclis oyu ve damga;
    /// Düzenle / Kapat / Esc → kart kapanır (taslak durur ya da onaylanınca temizlenmiştir); Vazgeç → taslak silinir.
    /// </summary>
    public sealed class ProjectFlow
    {
        readonly ProjectCardView _card;
        readonly ProjectDesk _desk;
        readonly SimulationClock _clock;
        readonly Action<string, object[]> _notify;
        int _speedBefore = -1;

        public ProjectProposal Last { get; private set; }
        public bool IsOpen => _card.Visible;
        public event Action<LineId> Approved;

        public ProjectFlow(ProjectCardView card, ProjectDesk desk, SimulationClock clock, Action<string, object[]> notify)
        {
            _card = card ?? throw new ArgumentNullException(nameof(card));
            _desk = desk ?? throw new ArgumentNullException(nameof(desk));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _notify = notify ?? ((k, a) => { });
            _card.SubmitRequested += Submit;
            _card.EditRequested += Close;
            _card.CancelRequested += Discard;
        }

        public void Open(ProjectProposal p)
        {
            Last = p ?? throw new ArgumentNullException(nameof(p));
            if (_speedBefore < 0) _speedBefore = _clock.Speed;
            _clock.Speed = 0;
            _desk.IsCoolingDown(p.Key, out int days);
            _card.Show(p, _desk.Preview(p), days);
        }

        void Submit()
        {
            if (Last == null) return;
            string name = ProjectCardView.NameOf(Last);
            var outcome = _desk.Submit(Last, name, out var verdict, out var id);
            if (outcome == SubmitOutcome.CoolingDown)
            {
                Open(Last);
                return;
            }
            _card.ShowResult(outcome, verdict);
            if (outcome == SubmitOutcome.Approved)
            {
                _notify("project.approved_toast", new object[] { name });
                Approved?.Invoke(id);
            }
            else _notify("project.rejected_toast", new object[] { name });
        }

        /// <summary>Kartı kapatır ve hızı geri verir.</summary>
        public void Close()
        {
            if (!_card.Visible) return;
            _card.Hide();
            if (_speedBefore >= 0) _clock.Speed = _speedBefore;
            _speedBefore = -1;
        }

        void Discard()
        {
            _desk.Editor.Cancel();
            Close();
        }
    }
}
