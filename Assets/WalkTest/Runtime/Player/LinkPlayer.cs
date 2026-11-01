using System;
using UnityEngine;

namespace Zelda.WalkTest
{
    [RequireComponent(typeof(LinkWalkMotor), typeof(LinkPlayerAnimation))]
    public sealed class LinkPlayer : MonoBehaviour
    {
        [SerializeField] private LinkWalkTuning tuning;
        [SerializeField] private LinkWalkMotor motor;
        [SerializeField] private LinkPlayerAnimation animationDriver;
        [SerializeField] private Transform cameraBasis;
        [Tooltip("Optional component implementing ILinkPlayerInput; empty uses keyboard and gamepad.")]
        [SerializeField] private MonoBehaviour inputSource;
        private LinkPlayerBrain defaultInput;
        private ILinkPlayerInput input;
        private LinkPlayerScheduler scheduler;
        private Vector3 spawn;
        public event Action Respawned;
        public LinkWalkTuning Tuning => tuning;
        public LinkWalkMotor Motor => motor;
        public LinkPlayerAnimation Animation => animationDriver;
        public LinkAnimationBlackboard Blackboard { get; private set; }
        public LinkPlayerAction CurrentAction { get; private set; }
        public Transform CameraBasis => cameraBasis;

        public void Configure(LinkWalkTuning profile, LinkWalkMotor movement, LinkPlayerAnimation presentation, Transform viewBasis)
        {
            tuning = profile;
            motor = movement;
            animationDriver = presentation;
            cameraBasis = viewBasis;
        }

        private void Awake()
        {
            spawn = transform.position;
            defaultInput = new LinkPlayerBrain(tuning);
            input = inputSource == null ? defaultInput : (ILinkPlayerInput)inputSource;
            scheduler = new LinkPlayerScheduler(tuning);
            Blackboard = new LinkAnimationBlackboard(tuning);
            motor.Init(tuning);
            animationDriver.Init(tuning);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var frame = input.Read();
            var action = scheduler.Select(frame);
            CurrentAction = action.Action;
            Vector3 direction = WorldDirection(action.Move);
            Blackboard.CaptureInput(direction, frame.Move.magnitude, animationDriver.FacingYaw);
            var motion = motor.Execute(action, direction, animationDriver.FacingYaw, dt);
            animationDriver.UpdateFacing(direction, motion, dt);
            Blackboard.CaptureMotion(motion);
            animationDriver.Apply(Blackboard, dt);
            if (transform.position.y < -6f || frame.RespawnPressed) Respawn();
        }

        private Vector3 WorldDirection(Vector2 move)
        {
            Vector3 forward = Vector3.ProjectOnPlane(cameraBasis.forward, Vector3.up).normalized;
            Vector3 direction = Vector3.Cross(Vector3.up, forward) * move.x + forward * move.y;
            if (direction.sqrMagnitude > 0.00001f) direction.Normalize();
            return direction;
        }

        public void SetInputSource(ILinkPlayerInput source) { input = source ?? defaultInput; }

        public void Teleport(Vector3 position)
        {
            motor.Teleport(position);
            Blackboard.Reset();
            animationDriver.ResetState();
            CurrentAction = LinkPlayerAction.Wait;
        }

        public void Respawn()
        {
            Teleport(spawn);
            animationDriver.Visual.rotation = Quaternion.identity;
            Respawned?.Invoke();
        }
    }
}
