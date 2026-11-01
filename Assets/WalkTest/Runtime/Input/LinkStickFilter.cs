using UnityEngine;

namespace Zelda.WalkTest
{
    public static class LinkStickFilter
    {
        public static Vector2 Apply(Vector2 raw, float deadZone, float responsePower)
        {
            float length = Mathf.Clamp01(raw.magnitude);
            if (length <= deadZone) return Vector2.zero;
            float magnitude = Mathf.Pow(Mathf.InverseLerp(deadZone, 1f, length), responsePower);
            return raw.normalized * magnitude;
        }
    }
}
