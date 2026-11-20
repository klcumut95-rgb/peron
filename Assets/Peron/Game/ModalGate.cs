namespace Peron.Game
{
    /// <summary>
    /// Kalıcı pencere (rapor, duraklatma) harita girdisini keser. Pencereyi kapatan tuş (Enter/Esc) aynı karede
    /// haritaya da ulaşmasın diye kapanış karesi de engellenir.
    /// </summary>
    public sealed class ModalGate
    {
        int _closedFrame = int.MinValue;

        public void MarkClosed(int frame) => _closedFrame = frame;

        public bool Blocks(int frame, bool anyOpen) => anyOpen || frame == _closedFrame;
    }
}
