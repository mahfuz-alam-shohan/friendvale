using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>How one friend looks in the world. Set OnlinePlay.MakeLook to use another one.</summary>
    public abstract class FriendLook : MonoBehaviour
    {
        /// <summary>Called every frame. friend.Shown has the place, direction, seen speed and action.</summary>
        public virtual void Show(Friend friend)
        {
            if (gameObject.activeSelf != friend.Visible) gameObject.SetActive(friend.Visible);
            if (!friend.Visible) return;
            var shown = friend.Shown;
            transform.SetPositionAndRotation(
                new Vector3(shown.X, shown.Height, shown.Z),
                Quaternion.Euler(0f, shown.Direction * 360f, 0f));
        }
    }
}
