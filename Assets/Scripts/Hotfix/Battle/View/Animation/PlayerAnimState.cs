using UnityEngine;

/// <summary>每个角色独立的移动表现状态；计算 Animator 参数，不推进或修改游戏逻辑。</summary>
public sealed class PlayerAnimState
{
    public readonly struct Frame
    {
        public readonly bool IsMoving;
        public readonly float Speed;
        public readonly float PlaybackRate;
        public readonly float Turn;
        public readonly Quaternion FacingRotation;
        public readonly bool IsGrounded;
        public readonly float VerticalSpeed;
        public readonly bool HasMoveInput;
        public readonly Vector3 MoveDirection;
        public readonly Vector3 PlanarVelocity;

        public Frame(bool isMoving, float speed, float playbackRate, float turn, Quaternion facingRotation,
            bool isGrounded = true, float verticalSpeed = 0f, bool hasMoveInput = false, Vector3 moveDirection = default,
            Vector3 planarVelocity = default)
        {
            IsMoving = isMoving;
            Speed = speed;
            PlaybackRate = playbackRate;
            Turn = turn;
            FacingRotation = facingRotation;
            IsGrounded = isGrounded;
            VerticalSpeed = verticalSpeed;
            HasMoveInput = hasMoveInput;
            MoveDirection = moveDirection;
            PlanarVelocity = planarVelocity;
        }
    }

    private readonly CharacterAnimSet settings;
    private bool isMoving;
    private float turnVelocity;

    public PlayerAnimState(CharacterAnimSet settings)
    {
        this.settings = settings;
    }

    public Frame Evaluate(Vector3 planarVelocity, Vector3 confirmedMoveDirection, Quaternion facingRotation, float walkSpeed, float runSpeed,
        Quaternion currentRotation, float deltaTime, bool snapFacing, bool isGrounded = true, float verticalSpeed = 0f)
    {
        float speed = planarVelocity.magnitude;
        float threshold = isMoving ? settings.StopMovingSpeed : settings.StartMovingSpeed;
        isMoving = speed > threshold;

        // Controller 的 Speed 参数仍是 m/s；沿用原有走跑混合树的阈值。
        float gait = Mathf.InverseLerp(walkSpeed, runSpeed, speed);
        float referenceSpeed = Mathf.Lerp(settings.WalkReferenceSpeed, settings.RunReferenceSpeed, gait);
        float playbackRate = isMoving
            ? Mathf.Clamp(speed / referenceSpeed, settings.MinimumPlaybackRate, settings.MaximumPlaybackRate)
            : 1f;

        float turn = 0f;
        Quaternion rotation = currentRotation;
        if (snapFacing)
        {
            rotation = facingRotation;
            turnVelocity = 0f;
        }
        else
        {
            if (isMoving)
            {
                // 重心先响应确认的转向意图，模型朝向仍跟随实际速度。
                // 只比较速度与朝向会丢掉加速转弯阶段的夹角，导致倾斜过弱。
                // 松开输入后跟随剩余速度收回倾斜，不保留上一次转弯意图。
                float intentYaw = confirmedMoveDirection.sqrMagnitude > 0f
                    ? Mathf.Atan2(confirmedMoveDirection.x, confirmedMoveDirection.z) * Mathf.Rad2Deg
                    : facingRotation.eulerAngles.y;
                float difference = Mathf.DeltaAngle(currentRotation.eulerAngles.y, intentYaw);
                // 当前 Controller 以正值混入左转，负值混入右转。
                if (Mathf.Abs(difference) > settings.TurnDeadZone)
                    turn = Mathf.Clamp(-difference / settings.FullTurnAngle, -1f, 1f);
            }
            // 停下后仍完成向逻辑朝向的平滑，静止时也能恢复或修改朝向。
            if (deltaTime > 0f)
            {
                if (settings.FacingSmoothTime <= 0f) rotation = facingRotation;
                else
                {
                    float angle = Quaternion.Angle(currentRotation, facingRotation);
                    float remaining = Mathf.SmoothDamp(angle, 0f, ref turnVelocity,
                        settings.FacingSmoothTime, settings.MaximumTurnSpeed, deltaTime);
                    rotation = Quaternion.RotateTowards(currentRotation, facingRotation, Mathf.Max(0f, angle - remaining));
                }
            }
        }

        return new Frame(isMoving, speed, playbackRate, turn, rotation, isGrounded, verticalSpeed,
            confirmedMoveDirection.sqrMagnitude > 0f, confirmedMoveDirection, planarVelocity);
    }
}
