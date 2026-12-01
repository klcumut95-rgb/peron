using System.Collections.Generic;
using System.Linq;

namespace Peron.Game
{
    public sealed class Toast
    {
        public string Key { get; }
        public object[] Args { get; }
        public double ShownAt { get; internal set; }
        public long Serial { get; }
        /// <summary>Her gösterilişte artar (aynı bildirim yinelenince Serial aynı kalır, Version büyür).</summary>
        public long Version { get; internal set; }

        internal Toast(string key, object[] args, double at, long serial) { Key = key; Args = args; ShownAt = at; Serial = serial; }

        internal bool Same(string key, object[] args) =>
            Key == key && (Args ?? new object[0]).SequenceEqual(args ?? new object[0]);
    }

    /// <summary>Bildirimler: en çok 3 görünür, her biri 3 sn; aynısı art arda gelirse süresi yenilenir.</summary>
    public sealed class ToastQueue
    {
        public const int MaxVisible = 3;
        public const double Seconds = 3.0;

        readonly List<Toast> _items = new List<Toast>();
        long _serial, _version;

        public void Push(string key, object[] args, double now)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_items.Count > 0 && _items[_items.Count - 1].Same(key, args))
            {
                _items[_items.Count - 1].ShownAt = now;
                _items[_items.Count - 1].Version = ++_version;
                return;
            }
            _items.Add(new Toast(key, args, now, ++_serial) { Version = ++_version });
            while (_items.Count > MaxVisible) _items.RemoveAt(0);
        }

        public IReadOnlyList<Toast> Visible(double now)
        {
            _items.RemoveAll(t => now - t.ShownAt > Seconds);
            return _items;
        }
    }
}
