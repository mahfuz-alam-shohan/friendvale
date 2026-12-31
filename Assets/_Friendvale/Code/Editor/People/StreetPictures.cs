using System.Collections.Generic;
using Friendvale.People;
using Friendvale.World;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The townspeople's scenes, with sun shadows: talk, a fist fight, somebody floored, somebody who stays down; mayonnaise where another game shows blood.
    /// Everybody plays the game's own moves and is hit by the game's own Mayo; only the timing is set here. PeoplePictures takes them last.
    /// </summary>
    static class StreetPictures
    {
        internal static void Take(Camera cam, SkyMood mood, TreeField trees, GrassField grass, TownFar town, Vector3 middle)
        {
            var people = new List<Person>();
            float near = cam.nearClipPlane;
            float floor = PeoplePictures.Ground(middle);
            // The town's own solid shapes can't be asked while it is being built, so drops land on this.
            var land = new GameObject("Land for drops") { hideFlags = HideFlags.HideAndDontSave };
            var box = land.AddComponent<BoxCollider>();
            box.size = new Vector3(18f, 0.2f, 18f);
            land.transform.position = middle + Vector3.up * (floor - 0.1f);
            Physics.SyncTransforms();
            SunPictures.Begin(cam, trees, grass, town);
            try
            {
                Vector3 On(float x, float y, float z) => middle + new Vector3(x, floor + y, z);
                Person One(string g, string head, string top, string legs)
                {
                    var p = new GameObject("Townsperson") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
                    p.Main = true;
                    p.Wear(new Look(g, head, top, legs));
                    people.Add(p);
                    return p;
                }
                // Stands for a moment, then plays the move up to `until` seconds; the last pose holds.
                void Do(Person p, float x, float z, float turn, string move, float until, float mood = 0f, float jaw = 0f, Vector3? look = null)
                {
                    var at = On(x, 0f, z);
                    at.y = PeoplePictures.Ground(at);
                    cam.transform.position = On(0f, 1.6f, -3f);
                    if (p.Mover.Story != null) p.Mover.StopStory();
                    for (int f = 0; f < 30; f++) p.Move(at, turn, true, 0f, false, look);
                    if (!p.Mover.Motions.Has(move)) { Debug.LogError($"[Friendvale] No move called {move}."); return; }
                    p.Mover.Play(new StoryMove { Motion = p.Mover.Motions[move], Place = new Vec(at.x, at.y, at.z), Turn = turn * Mathf.Deg2Rad, Looks = look != null, FadeIn = 0.15f, Hold = true });
                    for (float t = 0f; t < until; t += 1f / 30f)
                    {
                        p.Mover.Mood = mood;
                        p.Mover.JawOpen = jaw;
                        p.Move(at, turn, true, 0f, false, look);
                    }
                }
                float Lands(Person p, string move) => p.Mover.Motions[move].Land / p.Mover.Motions[move].Fps;
                void Shot(string name, Vector3 eye, Vector3 at, float fov, TimeOfDay time = TimeOfDay.Noon)
                {
                    cam.nearClipPlane = 0.15f;
                    cam.fieldOfView = fov;
                    cam.transform.position = eye;
                    cam.transform.LookAt(at);
                    Mayo.Forward(0f, cam);
                    mood.SetTime(time, instant: true);
                    SunPictures.Take(name);
                    Debug.Log($"[Friendvale] {name}: {Mayo.Drops} drops, {Mayo.Splats} splats, {Mayo.Stains} stains.");
                }

                Mayo.Clear();
                var amy = One("f", "f03", "leather_jacket", "dark_jeans");
                var ben = One("m", "m02", "blue_shirt", "brown_trousers");
                var cat = One("f", "f01", "green_tee", "sky_jeans");
                var dan = One("m", "m01", "denim_jacket", "light_jeans");

                // Three talk; one walks by on the phone.
                Do(amy, -0.75f, 0f, 75f, "talk_excited", 2.2f, 0.7f, 0.55f, On(0.55f, 1.6f, 0.1f));
                Do(ben, 0.55f, 0.1f, 262f, "listen", 1.6f, 1f, 0.15f, On(-0.75f, 1.55f, 0f));
                Do(cat, -0.05f, 0.95f, 185f, "listen", 2.4f, 0.4f, 0f, On(-0.75f, 1.55f, 0f));
                Do(dan, 2.1f, 1.6f, 200f, "phone", 4f, 0f, 0.3f);
                Shot("street-talk", On(-0.5f, 1.55f, -3.1f), On(0.3f, 1.15f, 0.3f), 50f);

                // A right hand lands. The other two don't like it.
                Do(ben, 0.35f, 0f, 270f, "guard", 1f, -0.8f, 0.3f);
                Do(dan, -0.5f, 0f, 90f, "punch_right", Lands(dan, "punch_right"), -1f, 0.2f, On(0.45f, 1.6f, 0f));
                Do(cat, 1.7f, 1.7f, 215f, "scared", 1.5f, -0.6f, 0.7f, On(0f, 1.4f, 0f));
                Do(amy, -1.6f, 1.9f, 145f, "talk_rage", 1.2f, -0.9f, 0.7f, On(0f, 1.4f, 0f));
                ben.BonePlace(Bone.Head, out var head, out _);
                dan.BonePlace(Bone.HandR, out var fist, out _);
                Debug.Log($"[Friendvale] The fist ends {(fist - head).magnitude:0.00} m from the head's bone, {head.x - fist.x:0.00} m of it ahead.");
                head += Vector3.up * 0.06f;
                ben.Mover.Jolt(new Vec(1f, 0f, 0f), 0.9f, 0.5f);
                Mayo.Hit(head, new Vector3(1f, 0.1f, 0.7f), 0.42f, ben);
                for (int f = 0; f < 4; f++) ben.Move(ben.transform.position, 270f, true, 0f, false);
                Mayo.Forward(0.1f, cam);
                Shot("street-fight", On(-0.35f, 1.5f, -3f), On(0.1f, 1.2f, 0f), 50f);
                Shot("street-fight-close", On(0.15f, 1.6f, -1.25f), On(0.5f, 1.5f, 0f), 44f);

                // Floored: on the back, with splats around.
                Do(dan, -1.1f, 0.2f, 95f, "guard", 0.8f, -1f, 0.1f, On(0.8f, 0.3f, 0f));
                Do(ben, 0.2f, 0f, 270f, "fall_back", 6f, -0.5f, 0.4f);
                ben.BonePlace(Bone.Chest, out var chest, out _);
                Mayo.Hit(chest + Vector3.up * 0.3f, Vector3.down, 0.4f, ben);
                Mayo.Hit(chest + Vector3.up * 0.15f, Vector3.up, 0.5f);
                Mayo.Forward(1.4f, cam);
                Shot("street-floored", On(0.2f, 1.6f, -3f), On(0.4f, 0.65f, 0.1f), 52f);

                // Stays down: a pool, and somebody who knew them.
                ben.Mover.EyesClosed = 1f;
                Do(ben, 0.2f, 0f, 270f, "crumple", 8f);
                ben.Mover.EyesClosed = 1f;
                ben.Move(ben.transform.position, 270f, true, 0f, false);
                ben.BonePlace(Bone.Chest, out chest, out _);
                Mayo.Pool(new Vector3(chest.x, On(0f, 0f, 0f).y, chest.z), 0.62f);
                Mayo.Forward(6f, cam);
                Do(amy, -0.5f, 0.9f, 130f, "weep", 2f, -1f, 0.3f);
                Do(cat, 1.5f, 1.3f, 215f, "talk_worried", 2f, -0.8f, 0.4f, On(0.3f, 0.3f, 0f));
                dan.gameObject.SetActive(false);
                Shot("street-stays-down", On(0.3f, 1.7f, -3.2f), On(0.3f, 0.65f, 0.2f), 52f);
                Shot("street-stays-down-evening", On(0.3f, 1.7f, -3.2f), On(0.3f, 0.65f, 0.2f), 52f, TimeOfDay.Evening);
                Debug.Log("[Friendvale] Pictures of the street taken.");
            }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No pictures of the street: " + e); }
            finally
            {
                SunPictures.End();
                Mayo.Clear();
                cam.nearClipPlane = near;
                Object.DestroyImmediate(land);
                foreach (var p in people) if (p != null) Object.DestroyImmediate(p.gameObject);
                mood.SetTime(TimeOfDay.Noon, instant: true);
            }
        }
    }
}
