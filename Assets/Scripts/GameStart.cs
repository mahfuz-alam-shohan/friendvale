using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Settings that apply before the first scene loads.
    /// 30 frames a second is the target on 2 GB phones (see docs/speed-budget.md).
    /// </summary>
    public static class GameStart
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
