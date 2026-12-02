using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>A captured picture cut into triangles that fly outward from the center, spin and fade (0..1 Progress).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ShatterGraphic : MaskableGraphic
    {
        // Cut layout: spokes around the center, crossed by rings; outer ring reaches past the corners.
        private const int Spokes = 14;
        private static readonly float[] Rings = { 0.12f, 0.32f, 0.6f, 1.2f };
        private const float AngleJitter = 0.35f;
        private const float RingJitter = 0.25f;
        // Motion in screen fractions per unit of progress, plus a pull downward so pieces fall away.
        private const float MinSpeed = 0.25f;
        private const float MaxSpeed = 0.7f;
        private const float Fall = 0.5f;
        private const float MaxSpinDegrees = 220f;

        private struct Shard
        {
            public Vector2 A, B, C, Center, Velocity;
            public float Spin;
        }

        private readonly List<Shard> _shardList = new List<Shard>();
        private Texture _texture;
        private float _progress;

        public override Texture mainTexture => _texture != null ? _texture : s_WhiteTexture;

        public float Progress
        {
            get => _progress;
            set
            {
                _progress = value;
                SetVerticesDirty();
            }
        }

        public void Break(Texture picture, int seed)
        {
            _texture = picture;
            _progress = 0f;
            BuildShards(seed);
            SetMaterialDirty();
            SetVerticesDirty();
        }

        private void BuildShards(int seed)
        {
            _shardList.Clear();
            var random = new System.Random(seed);
            float Jitter(float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

            var center = new Vector2(0.5f, 0.5f);
            // points[ring][spoke], ring -1 is the center itself.
            var points = new Vector2[Rings.Length, Spokes];
            float step = Mathf.PI * 2f / Spokes;
            var angles = new float[Spokes];
            for (int s = 0; s < Spokes; s++) angles[s] = s * step + Jitter(step * AngleJitter);
            for (int r = 0; r < Rings.Length; r++)
            {
                for (int s = 0; s < Spokes; s++)
                {
                    float radius = Rings[r] * (1f + Jitter(RingJitter));
                    // Screens are wider than tall: stretch horizontally so rings stay roughly round on screen.
                    points[r, s] = center + new Vector2(Mathf.Cos(angles[s]) * radius * 0.5625f, Mathf.Sin(angles[s]) * radius);
                }
            }
            for (int s = 0; s < Spokes; s++)
            {
                int n = (s + 1) % Spokes;
                AddShard(center, points[0, s], points[0, n], random);
                for (int r = 0; r + 1 < Rings.Length; r++)
                {
                    AddShard(points[r, s], points[r + 1, s], points[r + 1, n], random);
                    AddShard(points[r, s], points[r + 1, n], points[r, n], random);
                }
            }
        }

        private void AddShard(Vector2 a, Vector2 b, Vector2 c, System.Random random)
        {
            var mid = (a + b + c) / 3f;
            var away = mid - new Vector2(0.5f, 0.5f);
            if (away.sqrMagnitude < 1e-6f) away = Vector2.up;
            float speed = Mathf.Lerp(MinSpeed, MaxSpeed, (float)random.NextDouble());
            _shardList.Add(new Shard
            {
                A = a, B = b, C = c, Center = mid,
                Velocity = away.normalized * speed,
                Spin = ((float)random.NextDouble() * 2f - 1f) * MaxSpinDegrees,
            });
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            // Ease out: the break is sudden, then the pieces drift and fade.
            float move = 1f - (1f - _progress) * (1f - _progress);
            byte alpha = (byte)(255 * Mathf.Clamp01(1f - _progress * _progress));
            var tint = (Color32)color;
            tint.a = (byte)(tint.a * alpha / 255);

            foreach (var shard in _shardList)
            {
                var offset = shard.Velocity * move + Vector2.down * (Fall * _progress * _progress);
                var rotation = Quaternion.Euler(0f, 0f, shard.Spin * move);
                int start = vh.currentVertCount;
                AddVertex(vh, rect, shard, shard.A, offset, rotation, tint);
                AddVertex(vh, rect, shard, shard.B, offset, rotation, tint);
                AddVertex(vh, rect, shard, shard.C, offset, rotation, tint);
                vh.AddTriangle(start, start + 1, start + 2);
            }
        }

        private static void AddVertex(VertexHelper vh, Rect rect, Shard shard, Vector2 uv, Vector2 offset, Quaternion rotation, Color32 tint)
        {
            Vector2 local = (Vector2)(rotation * (uv - shard.Center)) + shard.Center + offset;
            var position = new Vector2(rect.xMin + local.x * rect.width, rect.yMin + local.y * rect.height);
            vh.AddVert(position, tint, uv);
        }
    }
}
