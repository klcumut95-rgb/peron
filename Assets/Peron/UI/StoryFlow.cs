using System;
using Peron.Game;
using Peron.Simulation;

namespace Peron.UI
{
    /// <summary>
    /// Hikâye akışı: tutulan vaat → bildirim; kapanan bölüm → yeni bölümün kartı, biten şehir → kapanış kartı. Kart yıl sonu
    /// raporu açıkken bekler (Pump her karede çağrılır); kart açıkken saat durur, "Göreve başla" eski hıza döner.
    /// </summary>
    public sealed class StoryFlow
    {
        readonly ChapterCardView _card;
        readonly ReportQueue _reports;
        readonly SimulationClock _clock;
        readonly SimulationState _state;
        readonly Action<string, object[]> _notify;
        int _speedBefore = -1;
        bool _pendingChapter, _pendingEnd;

        public bool IsOpen => _card.Visible;

        public StoryFlow(ChapterCardView card, ReportQueue reports, SimulationClock clock, SimulationState state,
            Action<string, object[]> notify)
        {
            _card = card ?? throw new ArgumentNullException(nameof(card));
            _reports = reports ?? throw new ArgumentNullException(nameof(reports));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _notify = notify ?? ((k, a) => { });
            _state.StoryChanged += OnStory;
            _reports.AllClosed += Pump;   // rapor kapanır kapanmaz: arada simülasyon karesi kalmasın
            _card.StartRequested += Close;
        }

        void OnStory(StoryEvent e)
        {
            switch (e.Kind)
            {
                case StoryEventKind.PromiseKept:
                    _notify("career.kept", new object[] { PromiseListView.TextOf(e.Promise) });
                    break;
                case StoryEventKind.ChapterClosed:
                    _pendingChapter = true;
                    break;
                case StoryEventKind.CityCompleted:
                    _pendingChapter = false;
                    _pendingEnd = true;
                    break;
            }
        }

        /// <summary>Şimdiki bölümün kartını hemen açar (yeni kariyerin ilk karesi).</summary>
        public void ShowCurrent()
        {
            if (_state.Story == null || _state.Story.Complete) return;
            Open(() => _card.Show(_state.Story.Chapter, _state.Story, _state));
        }

        /// <summary>Bekleyen kartı, rapor kapalıysa açar.</summary>
        public void Pump()
        {
            if (_state.Story == null || _card.Visible || _reports.Current != null) return;
            if (_pendingEnd)
            {
                _pendingEnd = false;
                Open(() => _card.ShowCityEnd(_state.Story, _state));
            }
            else if (_pendingChapter)
            {
                _pendingChapter = false;
                ShowCurrent();
            }
        }

        void Open(Action show)
        {
            if (_speedBefore < 0) _speedBefore = _clock.Speed;
            _clock.Speed = 0;
            show();
        }

        /// <summary>Esc: kart açıksa "Göreve başla" gibi kapatır ve tuşu yutar (duraklatma menüsü açılmasın).</summary>
        public bool HandleEscape()
        {
            if (!_card.Visible) return false;
            Close();
            return true;
        }

        public void Close()
        {
            if (!_card.Visible) return;
            _card.Hide();
            if (_speedBefore >= 0) _clock.Speed = _speedBefore;
            _speedBefore = -1;
        }
    }
}
