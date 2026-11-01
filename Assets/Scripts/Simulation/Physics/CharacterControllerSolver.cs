using System.Collections.Generic;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Simulation.Physics
{
    public static class CharacterControllerSolver
    {
        private const int MaxIterations = 8;
        private readonly struct Hit
        {
            public readonly long ActorId;
            public readonly Fix64 Fraction;
            public readonly FixVector3 Normal;
            public readonly bool Limit;
            public Hit(long id, Fix64 fraction, FixVector3 normal, bool limit)
            { ActorId = id; Fraction = fraction; Normal = normal; Limit = limit; }
        }

        public static CharacterMoveResult Move(CapsuleShape shape, FixVector3 displacement,
            IReadOnlyList<PhysicsBox> boxes, CharacterControllerConfig config, bool wasGrounded)
        {
            CapsuleShape capsule = shape.Inflated(config.SkinWidth);
            FixVector3 offset = FixVector3.Zero;
            bool limit = !Recover(ref capsule, boxes, ref offset);
            FixVector3 recovery = offset;
            if (limit) return new CharacterMoveResult(offset, recovery, FixVector3.Zero,
                CharacterCollisionFlags.None, 0, false, true);

            bool startedGrounded = Ground(capsule, boxes, config, config.GroundProbeDistance, out _);
            Slide(capsule, displacement, boxes, config, out FixVector3 motion, out CharacterCollisionFlags flags, out limit);
            bool steppedGrounded = false;
            Hit stepGround = default;
            if ((wasGrounded || startedGrounded) && displacement.Y <= PhysicsMath.Tolerance
                && config.StepOffset > PhysicsMath.Tolerance && (flags & CharacterCollisionFlags.Sides) != 0
                && TryStep(capsule, displacement, boxes, config, motion, out FixVector3 stepped, out stepGround))
            { motion = stepped; flags &= ~CharacterCollisionFlags.Sides; steppedGrounded = true; }
            offset += motion;
            capsule = capsule.Translated(motion);

            bool grounded = false;
            Hit ground = default;
            if (displacement.Y <= Fix64.Zero)
            {
                bool canSnap = startedGrounded || wasGrounded || (flags & CharacterCollisionFlags.Below) != 0;
                Fix64 probe = canSnap ? config.GroundProbeDistance : PhysicsMath.Tolerance * Fix64.FromInt(2);
                grounded = Ground(capsule, boxes, config, probe, out ground);
                if (grounded && canSnap)
                {
                    FixVector3 snap = -PhysicsMath.Up * (probe * ground.Fraction);
                    offset += snap;
                }
                if (!grounded && steppedGrounded) { grounded = true; ground = stepGround; }
            }
            flags = grounded ? flags | CharacterCollisionFlags.Below : flags & ~CharacterCollisionFlags.Below;
            return new CharacterMoveResult(offset, recovery, grounded ? ground.Normal : FixVector3.Zero,
                flags, grounded ? ground.ActorId : 0, grounded, limit);
        }

        private static bool Recover(ref CapsuleShape capsule, IReadOnlyList<PhysicsBox> boxes, ref FixVector3 offset)
        {
            for (int iteration = 0; iteration < MaxIterations; iteration++)
            {
                bool changed = false;
                foreach (PhysicsBox box in boxes)
                {
                    if (!capsule.Bounds.Overlaps(box.Shape.Bounds)) continue;
                    var contact = CapsuleBoxQueries.Distance(capsule, box.Shape);
                    if (contact.Separation >= -PhysicsMath.Tolerance) continue;
                    FixVector3 correction = contact.Normal * (-contact.Separation + PhysicsMath.Tolerance);
                    capsule = capsule.Translated(correction); offset += correction; changed = true;
                }
                if (!changed) return true;
            }
            foreach (PhysicsBox box in boxes)
                if (capsule.Bounds.Overlaps(box.Shape.Bounds)
                    && CapsuleBoxQueries.Distance(capsule, box.Shape).Separation < -PhysicsMath.Tolerance) return false;
            return true;
        }

        private static bool Cast(CapsuleShape capsule, FixVector3 displacement, IReadOnlyList<PhysicsBox> boxes, out Hit hit)
        {
            bool found = false; hit = default;
            foreach (PhysicsBox box in boxes)
            {
                if (!CapsuleBoxQueries.Sweep(capsule, box.Shape, displacement, out Fix64 fraction, out var contact, out bool limit)) continue;
                if (!found || fraction < hit.Fraction || (fraction == hit.Fraction && box.ActorId < hit.ActorId))
                { hit = new Hit(box.ActorId, fraction, contact.Normal, limit); found = true; }
            }
            return found;
        }

        private static bool Ground(CapsuleShape capsule, IReadOnlyList<PhysicsBox> boxes,
            CharacterControllerConfig config, Fix64 distance, out Hit hit)
        {
            distance = PhysicsMath.Max(distance, PhysicsMath.Tolerance * Fix64.FromInt(2));
            return Cast(capsule, -PhysicsMath.Up * distance, boxes, out hit) && !hit.Limit
                && hit.Normal.Y >= config.SlopeLimitCos;
        }

        private static void Slide(CapsuleShape capsule, FixVector3 displacement, IReadOnlyList<PhysicsBox> boxes,
            CharacterControllerConfig config, out FixVector3 motion, out CharacterCollisionFlags flags, out bool limit)
        {
            motion = FixVector3.Zero; flags = CharacterCollisionFlags.None; limit = false;
            var planes = new List<FixVector3>(3);
            FixVector3 remaining = displacement;
            for (int i = 0; i < MaxIterations; i++)
            {
                if (remaining.Length <= PhysicsMath.Tolerance) return;
                if (!Cast(capsule.Translated(motion), remaining, boxes, out Hit hit)) { motion += remaining; return; }
                motion += remaining * hit.Fraction;
                remaining *= Fix64.One - hit.Fraction;
                if (hit.Normal.Y >= config.SlopeLimitCos) flags |= CharacterCollisionFlags.Below;
                else if (hit.Normal.Y < -Fix64.Half) flags |= CharacterCollisionFlags.Above;
                else flags |= CharacterCollisionFlags.Sides;
                if (hit.Limit) { limit = true; return; }
                FixVector3 normal = hit.Normal;
                // 不可行走斜面按竖直墙约束水平运动，避免胶囊圆底沿陡面爬升。
                if (normal.Y > Fix64.Zero && normal.Y < config.SlopeLimitCos) normal = PhysicsMath.Horizontal(normal).Normalized;
                AddPlane(planes, normal);
                if (normal.Y == Fix64.Zero && hit.Normal.Y > Fix64.Zero) AddPlane(planes, hit.Normal);
                remaining = Clip(remaining, planes);
            }
            limit = remaining.Length > PhysicsMath.Tolerance;
        }

        private static void AddPlane(List<FixVector3> planes, FixVector3 normal)
        {
            // 方向接近的约束仍可能限制不同的位移，只合并完全相同的法线。
            foreach (FixVector3 plane in planes)
                if (plane.X == normal.X && plane.Y == normal.Y && plane.Z == normal.Z) return;
            planes.Add(normal);
        }

        private static FixVector3 Clip(FixVector3 desired, List<FixVector3> planes)
        {
            FixVector3 result = desired;
            for (int i = 0; i < planes.Count; i++)
            {
                Fix64 into = FixVector3.Dot(result, planes[i]);
                if (into >= Fix64.Zero) continue;
                result -= planes[i] * into;
                for (int j = 0; j < i; j++)
                {
                    if (FixVector3.Dot(result, planes[j]) >= -PhysicsMath.Tolerance) continue;
                    FixVector3 crease = FixVector3.Cross(planes[i], planes[j]).Normalized;
                    result = crease * FixVector3.Dot(desired, crease);
                    foreach (FixVector3 plane in planes)
                        if (FixVector3.Dot(result, plane) < -PhysicsMath.Tolerance) return FixVector3.Zero;
                }
            }
            return result;
        }

        private static bool TryStep(CapsuleShape capsule, FixVector3 displacement, IReadOnlyList<PhysicsBox> boxes,
            CharacterControllerConfig config, FixVector3 baseline, out FixVector3 result, out Hit support)
        {
            result = baseline; support = default;
            FixVector3 horizontal = PhysicsMath.Horizontal(displacement);
            if (horizontal.Length <= PhysicsMath.Tolerance) return false;
            FixVector3 up = PhysicsMath.Up * config.StepOffset;
            if (Cast(capsule, up, boxes, out Hit ceiling) && ceiling.Fraction < Fix64.One) return false;
            Slide(capsule.Translated(up), horizontal, boxes, config, out FixVector3 forward, out _, out bool limit);
            if (limit || FixVector3.Dot(PhysicsMath.Horizontal(forward), horizontal)
                <= FixVector3.Dot(PhysicsMath.Horizontal(baseline), horizontal) + PhysicsMath.Tolerance) return false;
            Fix64 downDistance = config.StepOffset + config.GroundProbeDistance + PhysicsMath.Max(Fix64.Zero, -displacement.Y);
            if (!Cast(capsule.Translated(up + forward), -PhysicsMath.Up * downDistance, boxes, out Hit landing)
                || landing.Limit || landing.Normal.Y <= PhysicsMath.Tolerance
                || !StepSupport(landing, boxes, config.SlopeLimitCos, capsule.Center + up + forward,
                    out FixVector3 supportNormal, out Fix64 surfaceHeight)) return false;
            // 比较真正支撑面的高度，防止圆底逐帧攀爬高于 StepOffset 的台阶。
            if (surfaceHeight - (capsule.Center.Y - capsule.Height * Fix64.Half)
                > config.StepOffset + PhysicsMath.Tolerance) return false;
            FixVector3 stepped = up + forward - PhysicsMath.Up * (downDistance * landing.Fraction);
            if (stepped.Y > config.StepOffset + PhysicsMath.Tolerance || stepped.Y < -config.GroundProbeDistance) return false;
            result = stepped; support = new Hit(landing.ActorId, landing.Fraction, supportNormal, false); return true;
        }

        private static bool StepSupport(Hit hit, IReadOnlyList<PhysicsBox> boxes, Fix64 slopeCos, FixVector3 center,
            out FixVector3 normal, out Fix64 height)
        {
            // 胶囊圆底刚接触台阶棱边时，分离法线会倾斜。显式迈步采用接触盒子的可行走面，
            // 避免每帧位移很小时永远卡在棱边；抬升高度和顶头仍由前面的完整扫掠约束。
            normal = FixVector3.Zero; height = Fix64.Zero;
            foreach (PhysicsBox box in boxes)
            {
                if (box.ActorId != hit.ActorId) continue;
                FixVector3 local = box.Shape.Rotation.Conjugate.Rotate(hit.Normal);
                for (int axis = 0; axis < 3; axis++)
                {
                    Fix64 component = PhysicsMath.Axis(local, axis);
                    if (PhysicsMath.Abs(component) <= PhysicsMath.Tolerance) continue;
                    FixVector3 face = box.Shape.Rotation.Rotate(PhysicsMath.Axis(axis) * (component > Fix64.Zero ? Fix64.One : -Fix64.One)).Normalized;
                    if (face.Y >= slopeCos && face.Y > normal.Y)
                    {
                        normal = face;
                        FixVector3 delta = center - box.Shape.Center;
                        height = box.Shape.Center.Y + (PhysicsMath.Axis(box.Shape.HalfExtents, axis)
                            - face.X * delta.X - face.Z * delta.Z) / face.Y;
                    }
                }
                return normal.Y >= slopeCos;
            }
            return false;
        }
    }
}
