using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Basit ikili min-yığın (.NET Standard 2.1'de PriorityQueue yok).
    /// Eşit önceliklerde ekleme sırası korunur, böylece sonuç deterministik olur.</summary>
    internal sealed class MinHeap<T>
    {
        readonly List<(double Priority, long Seq, T Item)> _items = new List<(double, long, T)>();
        long _seq;

        public int Count => _items.Count;

        public void Push(T item, double priority)
        {
            _items.Add((priority, _seq++, item));
            int i = _items.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Less(i, parent)) break;
                Swap(i, parent);
                i = parent;
            }
        }

        public T Pop(out double priority)
        {
            var top = _items[0];
            int last = _items.Count - 1;
            _items[0] = _items[last];
            _items.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < _items.Count && Less(l, m)) m = l;
                if (r < _items.Count && Less(r, m)) m = r;
                if (m == i) break;
                Swap(i, m);
                i = m;
            }
            priority = top.Priority;
            return top.Item;
        }

        bool Less(int a, int b) =>
            _items[a].Priority < _items[b].Priority ||
            (_items[a].Priority == _items[b].Priority && _items[a].Seq < _items[b].Seq);

        void Swap(int a, int b) { var t = _items[a]; _items[a] = _items[b]; _items[b] = t; }
    }
}
