using System.Collections;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Lets a scene (a story, a photo mode) have the camera for a while and hand it back. The world is drawn for the
    /// camera and not for the player, so it can be anywhere. Order: Prepare the place, Take, CutTo and move the camera
    /// freely, GiveBack. The time of day can be held on this phone meanwhile; the shared clock runs on.
    /// </summary>
    public sealed class SceneStage : MonoBehaviour
    {
        public static bool Active { get; private set; }

        WorldStart start;
        SkyMood sky;
        Camera cam;
        float fov;
        bool clock;
        Friendvale.World.TimeOfDay time;

        bool Find()
        {
            if (start == null) start = FindFirstObjectByType<WorldStart>();
            if (sky == null) sky = FindFirstObjectByType<SkyMood>();
            if (cam == null) cam = Camera.main;
            return start != null && sky != null && cam != null;
        }

        /// <summary>Loads the land and houses round a place while the game goes on, so a cut there shows everything at once.</summary>
        public IEnumerator Prepare(Vector3 place)
        {
            if (!Find()) yield break;
            start.streamer.AlsoKeep(place);
            yield return start.streamer.LoadAround(place);
        }

        public void Take()
        {
            if (Active || !Find()) return;
            Active = true;
            fov = cam.fieldOfView; clock = sky.followWorldClock; time = sky.time;
            start.player.HasCamera = false;
            start.streamer.target = cam.transform;
        }

        /// <summary>Jumps to a view; everything in it is chosen for the new place before the next picture is drawn.</summary>
        public void CutTo(Vector3 eye, Quaternion look, float fieldOfView)
        {
            cam.transform.SetPositionAndRotation(eye, look);
            cam.fieldOfView = fieldOfView;
            FindFirstObjectByType<TownFar>()?.LookAll(eye);
            FindFirstObjectByType<GrassField>()?.FillNow(eye);
        }

        public void HoldTime(Friendvale.World.TimeOfDay hold, bool instant)
        {
            sky.followWorldClock = false;
            sky.SetTime(hold, instant);
        }

        public void GiveBack()
        {
            if (!Active) return;
            Active = false;
            cam.fieldOfView = fov;
            sky.followWorldClock = clock;
            sky.SetTime(clock ? Friendvale.World.DayCycle.At(WorldTime.Now).Time : time, true);
            start.streamer.AlsoKeep(null);
            start.streamer.target = start.player.transform;
            start.player.HasCamera = true;
        }

        void OnDestroy() => GiveBack();
    }

    /// <summary>How much closer a zoomed camera brings things: detail reaches that much further.</summary>
    public static class ViewZoom
    {
        const float Usual = 0.5543f;   // tan of half the usual 58 degree view

        public static float Of(Camera cam) => cam == null ? 1f : Mathf.Clamp(Usual / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), 1f, 3f);
    }
}
