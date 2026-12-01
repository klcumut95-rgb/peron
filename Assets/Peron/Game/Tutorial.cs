using System;
using System.Collections.Generic;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Eğitim koşullarının okuduğu anlık durum (GameUi her karede oturumdan doldurur).</summary>
    public sealed class TutorialFacts
    {
        public bool HeatmapOn;
        public TransitMode Mode;
        public bool Drawing;
        public int DraftStops;
        public int Lines;
        public int Depots;
        public int Vehicles;
        public int AssignedVehicles;
        public int Speed;
        public long Riders;
    }

    /// <summary>Eğitim adımı: metin anahtarları "tutorial.&lt;key&gt;.title/.body"; Done null = bilgi adımı (Devam ile);
    /// Highlight = vurgulanacak düğmelerin adı: önek, ya da "önek*sonek" (ör. "depot-line-*-plus").</summary>
    public sealed record TutorialStep(string Key, Func<TutorialFacts, bool> Done, string Highlight = null)
    {
        public string TitleKey => "tutorial." + Key + ".title";
        public string BodyKey => "tutorial." + Key + ".body";
        public bool IsInfo => Done == null;
    }

    /// <summary>
    /// Koşulla ilerleyen öğretici (tasarım: docs/specs/2026-12-01-egitim-tasarim.md). Koşul sağlanınca adım geçilir ve geri
    /// dönülmez; bir sonraki adımın koşulu zaten sağlanıyorsa o da hemen geçilir. Bilgi adımları Continue ister.
    /// </summary>
    public sealed class TutorialState
    {
        public static readonly IReadOnlyList<TutorialStep> Steps = new[]
        {
            new TutorialStep("welcome", null),
            new TutorialStep("camera", null),
            new TutorialStep("heatmap", f => f.HeatmapOn, "heatmap-btn"),
            new TutorialStep("mode", f => f.Drawing && f.Mode == TransitMode.Metro, "tool-mode-metro"),
            new TutorialStep("stations", f => f.DraftStops >= 3),
            new TutorialStep("build", f => f.Lines >= 1),
            new TutorialStep("depot", f => f.Depots >= 1, "line-depot-build-"),
            new TutorialStep("buy", f => f.Vehicles >= 1, "depot-buy-"),
            new TutorialStep("assign", f => f.AssignedVehicles >= 1, "depot-line-*-plus"),
            new TutorialStep("run", f => f.Speed >= 2 && f.Riders > 0, "hud-speed-4"),
            new TutorialStep("done", null),
        };

        public int Index { get; private set; }
        public bool Finished { get; private set; }
        public bool Skipped { get; private set; }
        public TutorialStep Current => Finished ? null : Steps[Index];
        public event Action Changed;

        /// <summary>Koşullu adımlar: sağlananları sırayla geçer (bilgi adımında durur).</summary>
        public void Update(TutorialFacts f)
        {
            if (Finished || f == null) return;
            bool moved = false;
            while (!Finished && Current.Done != null && Current.Done(f))
            {
                Next();
                moved = true;
            }
            if (moved) Changed?.Invoke();
        }

        /// <summary>Bilgi adımında "Devam" (son adımda eğitimi bitirir); koşullu adımda etkisiz.</summary>
        public void Continue()
        {
            if (Finished || !Current.IsInfo) return;
            Next();
            Changed?.Invoke();
        }

        public void Skip()
        {
            if (Finished) return;
            Finished = true;
            Skipped = true;
            Changed?.Invoke();
        }

        void Next()
        {
            if (Index >= Steps.Count - 1) Finished = true;
            else Index++;
        }
    }
}
