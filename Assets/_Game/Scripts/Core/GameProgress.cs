using System;

namespace MazeCollector
{
    /// <summary>
    /// Pure C# counting and win logic. GameManager wraps one of these so the rules can be unit tested
    /// without a scene.
    /// </summary>
    public sealed class GameProgress
    {
        public int Total { get; private set; }
        public int Collected { get; private set; }
        public bool AllCollected => Total > 0 && Collected >= Total;
        public bool HasWon { get; private set; }

        /// <summary>Raised with (collected, total) whenever either number changes.</summary>
        public event Action<int, int> CountChanged;
        public event Action Won;

        /// <summary>Each collectible calls this once when it appears.</summary>
        public void Register()
        {
            Total++;
            CountChanged?.Invoke(Collected, Total);
        }

        /// <summary>A collectible calls this when the player picks it up. Extra calls past the total are ignored.</summary>
        public void Collect()
        {
            if (Collected >= Total) return;
            Collected++;
            CountChanged?.Invoke(Collected, Total);
        }

        /// <summary>The exit calls this when the player enters. Returns false while items remain or after winning.</summary>
        public bool TryWin()
        {
            if (!AllCollected || HasWon) return false;
            HasWon = true;
            Won?.Invoke();
            return true;
        }
    }
}
