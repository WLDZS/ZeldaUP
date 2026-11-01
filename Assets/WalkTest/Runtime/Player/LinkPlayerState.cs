using UnityEngine;

namespace Zelda.WalkTest
{
    public interface ILinkPlayerInput
    {
        LinkPlayerInputFrame Read();
    }

    public readonly struct LinkPlayerInputFrame
    {
        public readonly Vector2 Move;
        public readonly bool Analog;
        public readonly bool Run;
        public readonly bool RespawnPressed;

        public LinkPlayerInputFrame(Vector2 move, bool analog = false, bool run = false, bool respawnPressed = false)
        {
            Move = Vector2.ClampMagnitude(move, 1f);
            Analog = analog;
            Run = run;
            RespawnPressed = respawnPressed;
        }
    }

    public enum LinkPlayerAction { Wait, Move }

    public readonly struct LinkActionRequest
    {
        public readonly LinkPlayerAction Action;
        public readonly Vector2 Move;
        public readonly float TargetSpeed;

        public LinkActionRequest(LinkPlayerAction action, Vector2 move, float targetSpeed)
        {
            Action = action;
            Move = move;
            TargetSpeed = targetSpeed;
        }
    }

    public readonly struct LinkMotionState
    {
        public const float MovingSpeedThreshold = 0.035f;
        public readonly Vector3 PlanarDisplacement;
        public readonly float PlanarSpeed;
        public readonly bool Grounded;
        public bool IsMoving => PlanarSpeed > MovingSpeedThreshold;

        public LinkMotionState(Vector3 planarDisplacement, float planarSpeed, bool grounded)
        {
            PlanarDisplacement = planarDisplacement;
            PlanarSpeed = planarSpeed;
            Grounded = grounded;
        }
    }
}
