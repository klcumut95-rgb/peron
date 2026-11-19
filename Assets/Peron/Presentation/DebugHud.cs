using System.Globalization;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    /// <summary>Geçici IMGUI göstergesi (Plan 4'te UI Toolkit arayüzüyle değişir).</summary>
    public sealed class DebugHud : MonoBehaviour
    {
        static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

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
            GUILayout.Label("Bütçe: " + s.Treasury.Balance.ToString("N0", Tr) + " ₺", _label);
            GUILayout.Label($"Yıl {s.State.Year} · Gün {s.State.Day + 1} · Hız {(s.Clock.Speed == 0 ? "duraklatıldı" : s.Clock.Speed + "×")}", _label);
            GUILayout.Label("Günlük yolcu: " + s.State.LastRiders.TotalDailyRiders.ToString("N0", Tr), _label);
            GUILayout.Label("Seçili: " + Texts.For(e.Mode) + " · " + Texts.For(e.Elevation), _label);
            if (e.IsDrawing && e.Draft.Count >= 2)
            {
                GUILayout.Label("Maliyet: " + e.PreviewCost.ToString("N0", Tr) + " ₺", _label);
                var issue = e.PreviewIssue;
                if (issue != GeographyIssue.None) GUILayout.Label(Texts.For(issue), _error);
                else if (e.PreviewCost > s.Treasury.Balance) GUILayout.Label(Texts.For(CommitResult.NotEnoughMoney), _error);
            }
            if (!string.IsNullOrEmpty(s.Message) && Time.unscaledTime < s.MessageUntil) GUILayout.Label(s.Message, _label);
            GUILayout.EndArea();
        }
    }
}
