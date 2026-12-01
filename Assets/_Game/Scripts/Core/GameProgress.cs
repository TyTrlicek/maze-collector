using System;

namespace MazeCollector
{
    public sealed class GameProgress
    {
        public int Total { get; private set; }
        public int Collected { get; private set; }
        public bool AllCollected => Total > 0 && Collected >= Total;
        public bool HasWon { get; private set; }

        public event Action<int, int> CountChanged;
        public event Action Won;

        public void Register()
        {
            Total++;
            CountChanged?.Invoke(Collected, Total);
        }

        public void Collect()
        {
            if (Collected >= Total) return;
            Collected++;
            CountChanged?.Invoke(Collected, Total);
        }

        public bool TryWin()
        {
            if (!AllCollected || HasWon) return false;
            HasWon = true;
            Won?.Invoke();
            return true;
        }
    }
}
