using UnityEngine;

namespace Gape
{
    /// Deterministic RNG (xorshift32) so every machine plants the same forest.
    public sealed class Rng
    {
        uint s;
        public Rng(uint seed) { s = seed == 0 ? 0x9E3779B9u : seed; }
        public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s >> 8) * (1f / 16777216f); }
        public float Range(float a, float b) => a + (b - a) * Next();
    }

    public static class U
    {
        public static float R(float a, float b) => Random.Range(a, b);
        public static float R(Vector2 v) => Random.Range(v.x, v.y);
        public static float Rnd => Random.value;
        public static float Approach(float v, float t, float dt, float rate) => v < t ? Mathf.Min(t, v + rate * dt) : Mathf.Max(t, v - rate * dt);
        public static float SStep(float x, float a, float b) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        public static float Hyp(float x, float z) => Mathf.Sqrt(x * x + z * z);
        public static float FlatDist(Vector3 a, Vector3 b) => Hyp(a.x - b.x, a.z - b.z);
        public static float AngTo(float a, float b, float dt, float rate)
        {
            float d = b - a; d = Mathf.Atan2(Mathf.Sin(d), Mathf.Cos(d));
            return a + Mathf.Clamp(d, -rate * dt, rate * dt);
        }
        public static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        public static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        /// yaw (radians) so that +Z faces along (dx,dz); matches Unity's forward = +Z
        public static float Yaw(float dx, float dz) => Mathf.Atan2(dx, dz);
    }
}
