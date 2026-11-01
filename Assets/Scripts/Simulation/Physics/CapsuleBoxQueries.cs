using System;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    /// <summary>完整线段胶囊与 OBB 的距离、穿透及连续扫掠；不采样胶囊表面。</summary>
    public static class CapsuleBoxQueries
    {
        public readonly struct Contact
        {
            public readonly Fix64 Separation;
            public readonly FixVector3 Normal, Point;
            public Contact(Fix64 separation, FixVector3 normal, FixVector3 point)
            { Separation = separation; Normal = normal; Point = point; }
        }

        public static Contact Distance(CapsuleShape capsule, BoxShape box)
        {
            FixVector3 a = box.ToLocal(capsule.Bottom), b = box.ToLocal(capsule.Top);
            ClosestSegmentBox(a, b, box.HalfExtents, out FixVector3 segmentPoint, out FixVector3 boxPoint);
            FixVector3 difference = segmentPoint - boxPoint;
            Fix64 distance = difference.Length;
            if (distance > PhysicsMath.Tolerance)
                return new Contact(distance - capsule.Radius, box.Rotation.Rotate(difference / distance).Normalized,
                    box.ToWorld(boxPoint));

            // 线段穿过盒子内部时，沿盒子局部面法线把整个胶囊移出。
            // 等深时固定按 X+/X-/Y+/Y-/Z+/Z- 取舍。
            Fix64 depth = Fix64.MaxValue;
            FixVector3 normal = PhysicsMath.Axis(0);
            for (int i = 0; i < 3; i++)
            {
                Fix64 low = PhysicsMath.Min(PhysicsMath.Axis(a, i), PhysicsMath.Axis(b, i));
                Fix64 high = PhysicsMath.Max(PhysicsMath.Axis(a, i), PhysicsMath.Axis(b, i));
                Fix64 extent = PhysicsMath.Axis(box.HalfExtents, i);
                Fix64 positive = extent - low + capsule.Radius;
                Fix64 negative = high + extent + capsule.Radius;
                if (positive < depth) { depth = positive; normal = PhysicsMath.Axis(i); }
                if (negative < depth) { depth = negative; normal = -PhysicsMath.Axis(i); }
            }
            return new Contact(-depth, box.Rotation.Rotate(normal).Normalized, box.ToWorld(boxPoint));
        }

        public static bool Sweep(CapsuleShape capsule, BoxShape box, FixVector3 displacement,
            out Fix64 fraction, out Contact contact, out bool iterationLimit)
        {
            fraction = Fix64.Zero;
            iterationLimit = false;
            contact = default;
            if (!capsule.Bounds.Swept(displacement).Overlaps(box.Bounds)) return false;
            // 保守推进：每步只前进到当前分离平面，避免高速穿过薄墙。
            for (int i = 0; i < 40; i++)
            {
                contact = Distance(capsule.Translated(displacement * fraction), box);
                Fix64 closing = -FixVector3.Dot(displacement, contact.Normal);
                if (contact.Separation <= PhysicsMath.Tolerance)
                    return closing > PhysicsMath.Tolerance || contact.Separation < -PhysicsMath.Tolerance;
                if (closing <= Fix64.Zero) return false;
                Fix64 step = contact.Separation / closing;
                if (step <= Fix64.Epsilon) return true;
                fraction += step;
                if (fraction > Fix64.One) return false;
            }
            // 不收敛时停在已确认安全的位置，不把剩余位移直接放行。
            contact = Distance(capsule.Translated(displacement * fraction), box);
            iterationLimit = true;
            return true;
        }

        private static FixVector3 ClampToBox(FixVector3 p, FixVector3 e) => new FixVector3(
            PhysicsMath.Clamp(p.X, -e.X, e.X), PhysicsMath.Clamp(p.Y, -e.Y, e.Y), PhysicsMath.Clamp(p.Z, -e.Z, e.Z));

        private static void ClosestSegmentBox(FixVector3 a, FixVector3 b, FixVector3 e,
            out FixVector3 segmentPoint, out FixVector3 boxPoint)
        {
            FixVector3 d = b - a;
            Span<Fix64> cuts = stackalloc Fix64[8];
            int count = 2;
            cuts[0] = Fix64.Zero; cuts[1] = Fix64.One;
            for (int axis = 0; axis < 3; axis++)
            {
                Fix64 delta = PhysicsMath.Axis(d, axis);
                if (delta == Fix64.Zero) continue;
                Fix64 origin = PhysicsMath.Axis(a, axis), extent = PhysicsMath.Axis(e, axis);
                AddCut((-extent - origin) / delta, cuts, ref count);
                AddCut((extent - origin) / delta, cuts, ref count);
            }
            for (int i = 1; i < count; i++)
            {
                Fix64 value = cuts[i]; int j = i;
                while (j > 0 && cuts[j - 1] > value) { cuts[j] = cuts[j - 1]; j--; }
                cuts[j] = value;
            }
            Fix64 best = Fix64.MaxValue;
            segmentPoint = a; boxPoint = ClampToBox(a, e);
            for (int i = 0; i < count - 1; i++)
            {
                Fix64 lo = cuts[i], hi = cuts[i + 1], mid = (lo + hi) * Fix64.Half;
                Fix64 numerator = Fix64.Zero, denominator = Fix64.Zero;
                for (int axis = 0; axis < 3; axis++)
                {
                    Fix64 origin = PhysicsMath.Axis(a, axis), delta = PhysicsMath.Axis(d, axis);
                    Fix64 extent = PhysicsMath.Axis(e, axis), sample = origin + delta * mid;
                    if (sample >= -extent && sample <= extent) continue;
                    Fix64 boundary = sample < -extent ? -extent : extent;
                    numerator += delta * (origin - boundary);
                    denominator += delta * delta;
                }
                Fix64 t = denominator > Fix64.Zero ? PhysicsMath.Clamp(-numerator / denominator, lo, hi) : lo;
                Consider(a + d * lo, e, ref best, ref segmentPoint, ref boxPoint);
                Consider(a + d * t, e, ref best, ref segmentPoint, ref boxPoint);
                Consider(a + d * hi, e, ref best, ref segmentPoint, ref boxPoint);
            }
        }

        private static void AddCut(Fix64 t, Span<Fix64> cuts, ref int count)
        { if (t > Fix64.Zero && t < Fix64.One) cuts[count++] = t; }

        private static void Consider(FixVector3 p, FixVector3 e, ref Fix64 best, ref FixVector3 segmentPoint, ref FixVector3 boxPoint)
        {
            FixVector3 q = ClampToBox(p, e);
            Fix64 distance = (p - q).LengthSquared;
            if (distance < best) { best = distance; segmentPoint = p; boxPoint = q; }
        }
    }
}
