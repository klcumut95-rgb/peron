using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Peron.Game;
using Peron.Presentation;
using UnityEngine.UIElements;

namespace Peron.UI
{
    public enum SaveListMode { Save, Load }

    /// <summary>
    /// Kayıt yerleri listesi. Kaydet: yalnız elle yerler, dolu yere yazmak onay ister. Yükle: otomatik dahil; boş, bozuk,
    /// şehri olmayan satır devre dışı; kaydedilmemiş ilerleme varken (needsConfirm) yükleme onay ister.
    /// </summary>
    public sealed class SaveListView : ScreenView
    {
        readonly IReadOnlyList<CityInfo> _cities;
        readonly Func<bool> _needsConfirm;
        readonly VisualElement _rows, _confirm;
        IReadOnlyList<SaveSlotInfo> _slots = Array.Empty<SaveSlotInfo>();
        Action _confirmed;
        string _confirmKey, _errorKey;

        public SaveListMode Mode { get; private set; }
        public bool ConfirmOpen => _confirmed != null;
        public event Action<string> SaveChosen, LoadChosen;
        public event Action Back;

        public SaveListView(VisualElement root, IReadOnlyList<CityInfo> cities, Func<bool> needsConfirm) : base(root, "save-list")
        {
            _cities = cities ?? Array.Empty<CityInfo>();
            _needsConfirm = needsConfirm ?? (() => false);
            _rows = Q<VisualElement>("save-rows");
            _confirm = Q<VisualElement>("save-confirm");
            Bind(Q<Button>("save-confirm-yes"), () => { var a = _confirmed; CloseConfirm(); a?.Invoke(); });
            Bind(Q<Button>("save-confirm-no"), CloseConfirm);
            Bind(Q<Button>("save-back"), () => { Hide(); Back?.Invoke(); });
            Refresh();
        }

        /// <summary>Yükleme/kaydetme hatasını listenin üstünde gösterir (Open sonrası; bir sonraki Open temizler).</summary>
        public void ShowError(SaveError e)
        {
            _errorKey = e switch
            {
                SaveError.NewerVersion => "save.error.newer",
                SaveError.CityMissing => "save.error.city_missing_title",
                SaveError.WriteFailed => "save.failed",
                SaveError.None => null,
                _ => "save.error.corrupt",
            };
            Refresh();
        }

        public void Open(SaveListMode mode, IReadOnlyList<SaveSlotInfo> slots)
        {
            _errorKey = null;
            Mode = mode;
            _slots = slots ?? Array.Empty<SaveSlotInfo>();
            CloseConfirm();
            Show();
        }

        public override void Hide()
        {
            CloseConfirm();
            base.Hide();
        }

        void Ask(string key, Action then)
        {
            _confirmKey = key;
            _confirmed = then;
            _confirm.RemoveFromClassList("save-confirm--hidden");
            Refresh();
        }

        void CloseConfirm()
        {
            _confirmed = null;
            _confirmKey = null;
            _confirm.AddToClassList("save-confirm--hidden");
        }

        void Choose(SaveSlotInfo s)
        {
            string slot = s.Slot;
            if (Mode == SaveListMode.Save)
            {
                if (s.Exists) Ask("save.confirm_overwrite", () => Finish(() => SaveChosen?.Invoke(slot)));
                else Finish(() => SaveChosen?.Invoke(slot));
            }
            else if (_needsConfirm()) Ask("save.confirm_load_unsaved", () => Finish(() => LoadChosen?.Invoke(slot)));
            else Finish(() => LoadChosen?.Invoke(slot));
        }

        void Finish(Action raise)
        {
            Hide();
            raise();
        }

        static bool Loadable(SaveSlotInfo s) => s.Exists && s.Error == SaveError.None && s.CityAvailable;

        protected override void Refresh()
        {
            Q<Label>("save-title").text = Loc.Get(Mode == SaveListMode.Save ? "save.title_save" : "save.title_load");
            Q<Button>("save-confirm-yes").text = Loc.Get("save.yes");
            Q<Button>("save-confirm-no").text = Loc.Get("save.no");
            Q<Button>("save-back").text = Loc.Get("save.back");
            Q<Label>("save-confirm-text").text = _confirmKey != null ? Loc.Get(_confirmKey) : "";
            var error = Q<Label>("save-error");
            error.text = _errorKey != null ? Loc.Get(_errorKey) : "";
            error.style.display = _errorKey != null ? DisplayStyle.Flex : DisplayStyle.None;

            Unbind("save-slot-");
            _rows.Clear();
            foreach (var s in _slots)
            {
                if (Mode == SaveListMode.Save && s.IsAuto) continue;
                var b = new Button { name = s.IsAuto ? "save-slot-auto" : "save-" + s.Slot, text = RowText(s) };
                b.AddToClassList("btn");
                b.AddToClassList("save-slot");
                bool enabled = Mode == SaveListMode.Save || Loadable(s);
                if (enabled)
                {
                    var info = s;
                    Bind(b, () => Choose(info));
                }
                else
                {
                    b.AddToClassList("save-slot--disabled");
                    b.SetEnabled(false);
                }
                _rows.Add(b);
            }
        }

        string RowText(SaveSlotInfo s)
        {
            string body;
            if (!s.Exists) body = Loc.Get("save.empty");
            else if (s.Error == SaveError.NewerVersion) body = Loc.Get("save.error.newer");
            else if (s.Error != SaveError.None) body = Loc.Get("save.error.corrupt");
            else
            {
                string city = _cities.FirstOrDefault(c => c.Id == s.CityId)?.Name(Loc.Language) ?? s.CityId;
                string mode = s.Mode == "Career" && s.StoryChapter > 0 ? Loc.Get("career.save_mode", s.StoryChapter)
                    : Loc.Get(s.Mode == "Today" ? "menu.mode_today" : s.Mode == "Career" ? "menu.mode_career"
                        : s.Mode == "Tutorial" ? "menu.mode_tutorial" : "menu.mode_empty");
                string when = DateTime.TryParse(s.SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)
                    ? Fmt.DateTime(t.ToLocalTime(), Loc.Language) : "";
                body = Loc.Get("save.row", city, mode, s.Year, s.Day + 1, Fmt.Money(s.Balance, Loc.Language), when);
                if (!s.CityAvailable) body = Loc.Get("save.error.city_missing") + " " + body;
            }
            return s.IsAuto ? Loc.Get("save.row_auto", Loc.Get("save.auto"), body) : body;
        }
    }
}
