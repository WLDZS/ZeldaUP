using UnityEngine;

namespace Zelda.WalkTest
{
    public sealed class LinkPlayerAnimation : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private Animator animator;
        private LinkWalkTuning tuning;
        private float turnVelocity;
        private static readonly int MovingId = Animator.StringToHash("IsMoving");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlaybackId = Animator.StringToHash("PlaybackRate");
        private static readonly int TurnId = Animator.StringToHash("Turn");
        public Transform Visual => visual;
        public Animator Animator => animator;
        public float FacingYaw => visual.eulerAngles.y;
        public float TurnBlend => animator.GetFloat(TurnId);

        public void Configure(Transform model, Animator modelAnimator) { visual = model; animator = modelAnimator; }
        public void Init(LinkWalkTuning profile)
        {
            tuning = profile;
            animator.applyRootMotion = false;
        }

        public void UpdateFacing(Vector3 desiredDirection, LinkMotionState motion, float deltaTime)
        {
            if (desiredDirection.sqrMagnitude <= 0.00001f) return;
            // Keep the bank visible while actual movement is changing direction.
            Vector3 direction = motion.IsMoving ? motion.PlanarDisplacement : desiredDirection;
            float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float yaw = Mathf.SmoothDampAngle(FacingYaw, targetYaw, ref turnVelocity, tuning.turnSmoothTime, tuning.maxTurnSpeed, deltaTime);
            visual.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void Apply(LinkAnimationBlackboard parameters, float deltaTime)
        {
            if (tuning.turnAnimationDampingSeconds > 0)
                animator.SetFloat(TurnId, parameters.TurnTarget, tuning.turnAnimationDampingSeconds, deltaTime);
            else animator.SetFloat(TurnId, parameters.TurnTarget);
            animator.SetFloat(SpeedId, parameters.Speed);
            animator.SetFloat(PlaybackId, parameters.PlaybackRate);
            animator.SetBool(MovingId, parameters.IsMoving);
        }

        public void ResetState()
        {
            turnVelocity = 0f;
            animator.SetBool(MovingId, false);
            animator.SetFloat(SpeedId, 0f);
            animator.SetFloat(TurnId, 0f);
        }
    }
}
