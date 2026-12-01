using System;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>
    /// Kariyerde proje sunum kartı: maliyet, süre, beklenen yolcu, ilçeler ve meclis eğilimi; sunulunca sonuç damgası.
    /// Olayları yalnız bildirir; kapatma ve oyun hızı ProjectFlow'da.
    /// </summary>
    public sealed class ProjectCardView : ScreenView
    {
        ProjectProposal _p;
        CouncilVerdict _preview, _result;
        SubmitOutcome? _outcome;
        int _cooldown;

        public event Action SubmitRequested, EditRequested, CancelRequested;
        public new VisualElement Root => base.Root;

        public ProjectCardView(VisualElement root) : base(root, "project-card")
        {
            Bind(Q<Button>("project-submit"), () => SubmitRequested?.Invoke());
            Bind(Q<Button>("project-edit"), () => EditRequested?.Invoke());
            Bind(Q<Button>("project-cancel"), () => CancelRequested?.Invoke());
        }

        /// <summary>Projenin yerel adı: ad anahtarı + argümanlar (tür argümanı yerel tür adına çevrilir).</summary>
        public static string NameOf(ProjectProposal p)
        {
            if (p == null) return "";
            var args = (p.NameArgs ?? Array.Empty<object>())
                .Select(a => a is TransitMode m ? Loc.Get(TextKeys.For(m)) : a).ToArray();
            return Loc.Get(p.NameKey, args);
        }

        public void Show(ProjectProposal p, CouncilVerdict preview, int cooldownDaysLeft)
        {
            _p = p ?? throw new ArgumentNullException(nameof(p));
            _preview = preview;
            _cooldown = Math.Max(0, cooldownDaysLeft);
            _outcome = null;
            _result = null;
            Show();
        }

        public void ShowResult(SubmitOutcome o, CouncilVerdict v)
        {
            _outcome = o;
            _result = v;
            Refresh();
        }

        bool Decided => _outcome == SubmitOutcome.Approved || _outcome == SubmitOutcome.Rejected;

        protected override void Refresh()
        {
            if (_p == null) return;
            string lang = Loc.Language;
            Q<Label>("project-name").text = Loc.Get("project.title", NameOf(_p));
            Q<Label>("project-stats").text = Loc.Get("project.stats", _p.Stops.Count,
                Loc.Get("line.km", Fmt.Decimal(_p.LengthMeters / 1000.0, lang)), Loc.Get(TextKeys.For(_p.Mode)));
            Q<Label>("project-build").text = Loc.Get(TextKeys.For(_p.Elevation));
            Q<Label>("project-cost").text = Loc.Get("project.cost", Fmt.Money(_p.Cost, lang), _p.BuildDays);
            Q<Label>("project-riders").text = Loc.Get("project.riders", Fmt.Count(_p.ExpectedRiders, lang));
            var districts = Q<Label>("project-districts");
            bool any = _p.Districts != null && _p.Districts.Count > 0;
            districts.text = any ? Loc.Get("project.districts", string.Join(", ", _p.Districts)) : "";
            districts.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;

            var v = _result ?? _preview;
            Q<Label>("project-trend-votes").text = v != null ? Loc.Get("project.trend", v.Yes, v.No) : "";
            Q<VisualElement>("project-trend-fill").style.width =
                Length.Percent(v != null ? 100f * v.Yes / Council.Members : 50f);
            Q<Label>("project-objection").text = ObjectionText(v);

            var stamp = Q<Label>("project-stamp");
            stamp.text = Decided && _result != null
                ? Loc.Get(_outcome == SubmitOutcome.Approved ? "project.approved" : "project.rejected", _result.Yes, _result.No)
                : "";
            stamp.EnableInClassList("project-stamp--empty", !Decided);
            stamp.EnableInClassList("project-stamp--approved", _outcome == SubmitOutcome.Approved);
            stamp.EnableInClassList("project-stamp--rejected", _outcome == SubmitOutcome.Rejected);

            bool approved = _outcome == SubmitOutcome.Approved;
            bool canSubmit = !Decided && _cooldown == 0;
            var submit = Q<Button>("project-submit");
            submit.text = Loc.Get("project.submit");
            submit.style.display = Decided ? DisplayStyle.None : DisplayStyle.Flex;
            submit.SetEnabled(canSubmit);
            SetAction("project-submit", canSubmit ? () => SubmitRequested?.Invoke() : (Action)null);
            Q<Button>("project-edit").text = Loc.Get(approved ? "project.close" : "project.edit");
            var cancel = Q<Button>("project-cancel");
            cancel.text = Loc.Get("project.cancel");
            cancel.style.display = approved ? DisplayStyle.None : DisplayStyle.Flex;
            SetAction("project-cancel", approved ? null : () => CancelRequested?.Invoke());
        }

        string ObjectionText(CouncilVerdict v)
        {
            if (!Decided && _cooldown > 0) return Loc.Get("project.cooldown", _cooldown);
            if (v == null) return "";
            if (v.StrongSupport) return Loc.Get("council.strong");
            return string.Join(" · ", v.Objections.Select(o => Loc.Get("council.objection." + o.ToString().ToLowerInvariant())));
        }
    }
}
