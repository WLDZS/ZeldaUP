using UnityEngine;

namespace Zelda.WalkTest
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class LinkWalkMotor : MonoBehaviour
    {
        private LinkWalkTuning tuning;
        private CharacterController capsule;
        private Vector3 velocity;
        private float verticalVelocity;
        public LinkWalkTuning Tuning => tuning;
        public LinkMotionState State { get; private set; }
        public float PlanarSpeed => State.PlanarSpeed;
        public bool IsGrounded => capsule.isGrounded;
        public Vector3 Velocity => velocity;

        public void Init(LinkWalkTuning profile)
        {
            tuning = profile;
            capsule = GetComponent<CharacterController>();
            capsule.slopeLimit = tuning.slopeLimit;
            capsule.stepOffset = tuning.stepHeight;
        }

        public LinkMotionState Execute(LinkActionRequest request, Vector3 direction, float facingYaw, float deltaTime)
        {
            float targetSpeed = request.TargetSpeed;
            if (direction.sqrMagnitude > 0.00001f)
            {
                float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(Mathf.DeltaAngle(facingYaw, targetYaw)) > tuning.pivotAngle)
                    targetSpeed *= tuning.pivotSpeedMultiplier;
            }
            Vector3 targetVelocity = direction * targetSpeed;
            bool reversing = velocity.sqrMagnitude > 0.01f && Vector3.Dot(velocity, targetVelocity) < 0;
            float response = reversing ? tuning.reversalAcceleration
                : targetSpeed < velocity.magnitude ? tuning.braking : tuning.acceleration;
            velocity = Vector3.MoveTowards(velocity, targetVelocity, response * deltaTime);
            if (capsule.isGrounded && verticalVelocity < 0) verticalVelocity = -tuning.groundStickSpeed;
            else verticalVelocity = Mathf.Max(verticalVelocity - tuning.gravity * deltaTime, -tuning.terminalFallSpeed);
            Vector3 before = transform.position;
            capsule.Move((velocity + Vector3.up * verticalVelocity) * deltaTime);
            Vector3 displacement = Vector3.ProjectOnPlane(transform.position - before, Vector3.up);
            State = new LinkMotionState(displacement, displacement.magnitude / deltaTime, capsule.isGrounded);
            return State;
        }

        public void Teleport(Vector3 position)
        {
            capsule.enabled = false;
            transform.position = position;
            capsule.enabled = true;
            velocity = Vector3.zero;
            verticalVelocity = -tuning.groundStickSpeed;
            State = default;
        }
    }
}
