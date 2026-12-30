using UnityEngine;

namespace Friendvale.Sound
{
    /// <summary>
    /// Whether the phone rings or somebody talks on it, also in a call app over the game. Asks Android once a second; that needs
    /// no permission, and nobody's call is looked at.
    /// </summary>
    sealed class PhoneCall
    {
        public bool Now { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        readonly AndroidJavaObject audio;
        readonly System.IntPtr mode;
        readonly jvalue[] nothing = new jvalue[0];
        float wait;

        public PhoneCall()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                audio = activity.Call<AndroidJavaObject>("getSystemService", "audio");
                mode = AndroidJNIHelper.GetMethodID(audio.GetRawClass(), "getMode", "()I");
            }
            catch (AndroidJavaException) { audio = null; }
        }

        public void Step(float dt)
        {
            wait -= dt;
            if (audio == null || wait > 0f) return;
            wait = 1f;
            Now = AndroidJNI.CallIntMethod(audio.GetRawObject(), mode, nothing) != 0;     // 0 is a phone at rest
        }
#else
        public void Step(float dt) { }
#endif
    }
}
