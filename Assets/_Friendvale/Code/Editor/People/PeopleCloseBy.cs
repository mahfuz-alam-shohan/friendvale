using System.Collections.Generic;
using Friendvale.People;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// People close by, with sun shadows: faces that greet whoever comes near, dark hair in light and shade, ways to stand, and the walking view
    /// beside a house while it turns away from the wall. PeoplePictures takes them after its own.
    /// </summary>
    static class PeopleCloseBy
    {
        static Camera cam;

        internal static void Take(Camera main, SkyMood mood, TreeField trees, GrassField grass, TownFar town, Vector3 middle)
        {
            cam = main;
            var people = new List<Person>();
            float near = cam.nearClipPlane;
            SunPictures.Begin(cam, trees, grass, town);
            try
            {
                float floor = PeoplePictures.Ground(middle);
                Vector3 On(float x, float y, float z) => middle + new Vector3(x, floor + y, z);
                Person One(string g, string head, string top, string legs)
                {
                    var p = new GameObject("Person near") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
                    p.Main = true;
                    p.Wear(new Look(g, head, top, legs));
                    people.Add(p);
                    return p;
                }
                void Stand(Person p, float x, float turn, float seconds, Vector3? greet)
                {
                    var at = middle + new Vector3(x, 0f, 0f);
                    at.y = PeoplePictures.Ground(at);
                    cam.transform.position = On(0f, 1.6f, -2.6f);
                    for (int f = (int)(seconds * 30f); f >= 0; f--) p.Move(at, turn, true, 0f, false, f < 40 ? greet : null);
                }
                void Shot(string name, Vector3 eye, Vector3 at, float fov, TimeOfDay time)
                {
                    cam.nearClipPlane = 0.15f;
                    cam.fieldOfView = fov;
                    cam.transform.position = eye;
                    cam.transform.LookAt(at);
                    mood.SetTime(time, instant: true);
                    SunPictures.Take(name);
                }

                var women = new[] { One("f", "f02", "pink_blazer", "worn_jeans"), One("f", "f03", "leather_jacket", "dark_jeans"), One("f", "f04", "zip_hoodie", "black_cargos") };
                var eye = On(0f, 1.58f, -1.75f);
                for (int i = 0; i < 3; i++) Stand(women[i], (i - 1) * 0.62f, 180f, 5f + i, eye);
                Shot("people-women-noon", eye, On(0f, 1.5f, 0f), 42f, TimeOfDay.Noon);
                Shot("people-women-evening", eye, On(0f, 1.5f, 0f), 42f, TimeOfDay.Evening);
                Shot("people-women-hair", On(1.5f, 1.65f, 1.35f), On(0f, 1.47f, 0f), 42f, TimeOfDay.Noon);
                Shot("people-women-hair-other-side", On(-1.5f, 1.65f, -0.4f), On(0f, 1.47f, 0.1f), 42f, TimeOfDay.Noon);
                foreach (var p in women) p.gameObject.SetActive(false);

                var men = new[] { One("m", "m01", "denim_jacket", "light_jeans"), One("m", "m02", "cream_sweater", "brown_trousers"), One("m", "m04", "track_jacket", "blue_jeans") };
                eye = On(0f, 1.68f, -1.85f);
                for (int i = 0; i < 3; i++) Stand(men[i], (i - 1) * 0.68f, 180f, 5f + i, eye);
                Shot("people-men-noon", eye, On(0f, 1.6f, 0f), 42f, TimeOfDay.Noon);
                Shot("people-men-hair", On(1.5f, 1.75f, 1.35f), On(0f, 1.58f, 0f), 42f, TimeOfDay.Noon);

                // How they stand when nobody asks anything of them: each has been there for another while.
                foreach (var p in women) p.gameObject.SetActive(true);
                var all = new[] { men[0], women[0], men[1], women[1], men[2], women[2] };
                for (int i = 0; i < all.Length; i++) Stand(all[i], (i - 2.5f) * 0.85f, 165f + i * 6f, 19f + i * 8f, null);
                Shot("people-stand-noon", On(0f, 1.5f, -4.6f), On(0f, 0.95f, 0f), 50f, TimeOfDay.Noon);
                for (int i = 0; i < all.Length; i++) Stand(all[i], (i - 2.5f) * 0.85f, 165f + i * 6f, 14f + i * 3f, null);
                Shot("people-stand-later", On(0f, 1.5f, -4.6f), On(0f, 0.95f, 0f), 50f, TimeOfDay.Noon);
                foreach (var p in all) p.gameObject.SetActive(false);

                mood.SetTime(TimeOfDay.Noon, instant: true);
                var walker = One("f", "f03", "leather_jacket", "dark_jeans");
                Wall(walker);
                Debug.Log("[Friendvale] Pictures of people close by taken.");
            }
            catch (System.Exception e) { Debug.LogError("[Friendvale] No pictures of people close by: " + e); }
            finally
            {
                SunPictures.End();
                cam.nearClipPlane = near;
                foreach (var p in people) if (p != null) Object.DestroyImmediate(p.gameObject);
                PeoplePictures.FindGround(middle, 9f);
            }
        }

        // ---------------------------------------------------------------- the walking view beside a house

        static readonly List<Vector3> solid = new List<Vector3>();

        /// <summary>Somebody walks along the side of a house and turns away from it fast; the view is placed by the game's own rule (Follow), frame by frame.</summary>
        static void Wall(Person me)
        {
            PlotData home = null;
            foreach (var p in MapLayout.Current.town.plots) if (p.building == "gambrel" && (home == null || Mathf.Abs(p.x - 916f) < Mathf.Abs(home.x - 916f))) home = p;
            if (home == null) { Debug.LogError("[Friendvale] No house to walk beside."); return; }
            var along = Quaternion.Euler(0f, home.yaw, 0f) * Vector3.forward;
            var right = Quaternion.Euler(0f, home.yaw, 0f) * Vector3.right;
            var middle = new Vector3(home.x, 0f, home.z) + along * (home.setback + 6f);
            PeoplePictures.FindGround(middle, 16f);
            float ground = PeoplePictures.Ground(middle - right * 9f);
            FindSolid(middle, 16f, ground + 0.7f);
            var from = middle - right * 12f + Vector3.up * (ground + 1.6f);
            float wall = Ray(from, right, 12f);
            Debug.Log($"[Friendvale] Beside a house: {solid.Count / 3} triangles, its wall {12f - wall:0.0} m from the middle.");
            if (wall > 11.5f || wall < 2f) { Debug.LogError("[Friendvale] No wall found to walk beside."); return; }
            var spot = from + right * (wall - 1.0f);
            spot.y = PeoplePictures.Ground(spot);

            const float wish = 6.5f, up = 0.6f, dt = 1f / 30f;
            float first = home.yaw + 8f;    // looking along the wall, away from the street
            var follow = new Follow(wish);
            Vector3 focus = spot + Vector3.up * 1.6f, way = Vector3.zero;
            float far = 0f, turned = 0f, before = 0f;
            int next = 0;
            var shown = new[] { 0f, 30f, 60f, 95f };
            var log = new System.Text.StringBuilder();
            cam.fieldOfView = 58f;
            for (int f = -45; f < 60 && next < shown.Length; f++)
            {
                before = turned;
                if (f > 0) turned = Mathf.Min(95f, turned + 180f * dt);
                float yaw = first - turned;
                // The same sums as PlayerController.LateUpdate.
                var arm = -(Quaternion.Euler(12f, yaw, 0f) * Vector3.forward) * wish + Vector3.up * up;
                far = arm.magnitude;
                way = arm / far;
                float straight = Open(focus, way, far);
                float beside = follow.Beside(d => Open(focus, Quaternion.Euler(0f, d, 0f) * way, far), far, straight, (before - turned) / dt, 0f, dt);
                float reach = follow.Back(straight, straight, beside, dt);
                cam.transform.SetPositionAndRotation(focus + way * reach, Quaternion.LookRotation(-way));
                cam.nearClipPlane = reach < far - 0.05f ? 0.15f : 0.3f;
                me.Move(spot, yaw, true, 0f, false);
                if (f < 0) continue;
                log.Append($" {turned:0}:{reach:0.00}");
                if (turned + 0.01f < shown[next]) continue;
                SunPictures.Take($"view-beside-house-{next + 1}");
                next++;
            }
            Debug.Log("[Friendvale] The view beside a house, degrees turned and metres away:" + log);
        }

        /// <summary>How far the camera could go this way: the solid shapes can't be asked while the world is built, so what one sees is asked, at the view's middle and rim.</summary>
        static float Open(Vector3 focus, Vector3 way, float want)
        {
            const float eye = 0.28f;
            var side = Vector3.Cross(Vector3.up, way).normalized * eye;
            var up = Vector3.Cross(way, side).normalized * eye;
            float open = Mathf.Min(want, Ray(focus, way, want + eye) - eye);
            foreach (var o in new[] { side, -side, up, -up }) open = Mathf.Min(open, Ray(focus + o, way, want));
            return Mathf.Max(0.6f, open);
        }

        static float Ray(Vector3 from, Vector3 way, float most)
        {
            for (int i = 0; i < solid.Count; i += 3)
            {
                Vector3 a = solid[i], e1 = solid[i + 1] - a, e2 = solid[i + 2] - a, h = Vector3.Cross(way, e2);
                float det = Vector3.Dot(e1, h);
                if (Mathf.Abs(det) < 1e-9f) continue;
                var s = from - a;
                float u = Vector3.Dot(s, h) / det;
                if (u < 0f || u > 1f) continue;
                var q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(way, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float t = Vector3.Dot(e2, q) / det;
                if (t > 0.01f && t < most) most = t;
            }
            return most;
        }

        /// <summary>Everything drawn round here that reaches higher than `low`.</summary>
        static void FindSolid(Vector3 middle, float reach, float low)
        {
            solid.Clear();
            foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var r = f.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || r.forceRenderingOff || f.sharedMesh == null || f.GetComponentInParent<Person>() != null) continue;
                var b = r.bounds;
                if (b.max.y < low || Mathf.Abs(b.center.x - middle.x) > b.extents.x + reach || Mathf.Abs(b.center.z - middle.z) > b.extents.z + reach) continue;
                var m = f.transform.localToWorldMatrix;
                var v = f.sharedMesh.vertices;
                var t = f.sharedMesh.triangles;
                for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 p = v[t[i]], q = v[t[i + 1]], s = v[t[i + 2]];
                    if (Mathf.Max(p.y, Mathf.Max(q.y, s.y)) < low) continue;
                    if (Mathf.Min(p.x, Mathf.Min(q.x, s.x)) > middle.x + reach || Mathf.Max(p.x, Mathf.Max(q.x, s.x)) < middle.x - reach) continue;
                    if (Mathf.Min(p.z, Mathf.Min(q.z, s.z)) > middle.z + reach || Mathf.Max(p.z, Mathf.Max(q.z, s.z)) < middle.z - reach) continue;
                    solid.Add(p); solid.Add(q); solid.Add(s);
                }
            }
        }
    }
}
