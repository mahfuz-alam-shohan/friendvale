using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Friendvale.People;
using Friendvale.Sound;
using Friendvale.Townsfolk;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// A short film of the running game: first the player walks up to two people talking and bumps into one, seen as in play; then two others fall
    /// out. Who stands where, the player's steps and the quarrel are set, the rest people do by themselves. Pictures "film/0000.jpg" and "film/sound.txt" with all that the game's own sound code asks for; tools/sound/film.py mixes
    /// that, since the build server has no loudspeaker. Started by the test StreetFilmTest when FRIENDVALE_FILM is "street", or "talks" for the
    /// other film: a talk of two in English, then one in Bangla, each seen from beside whoever speaks; "film/shots.txt" says where each begins. "walk" is
    /// the third: the player goes down Park Row past people who talk, telephone and mutter, stares at one and runs into another, seen with the game's own
    /// camera; once in each language. "fight" is the fourth, out on the square: the player runs into somebody hot-headed until he comes at them, and
    /// they fight until he dies; who stands near does what they like. "both" is that and then "crowd", to save a run. "after" is a short one of the same: English only, straight into the fight, with
    /// time to see whoever helps, whoever lies there, and the player's own face.
    /// </summary>
    public static class StreetFilm
    {
        const int Rate = 30, Wide = 1280, High = 720;
        const float Walks = 10.5f, Quarrels = 3.5f, Lasts = 31f;

        /// <summary>late: runs what it is given at the very end of every frame, when everything has moved and is ready to be drawn.</summary>
        public static IEnumerator Run(GameObject player, Action<Action> late)
        {
            var c = CultureInfo.InvariantCulture;
            string folder = Path.Combine(ProjectSetup.OutputDir, "film");
            Directory.CreateDirectory(folder);
            var crowd = Crowd.Current;
            var walks = player.GetComponent<PlayerController>();
            var cam = walks.cameraTransform.GetComponent<Camera>();
            var mood = Object.FindFirstObjectByType<SkyMood>();
            var sun = RenderSettings.sun;
            sun.shadows = LightShadows.None;        // the build server can't draw them; SunPictures works them out
            QualitySettings.SetQualityLevel(1, true);
            var square = MapLayout.Current.town.square;
            var middle = new Vector3(square.x, 0f, square.z - square.depth * 0.5f + 13f);
            middle.y = MapLayout.HeightAt(middle.x, middle.z);
            Vector3 On(float x, float y, float z) => middle + new Vector3(x, y, z);

            var feet = player.GetComponent<CharacterController>();
            void Stand(float x, float z)
            {
                feet.enabled = false;
                player.transform.SetPositionAndRotation(On(x, 0.15f, z), Quaternion.identity);
                feet.enabled = true;
                walks.Face(0f);
            }
            float fov = cam.fieldOfView;
            // Close to the two it is about, about as near as the game's own camera; follows them softly, and looks down to whoever lies there.
            Vector3 eyes = default, aim = default, back = new Vector3(0.25f, 0f, -1f).normalized;
            void Eye(Citizen a, Citizen b, float dt)
            {
                a.BodyPlace(out var p); b.BodyPlace(out var q);
                var hurt = a.Out ? p : q;
                bool low = a.Out || b.Out;
                // Whoever leaves is let go.
                var mid = (p - q).magnitude > 3f ? hurt : (p + q) * 0.5f;
                var line = p - q;
                line.y = 0f;
                if (!low && line.magnitude > 0.5f && line.magnitude < 3f)
                {
                    // From the side of the two, so that a fist is seen to land.
                    var side = new Vector3(line.z, 0f, -line.x).normalized;
                    if (Vector3.Dot(side, back) < 0f) side = -side;
                    back = Vector3.Slerp(back, side, dt < 0f ? 1f : 1f - Mathf.Exp(-0.8f * dt));
                }
                var at = mid + back * (low ? 3.1f : 2.55f) + Vector3.up * (low ? 1.75f : 1.6f);
                var on = mid + Vector3.up * (low ? 0.55f : 1.2f);
                float soft = dt < 0f ? 1f : 1f - Mathf.Exp(-2.4f * dt);
                eyes = Vector3.Lerp(eyes, at, soft);
                aim = Vector3.Lerp(aim, on, soft);
                cam.fieldOfView = 46f;
                cam.nearClipPlane = 0.15f;
                cam.transform.position = eyes;
                cam.transform.LookAt(aim);
            }
            Stand(-2f, -9.4f);
            walks.HasCamera = true;
            walks.Led = true;
            walks.LedMove = Vector2.zero;
            crowd.Clear();
            yield return null;
            Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
            for (int i = 0; i < 90; i++) yield return null;
            Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);

            var all = new List<Citizen>();
            Citizen One(float x, float z, string sex, float turn)
            {
                var p = On(x, 0f, z);
                var one = crowd.Put(p, crowd.Map.Nearest(p), crowd.Unlike(sex), turn);
                if (one == null) Debug.LogError($"[Friendvale] No room for the film at {x}, {z}.");
                else all.Add(one);
                return one;
            }
            IEnumerator Dress()
            {
                for (float t = 0f; t < 60f && all.Exists(p => !p.Body.Dressed); t += Time.unscaledDeltaTime) yield return null;
            }
            crowd.Begin(21);
            string kind = Environment.GetEnvironmentVariable("FRIENDVALE_FILM");
            bool talks = kind == "talks", after = kind == "after" || kind == "both", fight = kind == "fight" || after, walk = kind == "walk" || fight;
            Citizen a = null, b = null, d = null, e = null, f = null, g = null;
            if (!talks && !walk && kind != "crowd" && kind != "face")
            {
            d = One(-1.95f, -3.2f, "m", 90f); e = One(-0.55f, -3.2f, "f", 270f); g = One(-3.3f, -4.6f, "f", 160f); f = One(2.6f, 1.5f, "m", 200f); a = One(0.9f, 4f, "f", 90f); b = One(2.3f, 4f, "m", 270f);
            if (all.Count < 6) yield break;
            d.Chats(e);
            a.Chats(b);
            }
            for (var w = Dress(); w.MoveNext();) yield return null;

            var log = new StringBuilder();
            var stage = new GameObject("Sound of the film").AddComponent<SoundStage>();
            stage.enabled = false;      // stepped here, by the film's own time
            int picture = -1;
            bool rolls = false, over = false, dry = false;
            Action looks = null;        // puts the camera somewhere of the film's own, after the game has placed it
            string Name(AudioClip clip)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                int at = path.IndexOf("Resources/", StringComparison.Ordinal);
                return at < 0 ? clip.name : Path.ChangeExtension(path.Substring(at + 10), null);
            }
            SoundStage.Started = (s, clip, loud) => { if (!dry) log.AppendFormat(c, "start;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", Mathf.Max(0, picture), Array.IndexOf(stage.GetComponents<AudioSource>(), s), Name(clip), loud * s.volume, s.panStereo, s.pitch); };
            Time.captureFramerate = Rate;
            SunPictures.Begin(cam, Object.FindFirstObjectByType<TreeField>(), Object.FindFirstObjectByType<GrassField>(), Object.FindFirstObjectByType<TownFar>());
            bool followed = mood.followWorldClock;
            mood.followWorldClock = false;      // drawing takes an hour, and it got dark meanwhile
            mood.SetTime(TimeOfDay.Noon, true);
            var did = new HashSet<string>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string wrong = null;
            bool quarrelled = false;
            // One shot: "each" is told the time in it, just before every picture.
            IEnumerator Shot(float lasts, Action<float> each)
            {
                rolls = true;
                over = false;
                for (int n = 0; n < lasts * Rate && wrong == null && !over; n++)
                {
                    if (!dry) picture++;
                    each(n / (float)Rate);
                    foreach (var p in all) if (p != null) did.Add($"{all.IndexOf(p)}{p.Does}");
                    yield return null;
                }
                rolls = false;
            }
            try
            {
                late(() =>
                {
                    if (!rolls || wrong != null) return;
                    try
                    {
                        looks?.Invoke();
                        stage.Step(1f / Rate, false);
                        if (dry) return;
                        var voices = stage.GetComponents<AudioSource>();
                        for (int v = 0; v < voices.Length; v++)
                            if (voices[v].volume > 0f && voices[v].clip != null)
                                log.AppendFormat(c, "voice;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, v, Name(voices[v].clip), voices[v].volume, voices[v].panStereo, voices[v].pitch);
                        var tex = SunPictures.Draw(Wide, High, cam.transform.position, true);
                        File.WriteAllBytes(Path.Combine(folder, $"{picture:0000}.jpg"), tex.EncodeToJPG(92));
                        Object.DestroyImmediate(tex);
                        cam.enabled = false;     // until the next frame begins (StartOfFrame)
                    }
                    catch (Exception x) { wrong = x.ToString(); }
                });
                if (kind == "face")
                {
                    // No story, only a look: a splat from every side on the player's face, near and as far as the game's camera, each for half a second.
                    for (int i = 0; i < 60; i++) yield return null;
                    var mine = PlayerBody.Current.Person;
                    int n = 0;
                    foreach (float from in new[] { 0f, 35f, -35f, 65f, -65f, 95f, -95f })
                        foreach (float high in new[] { 0.03f, 0.1f })
                        {
                            Mayo.Clear();
                            mine.BonePlace(Bone.Head, out var head, out var turned);
                            var side = turned * (Quaternion.Euler(0f, from, 0f) * Vector3.forward);
                            bool stuck = Mayo.Smear(mine, head + Vector3.up * high + side * 0.1f, -side, 0.1f, (byte)(n % 3));
                            Debug.Log($"[Friendvale] Face {n++}: {from:0} degrees, {high * 100f:0} cm up, {(stuck ? "stuck" : "missed")}, {Mayo.Told}");
                            float off = 0.55f;
                            looks = () =>
                            {
                                mine.BonePlace(Bone.Head, out var at, out _);
                                at += Vector3.up * 0.06f;
                                cam.transform.position = at + Quaternion.Euler(0f, 22f, 0f) * side * off + Vector3.up * 0.06f;
                                cam.transform.LookAt(at);
                                cam.fieldOfView = off < 1f ? 32f : 12f;
                                cam.nearClipPlane = 0.1f;
                            };
                            for (var s = Shot(0.8f, t => off = t < 0.4f ? 0.55f : 1.6f); s.MoveNext();) yield return null;
                        }
                    looks = null;
                    File.WriteAllText(Path.Combine(folder, "shots.txt"), "en;0\n");
                    yield break;
                }
                if (walk)
                {
                    var shots = new StringBuilder();
                    int spoken = Language.Now;
                    Speech.OnlyNew = true;
                    // Played through once without pictures, which takes a minute: a film where somebody misses their cue isn't worth the hour.
                    foreach (var (language, rehearsal) in new[] { (Language.English, true), (Language.Bangla, true), (Language.English, false), (Language.Bangla, false) })
                    {
                        if (after && language != Language.English) continue;
                        dry = rehearsal;
                        int missed = 0;
                        Language.Now = language;
                        crowd.Clear();
                        crowd.Afresh();
                        Mayo.Clear();
                        crowd.Begin(33);        // the same people both times
                        all.Clear();
                        walks.LedMove = Vector2.zero;
                        walks.cameraDistance = 3.6f;
                        // The pavement before the shops: 952.8 to 954.8, and the paving up to the shop windows at 949.5.
                        // The fight is out on the square, in the sun, with nothing in the way: its places count from the middle there.
                        Vector3 In(float x, float z) { if (fight) { x += middle.x; z += middle.z; } return new Vector3(x, MapLayout.HeightAt(x, z), z); }
                        feet.enabled = false;
                        player.transform.SetPositionAndRotation((fight ? In(0f, -5.5f) : In(954.4f, 983.5f)) + Vector3.up * 0.3f, Quaternion.identity);
                        feet.enabled = true;
                        walks.Face(0f);
                        for (int i = 0; i < 150; i++) yield return null;       // the houses near here load
                        Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
                        Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);
                        Citizen Who(string voice, float x, float z, float turn)
                        {
                            // A bench or a tree may stand there: then a little further along.
                            Citizen one = null;
                            for (int i = 0; i < 13 && one == null; i++)
                            {
                                var p = In(x, z + (i + 1) / 2 * 0.4f * (i % 2 == 0 ? -1f : 1f));
                                one = crowd.Put(p, crowd.Map.Nearest(p), crowd.Unlike(voice.Substring(0, 1)), turn);
                                if (one != null && i > 0) Debug.Log($"[Friendvale] Film: no room for {voice} at {x}, {z}; stands at {p.z:0.0}.");
                            }
                            if (one == null) { Debug.LogError($"[Friendvale] No room for the film at {x}, {z}."); return null; }
                            all.Add(one);
                            one.SpeaksAs(voice);
                            one.Stays(600f);
                            one.Hot = one.Brave = one.Kind = 0.5f;
                            return one;
                        }
                        Citizen tired = null, phones = null, stared = null, bumped, far1, far2;
                        if (fight)
                        {
                            bumped = Who("m3", 0.1f, 0f, 20f);
                            a = Who("m1", -2.3f, 6f, 90f); b = Who("f1", -0.9f, 6f, 270f);
                            stared = Who("m4", 2.9f, 3.2f, 230f); tired = Who("f2", 2.6f, 8.5f, 200f);
                            far1 = Who("m2", 0.9f, 17f, 180f); far2 = Who("f3", -1.2f, 21f, 180f);
                            if (all.Count == 7)
                            {
                                bumped.Hot = bumped.Brave = 0.95f; bumped.Health = 0.72f;
                                // One who comes to help, one who only looks on, one who runs, and one who can't look away.
                                b.Kind = 0.9f; b.Brave = 0.55f; a.Kind = 0.3f; a.Brave = 0.6f; tired.Brave = 0.2f; stared.Kind = 0.4f; stared.Brave = 0.55f; far1.Kind = far2.Kind = 0.3f;
                            }
                        }
                        else
                        {
                            a = Who("m1", 951.9f, 997f, 90f); b = Who("f1", 953.3f, 997f, 270f);
                            tired = Who("f2", 953.4f, 1012f, 180f);
                            phones = Who("m2", 952.2f, 1010.5f, 140f);
                            stared = Who("m4", 952f, 1018f, 140f);
                            bumped = Who("m3", 954.1f, 1024f, 25f);
                            far1 = Who("m1", 966.2f, 1016f, 180f); far2 = Who("f3", 966.2f, 1036f, 180f);
                        }
                        if (all.Count < (fight ? 7 : 8)) { Debug.LogError($"[Friendvale] Only {all.Count} of {(fight ? 7 : 8)} people found room."); break; }
                        for (var w = Dress(); w.MoveNext();) yield return null;
                        float yaw = 0f, since = 0f, quiet = 0f, called = 0f;
                        int part = 0;
                        var heard = new HashSet<string>();
                        if (!dry) shots.AppendFormat(c, "{0};{1}\n", Language.Code, picture + 1);
                        File.WriteAllText(Path.Combine(folder, "shots.txt"), shots.ToString());
                        void Goes(Vector3 to, float push)
                        {
                            var way = to - player.transform.position;
                            float turn = (Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - yaw) * Mathf.Deg2Rad;
                            walks.LedMove = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * push;
                        }
                        void Then(float t) { part++; since = t; quiet = 0f; Debug.Log($"[Friendvale] {(dry ? "Rehearsal" : "Film")}, {Language.Code}: part {part} at {t:0.0} s, z {player.transform.position.z:0.0}, {picture} pictures in {watch.Elapsed.TotalSeconds:0} s."); File.WriteAllText(Path.Combine(folder, "sound.txt"), log.ToString()); }
                        if (fight)
                        {
                            var fists = player.GetComponent<Fists>();
                            var mine = PlayerBody.Current.Person;
                            if (after) { part = 4; bumped.Fights(fists, 0.8f); }
                            float next = 0f, near = 3.6f, turned = 0f;
                            int blows = 0;
                            bool fell = false;
                            // From the side and close: first over the player's shoulder at the one who swears, then both, then whoever lies there.
                            float cut = 0f, low = 0f, beside = 0.9f, shown = 0f;
                            var side = Vector3.right;
                            if (Vector3.Dot(side, sun.transform.forward) > 0f) side = -side;
                            Vector3 held = In(0f, 0f);
                            looks = () =>
                            {
                                if (part == 0) { cam.fieldOfView = fov; return; }
                                if (part == 8)
                                {
                                    // Their own face, from the side the mayonnaise is on, and the sunny one when it is clean.
                                    mine.BonePlace(Bone.Head, out var head, out var turned);
                                    var ahead = turned * Vector3.forward;
                                    ahead = new Vector3(ahead.x, 0f, ahead.z).normalized;
                                    var aside = Vector3.Cross(Vector3.up, ahead);
                                    if (Vector3.Dot(aside, sun.transform.forward) > 0f) aside = -aside;
                                    if (Mayo.OnFace(mine, out var splat))
                                    {
                                        var there = turned * splat;
                                        there.y = 0f;
                                        if (there.sqrMagnitude > 0.01f) { ahead = (ahead * 0.6f + there.normalized).normalized; aside = Vector3.Cross(Vector3.up, ahead); }
                                    }
                                    var to = head + Vector3.up * 0.06f;
                                    var from = to + ahead * 0.85f + aside * (0.42f - 0.1f * (Time.time - shown));
                                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                                    cam.fieldOfView = 34f;
                                    cam.nearClipPlane = 0.1f;
                                    return;
                                }
                                var me = player.transform.position;
                                bumped.BodyPlace(out var who);
                                var line = me - who;
                                line.y = 0f;
                                bool lies = bumped.Out;
                                var wants = side;
                                if (lies && bumped.DeadFor > 1.5f) { bumped.Lying(out var head, out var foot); var along = head - foot; wants = new Vector3(along.z, 0f, -along.x).normalized; }
                                else if (!lies && line.magnitude is > 0.5f and < 3f) wants = new Vector3(line.z, 0f, -line.x).normalized;
                                if (Vector3.Dot(wants, side) < 0f) wants = -wants;
                                if (wants.sqrMagnitude > 0.5f) side = Vector3.Slerp(side, wants, 1f - Mathf.Exp(-0.9f / Rate)).normalized;
                                cut = Mathf.MoveTowards(cut, 1f, 1f / Rate);
                                low = Mathf.Lerp(low, lies ? 1f : 0f, 1f - Mathf.Exp(-1.8f / Rate));
                                beside = Mathf.Lerp(beside, part < 5 ? 0.9f : 0f, 1f - Mathf.Exp(-1.5f / Rate));
                                held = Vector3.Lerp(held, lies ? who + line * 0.18f : (me + who) * 0.5f, 1f - Mathf.Exp(-3.5f / Rate));
                                held.y = middle.y;
                                var at = held + side * Mathf.Lerp(part < 5 ? 2.15f : 2.6f, 3f, low) + line.normalized * beside + Vector3.up * Mathf.Lerp(1.55f, 1.9f, low);
                                var on = held + Vector3.up * Mathf.Lerp(1.25f, 0.5f, low);
                                float share = Mathf.SmoothStep(0f, 1f, cut);
                                cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, at, share), Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(on - at), share));
                                cam.fieldOfView = Mathf.Lerp(fov, 45f, share);
                                cam.nearClipPlane = 0.15f;
                            };
                            for (var s = Shot(60f, t =>
                            {
                                if (watch.Elapsed.TotalMinutes > 46) { over = true; return; }
                                var at = player.transform.position;
                                bumped.BodyPlace(out var who);
                                var see = who - at;
                                see.y = 0f;
                                float far = see.magnitude, past = t - since;
                                // From behind until they stand face to face, then round to the side, where a fist is seen to land.
                                bool faces = part > 0 && far < 3.2f;
                                float want = far < 0.3f ? yaw : Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg + (part >= 6 ? 30f : part >= 5 ? 62f : faces ? 40f : 0f);
                                near = Mathf.MoveTowards(near, part >= 6 ? 3.3f : faces ? 2.6f : 3.6f, 1.2f / Rate);
                                walks.cameraDistance = near;
                                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.LerpAngle(yaw, want, 1f - Mathf.Exp(-2.6f / Rate)), 80f / Rate);
                                walks.Face(yaw);
                                quiet = bumped.Talk.Now ? 0f : quiet + 1f / Rate;
                                // Their health never runs out here: whoever plays would step back.
                                if (Friendvale.People.PlayerHealth.Current != null && Friendvale.People.PlayerHealth.Current.Health.Value < 0.45f) Friendvale.People.PlayerHealth.Current.Health.Set(0.45f);
                                if (t == 0f) { a.Chats(b); far1.Heads(In(0.9f, 9f), 1.3f); far2.Heads(In(-1.2f, 32f), 1.2f); }
                                if (part == 0 || part == 2)
                                {
                                    Goes(bumped.Place, 0.55f);
                                    if (bumped.Talk.Now || past > 8f) { if (!bumped.Talk.Now) { missed++; Debug.Log($"[Friendvale] Nobody bumped: {bumped.Does}, {far:0.0} m."); } Then(t); }
                                }
                                else if (part == 1 || part == 3)
                                {
                                    walks.LedMove = Vector2.zero;
                                    if (quiet > (part == 1 ? 0.5f : 0.7f)) Then(t);
                                }
                                else if (part == 4)
                                {
                                    Goes(bumped.Place, 0.55f);
                                    if (bumped.Does != Citizen.Doing.Fight && past > 6f) { Debug.Log($"[Friendvale] He doesn't come at them by himself: {bumped.Does}."); bumped.Fights(fists, 0.8f); }
                                    if (bumped.Does == Citizen.Doing.Fight) { Then(t); next = t + (after ? 3.5f : 2.2f); }
                                }
                                else if (part == 5)
                                {
                                    walks.LedMove = Vector2.zero;
                                    if (bumped.Does == Citizen.Doing.Dead) { Then(t); return; }
                                    if (bumped.Out)
                                    {
                                        if (!fell) { fell = true; Debug.Log($"[Friendvale] Down at {t:0.0} s, health {bumped.Health:0.00}."); }
                                        bumped.Health = Mathf.Max(bumped.Health, 0.36f);      // up for one more round
                                        next = t + (after ? 3.5f : 1.6f);
                                        if (far < 1.7f) { Goes(at - see, 0.4f); turned = t + 0.5f; } else if (t < turned) Goes(who, 0.25f);
                                    }
                                    else if (bumped.Does == Citizen.Doing.Down || bumped.Does == Citizen.Doing.Stand) { }
                                    else if (far > 1.9f) Goes(bumped.Place, 0.4f);
                                    else if (t >= next) { fists.Hit(); blows++; next = t + (blows % 3 == 0 ? 1.9f : 0.62f); }
                                    if (past > 58f) { missed++; Debug.Log($"[Friendvale] Still up after {blows} blows: {bumped.Does}, health {bumped.Health:0.00}."); over = true; }
                                }
                                else
                                {
                                    // Back from the body, then a look at it.
                                    if (past < 1.2f) walks.LedMove = Vector2.zero;
                                    else if (part == 6 && far < 2.1f && past < 3f) Goes(at - see, 0.36f);
                                    else if (part == 6) Then(t);
                                    else if (past < 0.5f) Goes(who, 0.25f);
                                    else walks.LedMove = Vector2.zero;
                                    if (part == 7 && past > 8.5f) { if (after) { Then(t); shown = Time.time; } else over = true; }
                                    else if (part == 8 && past > 5f) over = true;
                                }
                            }); s.MoveNext();) yield return null;
                            looks = null;
                            cam.fieldOfView = fov;
                            Debug.Log($"[Friendvale] {(dry ? "Rehearsal" : "Film")}, {Language.Code}: {blows} blows, {fists.Landed} landed; {bumped.Does}, {a.Does}, {b.Does}, {stared.Does}, {tired.Does}.");
                            did.Add("|");
                            if (dry && missed > 0) { wrong = $"{missed} cues missed in the rehearsal, {Language.Code}"; break; }
                            continue;
                        }
                        for (var s = Shot(60f, t =>
                        {
                            if (watch.Elapsed.TotalMinutes > 46) { over = true; return; }      // hands over what there is
                            var at = player.transform.position;
                            // The thumb turns the view to whoever it is about, as long as they are ahead.
                            Citizen about = part == 0 ? b : part == 1 ? tired : part == 2 ? phones : part == 3 ? stared : bumped;
                            var see = about.Place - at;
                            float want = see.z < 0.4f ? 0f : Mathf.Clamp(Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg, -62f, 35f) * Mathf.InverseLerp(11f, 4f, see.magnitude);
                            // Face to face, the view goes round a little and closer: the player's back would hide who is angry.
                            bool faces = part >= 3 && see.magnitude < 2.4f;
                            if (faces) want = Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg + 38f;
                            walks.cameraDistance = Mathf.MoveTowards(walks.cameraDistance, faces ? 2.5f : 3.6f, 1.2f / Rate);
                            yaw = Mathf.MoveTowards(yaw, Mathf.Lerp(yaw, want, 1f - Mathf.Exp(-3f / Rate)), 75f / Rate);
                            walks.Face(yaw);
                            if (part == 3 && stared.Talk.Words != null) heard.Add(stared.Talk.Words);
                            bool said = all.Exists(p => p.Talk.Now);
                            quiet = said ? 0f : quiet + 1f / Rate;
                            float past = t - since;
                            if (part == 0)
                            {
                                if (t == 0f) { a.Chats(b); far1.Heads(In(966.2f, 990f), 1.3f); far2.Heads(In(966.2f, 1000f), 1.2f); }
                                Goes(In(954.4f, at.z + 5f), t < 0.3f ? 0f : 0.36f);
                                if (t > 4f && (a.Does != Citizen.Doing.Chat && quiet > 0.1f || quiet > 2.5f && t > 9f || t > 17f)) { Then(t); tired.Heads(In(953.4f, 985f), 1.15f); }
                            }
                            else if (part == 1)
                            {
                                Goes(In(954.4f, at.z + 5f), 0.42f);
                                if (past > 0.8f && past < 0.8f + 1.5f / Rate) tired.Mutters();
                                if (past > 2f && quiet > 0.2f || past > 7f) { Then(t); called = t; crowd.Afresh(); phones.Calls(); }
                            }
                            else if (part == 2)
                            {
                                Goes(In(954.4f, at.z + 5f), at.z > 1014.5f ? 0f : 0.36f);
                                if (past > 3f && phones.Talk.Now) since = t - 3f;
                                if (past > 3f && quiet > 1.6f || t - called > 15f) Then(t);
                            }
                            else if (part == 3)
                            {
                                var to = stared.Place;
                                bool near = (to - at).magnitude < 1.9f;
                                Goes(to, near ? 0f : 0.42f);
                                // Two lines, and then he has had enough: until he has gone.
                                bool gone = heard.Count > 1 && !stared.Talk.Now && stared.Does == Citizen.Doing.Walk && (stared.Place - at).magnitude > 3.6f;
                                if (gone || past > 20f) { if (!gone) { missed++; Debug.Log($"[Friendvale] Still there after {heard.Count} lines: {stared.Does}."); } Then(t); }
                            }
                            else if (part == 4 || part == 6)
                            {
                                Goes(bumped.Place, 0.55f);
                                if (bumped.Talk.Now || past > 7f) { if (!bumped.Talk.Now) { missed++; Debug.Log($"[Friendvale] Nobody bumped: {bumped.Does} at {bumped.Place}, the player at {at}."); } Then(t); }
                            }
                            else
                            {
                                walks.LedMove = Vector2.zero;
                                if (quiet > (part == 5 ? 0.5f : 1.2f)) { if (part == 5) Then(t); else over = true; }
                            }
                        }); s.MoveNext();) yield return null;
                        did.Add("|");
                        if (dry && missed > 0) { wrong = $"{missed} cues missed in the rehearsal, {Language.Code}"; break; }
                    }
                    dry = false;
                    Language.Now = spoken;
                    File.WriteAllText(Path.Combine(folder, "shots.txt"), shots.ToString());
                    if (kind != "both") yield break;
                }
                if (kind == "crowd" || kind == "both")
                {
                    // Down the shopping street as anybody plays it: whoever is about came by themselves.
                    Language.Now = Language.English;
                    File.AppendAllText(Path.Combine(folder, "shots.txt"), string.Format(c, "{0};{1}\n", kind == "both" ? "crowd" : "en", picture + 1));
                    Speech.OnlyNew = true;
                    crowd.Clear();
                    crowd.Afresh();
                    Mayo.Clear();
                    feet.enabled = false;
                    player.transform.SetPositionAndRotation(new Vector3(953.6f, MapLayout.HeightAt(953.6f, 983.5f) + 0.3f, 983.5f), Quaternion.identity);
                    feet.enabled = true;
                    walks.cameraDistance = 3.6f;
                    walks.Face(0f);
                    for (int i = 0; i < 150; i++) yield return null;
                    Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
                    Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);
                    crowd.Begin(33);
                    crowd.Fills = true;
                    for (int i = 0; i < 240; i++) yield return null;        // eight seconds on: they are dressed and on their way
                    float facing = 0f;
                    for (var s = Shot(34f, t =>
                    {
                        // Straight on, a look over the road, on again; then he stops and turns round.
                        float want = t > 9f && t < 15f ? 42f : t > 27f ? 170f : 0f;
                        facing = Mathf.MoveTowards(facing, Mathf.Lerp(facing, want, 1f - Mathf.Exp(-2.5f / Rate)), 60f / Rate);
                        walks.Face(facing);
                        float turn = -facing * Mathf.Deg2Rad;
                        walks.LedMove = t > 26f ? Vector2.zero : new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * 0.45f;
                        if (picture % 150 == 0) Debug.Log($"[Friendvale] Film: {crowd.All.Count} people at {t:0} s, {crowd.All.FindAll(p => p.Does == Citizen.Doing.Walk).Count} walk, {crowd.All.FindAll(p => (p.Place - player.transform.position).magnitude < 25f).Count} within 25 m, {crowd.All.FindAll(p => p.Unseen == 0f && (p.Place - player.transform.position).magnitude < 35f).Count} in the picture, {crowd.Took * 1000.0:0.00} ms.");
                    }); s.MoveNext();) yield return null;
                    yield break;
                }
                if (talks)
                {
                    walks.HasCamera = false;
                    var shots = new StringBuilder();
                    int spoken = Language.Now;
                    foreach (int language in new[] { Language.English, Language.Bangla })
                    {
                        Language.Now = language;
                        crowd.Clear();
                        crowd.Afresh();
                        Mayo.Clear();
                        all.Clear();
                        yield return null;
                        // A way that is free for the one who will leave, with room for the camera beside it.
                        Vector3 way = Vector3.left, side = Vector3.back;
                        bool Free(Vector3 from, Vector3 to) => !Physics.SphereCast(from + Vector3.up * 1f, 0.35f, (to - from).normalized, out _, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore)
                            && Mathf.Abs(MapLayout.HeightAt(to.x, to.z) - middle.y) < 0.1f;
                        bool found = false;
                        for (int i = 0; i < 24 && !found; i++)
                        {
                            way = Quaternion.Euler(0f, -90f + 30f * (i % 12), 0f) * Vector3.forward;
                            side = Quaternion.Euler(0f, i < 12 ? 90f : -90f, 0f) * way;
                            // The sun stands behind the camera, more or less, so that faces are bright.
                            found = Vector3.Dot(side, sun.transform.forward) < -0.1f && Free(middle, middle + way * 6f) && Free(middle, middle - way * 2f) && Free(middle + way * 1.9f, middle + way * 1.9f + side * 5f) && Free(middle, middle + side * 3f);
                        }
                        Debug.Log($"[Friendvale] Film, {Language.Code}: way {way}, side {side}, found {found}.");
                        Vector3 Local(Vector3 v) => v - middle;
                        var pa = Local(middle + way * 1f); var pb = Local(middle - way * 1f);
                        a = One(pa.x, pa.z, "m", Quaternion.LookRotation(-way).eulerAngles.y); b = One(pb.x, pb.z, "f", Quaternion.LookRotation(way).eulerAngles.y);
                        pa = Local(middle - side * 6.5f - way * 1.2f); pb = Local(middle - side * 6.5f - way * 2.8f);
                        d = One(pa.x, pa.z, "f", 0f); e = One(pb.x, pb.z, "m", 0f);
                        if (a == null || b == null) break;
                        a.Kind = b.Kind = 0.5f;
                        for (var w = Dress(); w.MoveNext();) yield return null;
                        feet.enabled = false;
                        player.transform.position = middle + side * 11f + Vector3.up * 0.15f;
                        feet.enabled = true;
                        // Cuts, all from the same side of the two: everybody, over the one's shoulder, over the other's, the way out, the fall.
                        void See(int from)
                        {
                            Vector3 at, on;
                            float open = 40f;
                            if (from == 0) { at = middle + side * 3.3f + way * 0.5f + Vector3.up * 1.5f; on = middle + way * 0.5f + Vector3.up * 1.12f; open = 46f; }
                            else if (from == 1) { at = middle + side * 1.15f - way * 1.35f + Vector3.up * 1.62f; on = middle + way * 0.5f + Vector3.up * 1.45f; }
                            else if (from == 2) { at = middle + side * 1.15f + way * 1.35f + Vector3.up * 1.62f; on = middle - way * 0.5f + Vector3.up * 1.42f; }
                            else if (from == 3) { at = middle + side * 4.3f + way * 1.9f + Vector3.up * 1.5f; on = middle + way * 1.9f + Vector3.up * 0.95f; open = 44f; }
                            else { at = middle + side * 1.9f + way * 4.3f + Vector3.up * 1.35f; on = middle + way * 1.6f + Vector3.up * 0.85f; open = 48f; }
                            cam.fieldOfView = open;
                            cam.nearClipPlane = 0.15f;
                            cam.transform.position = at;
                            cam.transform.LookAt(on);
                        }
                        See(0);
                        Object.FindFirstObjectByType<GrassField>().FillNow(cam.transform.position);
                        Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);
                        for (int i = 0; i < 20; i++) yield return null;
                        a.Chats(b);
                        int from = 0, turns = 0;
                        string words = null;
                        float fell = -1f, quiet = 0f;
                        bool last = false;
                        shots.AppendFormat(c, "{0};{1}\n", Language.Code, picture + 1);
                        for (var s = Shot(60f, t =>
                        {
                            if (turns == 1 && d != null && e != null && d.Does == Citizen.Doing.Walk && e.Does == Citizen.Doing.Walk) d.Chats(e);
                            var tells = a.Talk.Words != null ? a : b.Talk.Words != null ? b : null;
                            if (tells != null && tells.Talk.Words != words)
                            {
                                words = tells.Talk.Words;
                                turns++;
                                if (fell >= 0f && tells == b) { last = true; from = 4; }
                                else if (fell < 0f && a.Does == Citizen.Doing.Chat && turns > 1 && tells.Talk.Line.Seconds > 1.3f) from = tells == a ? 1 : 2;
                            }
                            if (a.Does == Citizen.Doing.Leave) from = 3;
                            if (a.Does == Citizen.Doing.Down && fell < 0f) fell = t;
                            See(from);
                            quiet = tells != null || turns == 0 ? 0f : quiet + 1f / Rate;
                            over = last && quiet > 1.4f || quiet > 8f;
                        }); s.MoveNext();) yield return null;
                        did.Add("|");
                        Debug.Log($"[Friendvale] Film, {Language.Code}: {turns} lines, fell at {fell:0.0} s.");
                    }
                    Language.Now = spoken;
                    File.WriteAllText(Path.Combine(folder, "shots.txt"), shots.ToString());
                    yield break;
                }

                // Walks up, bumps into the one with their back in the way, waits for what they say, bumps again, goes round.
                float met = -1f;
                for (var s = Shot(Walks, t =>
                {
                    if (met < 0f && Vector3.Distance(player.transform.position, d.Place) < 0.8f) met = t;
                    float after = met < 0f ? -1f : t - met;
                    walks.LedMove = t < 0.4f ? Vector2.zero : after < 0.1f ? new Vector2(0f, 0.55f) : after < 2.6f ? Vector2.zero : after < 3.1f ? new Vector2(0f, 0.55f)
                        : after < 4.4f ? Vector2.zero : after < 5.2f ? new Vector2(-0.55f, 0.1f) : new Vector2(0f, 0.6f);
                }); s.MoveNext();) yield return null;
                did.Add("|");

                walks.LedMove = Vector2.zero;
                walks.HasCamera = false;
                Stand(1.2f, -7.5f);
                crowd.Clear();
                all.Clear();
                yield return null;
                a = One(-0.75f, 0.1f, "m", 90f); b = One(0.75f, 0.1f, "m", 270f); d = One(-2.3f, 3.2f, "f", 120f); e = One(-1.1f, 3.8f, "m", 250f); f = One(3.4f, 4.5f, "f", 200f); g = One(3.6f, 2.2f, "f", 270f);
                if (all.Count < 6) yield break;
                a.Hot = b.Hot = 0.95f; a.Brave = 0.95f; b.Brave = 0.9f; b.Health = 0.48f; d.Kind = 0.9f; d.Brave = 0.58f; e.Brave = 0.15f; f.Kind = 0.8f; f.Brave = 0.55f; g.Brave = 0.45f;
                a.Chats(b);
                d.Chats(e);
                for (var w = Dress(); w.MoveNext();) yield return null;
                Eye(a, b, -1f);
                Object.FindFirstObjectByType<TownFar>().LookAll(cam.transform.position);
                for (var s = Shot(Lasts, t =>
                {
                    Eye(a, b, 1f / Rate);
                    if (!quarrelled && t > Quarrels && a.Does == Citizen.Doing.Chat && b.Does == Citizen.Doing.Chat) { quarrelled = true; a.Quarrel(b); }
                }); s.MoveNext();) yield return null;
            }
            finally
            {
                late(null);
                mood.followWorldClock = followed;
                Time.captureFramerate = 0;
                SoundStage.Started = null;
                SunPictures.End();
                File.WriteAllText(Path.Combine(folder, "sound.txt"), log.ToString());
                Object.Destroy(stage.gameObject);
                Speech.OnlyNew = false;
                crowd.Fills = false;
                walks.Led = false;
                walks.HasCamera = true;
                cam.fieldOfView = fov;
                if (wrong != null) Debug.LogError("[Friendvale] The film stopped: " + wrong);
            }
            Debug.Log($"[Friendvale] Film: {picture + 1} pictures in {watch.Elapsed.TotalSeconds:0} s, words {crowd.Words}, blows {crowd.Blows}, deaths {crowd.Deaths}, slips {crowd.Slips}; {string.Join(" ", did)}.");
        }
    }
}
