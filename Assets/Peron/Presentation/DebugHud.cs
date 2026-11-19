using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>Geçici IMGUI göstergesi (Plan 4'te UI Toolkit arayüzüyle değişir).</summary>
    public sealed class DebugHud : MonoBehaviour
    {
        GameSession _session;
        GUIStyle _box, _label, _error;

        public void Init(GameSession session) => _session = session;

        void OnGUI()
        {
            if (_session == null) return;
            if (_box == null)
            {
                _box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 15, padding = new RectOffset(12, 12, 10, 10) };
                _label = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                _error = new GUIStyle(_label) { normal = { textColor = new Color(0.9f, 0.25f, 0.2f) } };
            }

            var s = _session;
            var e = s.Editor;
            GUILayout.BeginArea(new Rect(16, 16, 420, 260), _box);
            string lang = Loc.Language;
            GUILayout.Label(Loc.Get("hud.budget") + ": " + Fmt.Money(s.Treasury.Balance, lang), _label);
            string speed = s.Clock.Speed == 0 ? Loc.Get("hud.speed.pause") : Loc.Get("hud.speed.x", s.Clock.Speed);
            GUILayout.Label(Loc.Get("hud.date", s.State.Year, s.State.Day + 1) + " · " + speed, _label);
            GUILayout.Label(Loc.Get("hud.riders") + ": " + Fmt.Count(s.State.LastRiders.TotalDailyRiders, lang), _label);
            GUILayout.Label(Loc.Get(TextKeys.ModeSelected, Loc.Get(TextKeys.For(e.Mode)), Loc.Get(TextKeys.For(e.Elevation))), _label);
            if (e.IsDrawing && e.Draft.Count >= 2)
            {
                GUILayout.Label(Loc.Get("hud.draft_cost", Fmt.Money(e.PreviewCost, lang)), _label);
                var issue = e.PreviewIssue;
                if (issue != GeographyIssue.None) GUILayout.Label(Loc.Get(TextKeys.For(issue)), _error);
                else if (e.PreviewCost > s.Treasury.Balance) GUILayout.Label(Loc.Get(TextKeys.For(CommitResult.NotEnoughMoney)), _error);
            }
            if (!string.IsNullOrEmpty(s.MessageKey) && Time.unscaledTime < s.MessageUntil)
                GUILayout.Label(Loc.Get(s.MessageKey, s.MessageArgs), _label);
            GUILayout.EndArea();
        }
    }
}
