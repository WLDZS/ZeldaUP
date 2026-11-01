using UnityEngine;

namespace Zelda.WalkTest
{
    // Select a gameplay action. Animation state selection remains in the Animator graph.
    // Original ordinary Walk and Run both belong to the player move action.
    public sealed class LinkPlayerScheduler
    {
        private readonly LinkWalkTuning tuning;
        public LinkPlayerScheduler(LinkWalkTuning tuning) { this.tuning = tuning; }

        public LinkActionRequest Select(LinkPlayerInputFrame input)
        {
            if (input.Move.sqrMagnitude == 0)
                return new LinkActionRequest(LinkPlayerAction.Wait, Vector2.zero, 0f);
            float magnitude = input.Move.magnitude;
            float speed;
            if (!input.Analog) speed = magnitude * (input.Run ? tuning.runSpeed : tuning.walkSpeed);
            else if (magnitude <= tuning.analogWalkLimit) speed = tuning.walkSpeed * magnitude / tuning.analogWalkLimit;
            else speed = Mathf.Lerp(tuning.walkSpeed, tuning.runSpeed, Mathf.InverseLerp(tuning.analogWalkLimit, 1f, magnitude));
            return new LinkActionRequest(LinkPlayerAction.Move, input.Move, speed);
        }
    }
}
