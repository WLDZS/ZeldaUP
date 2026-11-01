using TMPro;
using UnityEngine;

namespace Zelda.WalkTest
{
    public sealed class LinkWalkHud : MonoBehaviour
    {
        public LinkWalkMotor player;
        public TMP_Text telemetry;
        private float nextRefresh;
        private float smoothedDelta = 1f / 60f;
        private void Update()
        {
            smoothedDelta = Mathf.Lerp(smoothedDelta, Time.unscaledDeltaTime, 0.06f);
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            telemetry.text = $"{player.PlanarSpeed:0.00} m/s   |   {1f / Mathf.Max(smoothedDelta, 0.0001f):0} FPS\n"
                + (player.IsGrounded ? "GROUNDED" : "IN AIR") + "  /  UNCAPPED";
        }
    }
}
