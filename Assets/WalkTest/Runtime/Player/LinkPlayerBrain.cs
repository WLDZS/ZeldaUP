using UnityEngine;
using UnityEngine.InputSystem;

namespace Zelda.WalkTest
{
    // Unity input adapter for the responsibilities seen in CalcStick / CalcKey.
    public sealed class LinkPlayerBrain : ILinkPlayerInput
    {
        private readonly LinkWalkTuning tuning;
        public LinkPlayerBrain(LinkWalkTuning tuning) { this.tuning = tuning; }

        public LinkPlayerInputFrame Read()
        {
            Vector2 move = ReadKeyboard(Keyboard.current);
            bool analog = false;
            if (Gamepad.current != null)
            {
                Vector2 stick = LinkStickFilter.Apply(Gamepad.current.leftStick.ReadUnprocessedValue(), tuning.stickDeadZone, tuning.analogResponsePower);
                if (stick.sqrMagnitude > move.sqrMagnitude) { move = stick; analog = true; }
            }
            var keyboard = Keyboard.current;
            bool run = !analog && keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            return new LinkPlayerInputFrame(move, analog, run, keyboard != null && keyboard.rKey.wasPressedThisFrame);
        }

        private static Vector2 ReadKeyboard(Keyboard keyboard)
        {
            if (keyboard == null) return Vector2.zero;
            Vector2 move = Vector2.zero;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1;
            return Vector2.ClampMagnitude(move, 1f);
        }
    }
}
