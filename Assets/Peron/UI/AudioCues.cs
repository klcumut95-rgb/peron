using System.Collections.Generic;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peron.UI
{
    /// <summary>Hangi olayın hangi sesi çalacağı (saf kurallar) ve arayüz kökündeki düğme tıklaması.</summary>
    public static class AudioCues
    {
        static readonly HashSet<string> ErrorKeys = new HashSet<string>
        {
            TextKeys.NoLineHere, TextKeys.LockedMode, TextKeys.LockedModel,
            SaveService.FailedKey, SaveService.FailedLeaveKey,
            TextKeys.For(CommitResult.TooFewStops), TextKeys.For(CommitResult.Geography),
            TextKeys.For(CommitResult.NotEnoughMoney), TextKeys.For(CommitResult.Invalid), TextKeys.For(CommitResult.Locked),
        };

        static readonly HashSet<string> PopKeys = new HashSet<string>
        {
            TextKeys.DepotBuilt, TextKeys.DepotUpgraded, TextKeys.VehicleBought,
        };

        /// <summary>Bildirim → ses: hatalar Error, depo/araç kazanımları Pop, bilgi mesajları sessiz.</summary>
        public static Sfx? ForToast(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (ErrorKeys.Contains(key) || key.StartsWith("geo.")) return Sfx.Error;
            if (PopKeys.Contains(key)) return Sfx.Pop;
            if (key.StartsWith("fleet.") && key != TextKeys.For(FleetResult.Ok) && key != TextKeys.VehicleSold) return Sfx.Error;
            return null;
        }

        /// <summary>Vaat tutuldu, dönem kapandı, şehir tamamlandı: hepsi ödül.</summary>
        public static Sfx ForStory(StoryEventKind kind) => Sfx.Reward;

        /// <summary>Kamera uzaklığına göre ortam: yakında şehir uğultusu, kıyıda/orta yükseklikte dalga; çok yüksekte ikisi de azalır.</summary>
        public static (float hum, float waves) Ambient(float cameraDistance)
        {
            float t = Mathf.InverseLerp(Mathf.Log(600f), Mathf.Log(40000f), Mathf.Log(Mathf.Max(1f, cameraDistance)));
            return (Mathf.Lerp(0.9f, 0.25f, t), Mathf.Lerp(0.45f, 0.1f, t));
        }

        /// <summary>Kökteki her etkin düğme tıklaması "tık" çalar.</summary>
        public static void AttachClicks(VisualElement root)
        {
            if (root == null) return;
            root.RegisterCallback<ClickEvent>(e => ClickFrom(e.target), TrickleDown.TrickleDown);
            // Klavye/gamepad ile odaklı düğmeyi etkinleştirmek (Enter/Space) de tıklar.
            root.RegisterCallback<NavigationSubmitEvent>(e => ClickFrom(e.target), TrickleDown.TrickleDown);
        }

        static void ClickFrom(IEventHandler target)
        {
            for (var v = target as VisualElement; v != null; v = v.parent)
                if (v is Button b)
                {
                    if (b.enabledInHierarchy) AudioDirector.Current?.Play(Sfx.Click);
                    return;
                }
        }
    }

    /// <summary>Kare kare durumdan ses olayları çıkarır: yeni durak (Pop), yeni bildirim (ForToast), ekran açılışı (Swoosh).
    /// İlk adım yalnız durumu kaydeder (eski bildirimler yeniden çalınmaz). Aynı bildirim yinelenirse (Version) yine çalar.</summary>
    public sealed class AudioCueTracker
    {
        int _stops;
        long _serial = -1;
        bool _screen;

        public List<Sfx> Step(int draftStops, IReadOnlyList<Toast> toasts, bool screenOpen)
        {
            var outp = new List<Sfx>();
            long max = _serial < 0 ? 0 : _serial;
            if (toasts != null)
                foreach (var t in toasts)
                {
                    if (_serial >= 0 && t.Version > _serial && AudioCues.ForToast(t.Key) is Sfx s) outp.Add(s);
                    if (t.Version > max) max = t.Version;
                }
            if (_serial >= 0)
            {
                if (draftStops > _stops) outp.Add(Sfx.Pop);
                if (screenOpen && !_screen) outp.Add(Sfx.Swoosh);
            }
            _serial = max;
            _stops = draftStops;
            _screen = screenOpen;
            return outp;
        }
    }
}
