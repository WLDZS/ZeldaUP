using UnityEngine;

namespace Zelda.WalkTest
{
    public sealed class LinkWalkSession : MonoBehaviour
    {
        private int previousFrameRate;
        private int previousVSync;
        private bool previousBackground;
        private void OnEnable()
        {
            previousFrameRate = Application.targetFrameRate;
            previousVSync = QualitySettings.vSyncCount;
            previousBackground = Application.runInBackground;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
        }
        private void OnDisable()
        {
            Application.targetFrameRate = previousFrameRate;
            QualitySettings.vSyncCount = previousVSync;
            Application.runInBackground = previousBackground;
        }
    }
}
