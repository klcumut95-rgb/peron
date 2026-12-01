using System;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// Bölüm kartı (sahne): kent gazetesi manşeti, danışman notu ve bölümün vaatleri; "Göreve başla". Şehir sonunda aynı kart
    /// kapanış sahnesini gösterir ("Devam"). Olayı yalnız bildirir; saat ve sıra StoryFlow'da.
    /// </summary>
    public sealed class ChapterCardView : ScreenView
    {
        ChapterSpec _chapter;
        string _cityId;
        bool _end;

        public event Action StartRequested;
        public new VisualElement Root => base.Root;

        public ChapterCardView(VisualElement root) : base(root, "chapter-card")
        {
            Bind(Q<Button>("chapter-start"), () => StartRequested?.Invoke());
        }

        public void Show(ChapterSpec chapter, StoryState story, SimulationState state)
        {
            _chapter = chapter ?? throw new ArgumentNullException(nameof(chapter));
            _cityId = story?.City.CityId ?? throw new ArgumentNullException(nameof(story));
            _end = false;
            Show();
        }

        public void ShowCityEnd(StoryState story, SimulationState state)
        {
            _cityId = story?.City.CityId ?? throw new ArgumentNullException(nameof(story));
            _chapter = null;
            _end = true;
            Show();
        }

        protected override void Refresh()
        {
            if (_cityId == null) return;
            var list = Q<VisualElement>("chapter-promises");
            list.Clear();
            string city = Loc.Get("career.city." + _cityId);
            if (_end)
            {
                Q<Label>("chapter-title").text = city;
                Q<Label>("chapter-headline").text = Loc.Get($"career.{_cityId}.end.headline");
                Q<Label>("chapter-advisor").text = Loc.Get($"career.{_cityId}.end.advisor");
                Q<Label>("chapter-promises-label").style.display = DisplayStyle.None;
                Q<Button>("chapter-start").text = Loc.Get("career.continue");
                return;
            }
            Q<Label>("chapter-title").text = Loc.Get("career.chapter", _chapter.Number, city);
            Q<Label>("chapter-headline").text = Loc.Get(_chapter.SceneKey + ".headline");
            Q<Label>("chapter-advisor").text = Loc.Get(_chapter.SceneKey + ".advisor");
            var label = Q<Label>("chapter-promises-label");
            label.style.display = DisplayStyle.Flex;
            label.text = Loc.Get("career.promises");
            foreach (var p in _chapter.Promises)
            {
                var row = new Label(PromiseListView.TextOf(p));
                row.AddToClassList("chapter-promise");
                list.Add(row);
            }
            Q<Button>("chapter-start").text = Loc.Get("career.start");
        }
    }
}
