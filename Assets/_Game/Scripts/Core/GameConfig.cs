using UnityEngine;

namespace MazeCollector
{
    /// <summary>Tunable settings for one run of the game. Lives as an asset so it can be tweaked without code.</summary>
    [CreateAssetMenu(menuName = "Maze Collector/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Maze")]
        [Min(4)] public int width = 8;
        [Min(4)] public int height = 8;
        public float cellSize = 4f;
        public float wallHeight = 3f;
        public float wallThickness = 0.4f;

        [Tooltip("Fraction of dead ends opened into loops. 0 gives a perfect maze.")]
        [Range(0f, 1f)] public float loopFactor = 0.12f;

        [Header("Content")]
        [Min(1)] public int collectibleCount = 4;
        public int lampCount = 8;
        [Range(1, 4)] public int zoneCount = 4;

        [Header("Enemy")]
        public bool enemyEnabled = true;
        [Tooltip("Seconds after a run begins before the enemy starts moving.")]
        public float enemyWakeDelay = 6f;

        [Header("Seed")]
        [Tooltip("Fixed seed so the demo maze is identical every run. 0 picks a random one.")]
        public int seed = 20261207;
    }
}
