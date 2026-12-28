using UnityEngine;

namespace Friendvale.Online
{
    /// <summary>
    /// A stand-in until there are characters: the same shape as the player, copied from the player in the scene.
    /// It has no collider and no scripts, so a friend costs one draw.
    /// </summary>
    public sealed class SimpleFriendLook : FriendLook
    {
        public static FriendLook Make(Friend friend)
        {
            var look = new GameObject("Friend " + friend.Number).AddComponent<SimpleFriendLook>();
            DontDestroyOnLoad(look.gameObject);
            look.gameObject.SetActive(false);

            var player = FindFirstObjectByType<PlayerController>();
            if (player == null) return look;
            foreach (var part in player.GetComponentsInChildren<MeshRenderer>())
            {
                var copy = new GameObject(part.name);
                copy.transform.SetParent(look.transform, false);
                copy.transform.localPosition = player.transform.InverseTransformPoint(part.transform.position);
                copy.transform.localRotation = Quaternion.Inverse(player.transform.rotation) * part.transform.rotation;
                copy.transform.localScale = part.transform.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = part.sharedMaterials;
                renderer.shadowCastingMode = part.shadowCastingMode;
            }
            return look;
        }
    }
}
