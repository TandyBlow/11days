// Minimal UnityEngine.Vector2Int shim so FountainZone.cs compiles in a plain .NET console check.
namespace UnityEngine
{
    public struct Vector2Int
    {
        public int x;
        public int y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
    }
}
