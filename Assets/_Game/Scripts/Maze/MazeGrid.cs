using System;
using System.Collections.Generic;

namespace MazeCollector
{
    [Flags]
    public enum Wall : byte
    {
        None = 0,
        North = 1,
        East = 2,
        South = 4,
        West = 8,
        All = 15
    }

    /// <summary>
    /// A rectangular grid of cells. Cell (x, y) has x growing east and y growing north.
    /// Each cell stores which of its four walls are still standing.
    /// </summary>
    public sealed class MazeGrid
    {
        public static readonly Wall[] Directions = { Wall.North, Wall.East, Wall.South, Wall.West };

        readonly Wall[] _walls;

        public int Width { get; }
        public int Height { get; }
        public int CellCount => Width * Height;

        public MazeGrid(int width, int height)
        {
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            Height = height;
            _walls = new Wall[width * height];
            for (int i = 0; i < _walls.Length; i++) _walls[i] = Wall.All;
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public int Index(int x, int y) => y * Width + x;
        public int X(int index) => index % Width;
        public int Y(int index) => index / Width;

        public bool HasWall(int x, int y, Wall wall) => (_walls[Index(x, y)] & wall) != 0;

        public static void Delta(Wall dir, out int dx, out int dy)
        {
            switch (dir)
            {
                case Wall.North: dx = 0; dy = 1; break;
                case Wall.East: dx = 1; dy = 0; break;
                case Wall.South: dx = 0; dy = -1; break;
                case Wall.West: dx = -1; dy = 0; break;
                default: throw new ArgumentException("Expected a single direction.", nameof(dir));
            }
        }

        public static Wall Opposite(Wall dir)
        {
            switch (dir)
            {
                case Wall.North: return Wall.South;
                case Wall.East: return Wall.West;
                case Wall.South: return Wall.North;
                case Wall.West: return Wall.East;
                default: throw new ArgumentException("Expected a single direction.", nameof(dir));
            }
        }

        /// <summary>Removes the wall between a cell and its neighbour. The outer boundary can never be carved.</summary>
        public void Carve(int x, int y, Wall dir)
        {
            Delta(dir, out int dx, out int dy);
            int nx = x + dx, ny = y + dy;
            if (!InBounds(nx, ny)) throw new ArgumentException("Cannot carve through the outer boundary.");
            _walls[Index(x, y)] &= ~dir;
            _walls[Index(nx, ny)] &= ~Opposite(dir);
        }

        public int OpenCount(int x, int y)
        {
            int n = 0;
            foreach (var d in Directions) if (!HasWall(x, y, d)) n++;
            return n;
        }

        public bool IsDeadEnd(int x, int y) => OpenCount(x, y) == 1;

        public IEnumerable<Wall> OpenDirections(int x, int y)
        {
            foreach (var d in Directions) if (!HasWall(x, y, d)) yield return d;
        }

        /// <summary>Number of open edges between neighbouring cells.</summary>
        public int PassageCount()
        {
            int n = 0;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (x + 1 < Width && !HasWall(x, y, Wall.East)) n++;
                if (y + 1 < Height && !HasWall(x, y, Wall.North)) n++;
            }
            return n;
        }
    }
}
