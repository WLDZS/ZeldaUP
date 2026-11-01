using UnityEngine;

namespace Zelda.WalkTest
{
    // Typed parameters produced from input and measured motion. No Animator dependency.
    public sealed class LinkAnimationBlackboard
    {
        private readonly LinkWalkTuning tuning;
        public float DirectionDifferenceDegrees { get; private set; }
        public float Speed { get; private set; }
        public float TurnTarget { get; private set; }
        public float PlaybackRate { get; private set; }
        public bool IsMoving { get; private set; }
        public LinkAnimationBlackboard(LinkWalkTuning tuning) { this.tuning = tuning; }

        public void CaptureInput(Vector3 direction, float magnitude, float facingYaw)
        {
            if (direction.sqrMagnitude <= 0.00001f || magnitude <= tuning.sourceTurnMinimumInput) return;
            float inputYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            // Verified native direction-difference rule; positive selects the ASB left-turn branch.
            float radians = -Mathf.DeltaAngle(facingYaw, inputYaw) * Mathf.Deg2Rad;
            DirectionDifferenceDegrees = Mathf.Abs(radians) < tuning.sourceTurnDeadZoneRadians
                ? 0f : radians * tuning.sourceRadiansToDegrees;
        }

        public void CaptureMotion(LinkMotionState motion)
        {
            Speed = motion.PlanarSpeed;
            IsMoving = motion.IsMoving;
            TurnTarget = motion.Grounded && motion.IsMoving
                ? Mathf.Clamp(DirectionDifferenceDegrees / tuning.turnAnimationFullAngle, -1f, 1f) : 0f;
            float gait = Mathf.InverseLerp(tuning.walkSpeed, tuning.runSpeed, Speed);
            float referenceSpeed = Mathf.Lerp(tuning.animationReferenceSpeed, tuning.runAnimationReferenceSpeed, gait);
            PlaybackRate = Mathf.Clamp(Speed / referenceSpeed, tuning.minimumPlaybackRate, tuning.maximumPlaybackRate);
        }

        public void Reset()
        {
            DirectionDifferenceDegrees = Speed = TurnTarget = 0f;
            IsMoving = false;
        }
    }
}
