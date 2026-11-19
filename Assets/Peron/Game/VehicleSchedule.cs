using System;

namespace Peron.Game
{
    /// <summary>
    /// Görsel araç akışı (simülasyondan bağımsız). Tek yön süresi T = L/hız + (n-1)·bekleme; araç her varışta
    /// bekler. Normal hatta döngü 2T (gidiş + dönüş), halka hatta T ve yön hep +1. Araç i, döngünün i/araç
    /// kadar ilerisinden başlar.
    /// </summary>
    public static class VehicleSchedule
    {
        public const float VisualSpeedFactor = 50f;
        public const float DwellSeconds = 0.6f;

        /// <param name="stopDistances">Durakların hat başından uzaklıkları (artan; ilki 0).</param>
        public static (float distance, int direction) PositionAt(float[] stopDistances, int vehicles, int vehicleIndex,
            float timeSeconds, float speedMps, bool loop = false)
        {
            if (stopDistances == null || stopDistances.Length < 2 || !(speedMps > 0)) return (0, 1);
            int n = stopDistances.Length;
            float length = stopDistances[n - 1];
            if (!(length > 0)) return (0, 1);
            if (float.IsNaN(timeSeconds) || float.IsInfinity(timeSeconds)) timeSeconds = 0;
            vehicles = Math.Max(1, vehicles);

            float oneWay = length / speedMps + (n - 1) * DwellSeconds;
            float cycle = loop ? oneWay : 2 * oneWay;
            float phase = timeSeconds + (float)(((vehicleIndex % vehicles) + vehicles) % vehicles) * cycle / vehicles;
            phase %= cycle;
            if (phase < 0) phase += cycle;

            if (phase < oneWay) return (Forward(stopDistances, phase, speedMps, false), 1);
            return (length - Forward(stopDistances, phase - oneWay, speedMps, true), -1);
        }

        /// <summary>Gidiş zaman çizelgesinde u saniyedeki uzaklık (reverse: dönüşte geçilen uzaklık).</summary>
        static float Forward(float[] d, float u, float speed, bool reverse)
        {
            int n = d.Length;
            float length = d[n - 1];
            float pos = 0;
            for (int i = 0; i < n - 1; i++)
            {
                float seg = reverse ? d[n - 1 - i] - d[n - 2 - i] : d[i + 1] - d[i];
                float travel = seg / speed;
                if (u < travel) return Math.Min(length, pos + u * speed);
                u -= travel;
                pos += seg;
                if (u < DwellSeconds) return Math.Min(length, pos);
                u -= DwellSeconds;
            }
            return length;
        }
    }
}
