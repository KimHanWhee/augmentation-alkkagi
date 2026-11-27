namespace Alkkagi.Gameplay
{
    /// <summary>Bridges Unity vectors and the System.Numerics vectors used by Core.</summary>
    public static class VectorExtensions
    {
        public static System.Numerics.Vector2 ToNumerics(this UnityEngine.Vector2 v) => new System.Numerics.Vector2(v.x, v.y);

        public static UnityEngine.Vector2 ToUnity(this System.Numerics.Vector2 v) => new UnityEngine.Vector2(v.X, v.Y);
    }
}
