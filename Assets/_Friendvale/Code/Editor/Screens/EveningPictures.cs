using System;
using System.IO;
using Friendvale.Cars;
using Friendvale.People;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// The evening drive behind the start screen and the menu, for pictures: the same car, people, way and camera as in the game
    /// (EveningDrive), at any moment of it. Its first moment, with the sun's shadows, is the start screen's picture.
    /// </summary>
    public sealed class EveningPictures : IDisposable
    {
        const string StartFile = ScreensBuilder.Folder + "start.jpg";

        readonly Camera cam;
        readonly EveningDrive way = new EveningDrive(MapLayout.Current);
        readonly Car car;
        readonly CarScene ride;
        readonly Person driver, friend;
        float metres, speed, seconds;

        public EveningPictures(Camera cam)
        {
            this.cam = cam;
            car = new GameObject("Car in the menu") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Car>();
            car.Main = true;
            car.Show(EveningDrive.Kind, EveningDrive.Kind.Colour(0));
            car.LampsOn = true;
            ride = way.Drive(car);
            driver = Somebody(new Look("m", "m03", "red_henley", "indigo_jeans"));
            friend = Somebody(new Look("f", "f04", "green_tee", "sky_jeans"));
            UnityEngine.Object.FindFirstObjectByType<SkyMood>()?.SetTime(TimeOfDay.Evening, true);
            Physics.SyncTransforms();
            metres = way.From;
            ride.Set(metres);
        }

        static Person Somebody(Look look)
        {
            var p = new GameObject("Somebody in the menu") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
            p.Main = true;
            p.Wear(look);
            return p;
        }

        static readonly int WindId = Shader.PropertyToID("_FvWindClock");

        /// <summary>For every film: the wind goes by the film's own time. A picture takes longer to draw than it lasts, and leaves would jump from one to the next.</summary>
        internal static void Wind(float time) => Shader.SetGlobalVector(WindId, new Vector4(time, 1f, 0f, 0f));

        /// <summary>Drives on to so many seconds after the start picture and puts the camera there, for a screen of this shape.</summary>
        public void At(float time, int w, int h)
        {
            const float dt = 1f / 60f;
            while (seconds < time - 0.5f * dt)
            {
                float before = speed;
                seconds += dt;
                way.Go(ref metres, ref speed, seconds, dt);
                ride.Set(metres, dt, (speed - before) / dt);
            }
            way.Camera(car, metres, Show.Near(seconds), 0f, seconds, w, h, out var eye, out var look, out float lens);
            cam.transform.SetPositionAndRotation(eye, look);
            cam.fieldOfView = lens;
            car.Hold(driver, 0);
            car.Hold(friend, 1);
            car.Braking |= speed < 0.05f;
            car.Refresh();
            Wind(seconds);
        }

        public bool Hidden { set { driver.Hidden = friend.Hidden = value; car.gameObject.SetActive(!value); } }

        static void Light(Camera cam) => SunPictures.Begin(cam, UnityEngine.Object.FindFirstObjectByType<TreeField>(), UnityEngine.Object.FindFirstObjectByType<GrassField>(), UnityEngine.Object.FindFirstObjectByType<TownFar>());

        /// <summary>
        /// Takes the start screen's picture anew: exactly what the film shows in its first moment. The old one stays when nothing
        /// can be seen to differ, so the repo doesn't grow with every run.
        /// </summary>
        public static void TakeStart(Camera cam)
        {
            Texture2D now = null, old = null;
            try
            {
                Light(cam);
                using var film = new EveningPictures(cam);
                film.At(0f, 2412, 1080);
                now = SunPictures.Draw(2412, 1080, cam.transform.position);
                old = new Texture2D(2, 2);
                bool same = File.Exists(StartFile) && old.LoadImage(File.ReadAllBytes(StartFile)) && old.width == now.width && old.height == now.height;
                if (same)
                {
                    Color32[] a = now.GetPixels32(), b = old.GetPixels32();
                    long apart = 0;
                    for (int i = 0; i < a.Length; i += 7) apart += Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b);
                    same = apart / (a.Length / 7 * 3f) < 2.2f;
                }
                if (!same)
                {
                    File.WriteAllBytes(StartFile, now.EncodeToJPG(93));
                    AssetDatabase.ImportAsset(StartFile, ImportAssetOptions.ForceUpdate);
                    Debug.Log("[Friendvale] The start screen has a new picture.");
                }
                // The menu's view with shadows, to look at.
                film.At(6f, 1604, 720);
                var menu = SunPictures.Draw(1604, 720, cam.transform.position);
                File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, "sun-evening-drive.png"), menu.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(menu);
            }
            catch (Exception e) { Debug.LogError("[Friendvale] The start screen's picture failed: " + e); }
            finally
            {
                SunPictures.End();
                if (now != null) UnityEngine.Object.DestroyImmediate(now);
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
                cam.ResetAspect();
            }
        }

        /// <summary>
        /// The film as single pictures "film-0000.jpg", for a clip. The words are laid over them by tools/screens.
        /// `plain` draws them as a phone does, without the sun's shadows, to look for flicker.
        /// </summary>
        public static void Film(Camera cam, float from, float until, float each, int w, int h, string name = "film", bool plain = false, bool stands = false)
        {
            var trees = UnityEngine.Object.FindFirstObjectByType<TreeField>();
            var grass = UnityEngine.Object.FindFirstObjectByType<GrassField>();
            var town = UnityEngine.Object.FindFirstObjectByType<TownFar>();
            Light(cam);
            try
            {
                using var film = new EveningPictures(cam);
                film.At(from, w, h);
                for (int i = 0; from + i * each < until; i++)
                {
                    if (stands) Wind(from + i * each); else film.At(from + i * each, w, h);
                    Texture2D tex;
                    if (plain)
                    {
                        town.LookAll(cam.transform.position);
                        grass.Still(cam.transform.position, 1);
                        cam.aspect = w / (float)h;
                        var still = trees.Still(cam, 1);
                        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                        cam.targetTexture = rt;
                        if (i == 0) cam.Render();
                        cam.Render();
                        cam.targetTexture = null;
                        RenderTexture.active = rt;
                        tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        RenderTexture.active = null;
                        rt.Release();
                        UnityEngine.Object.DestroyImmediate(still);
                    }
                    else tex = SunPictures.Draw(w, h, cam.transform.position);
                    File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, $"{name}-{i:0000}.jpg"), tex.EncodeToJPG(94));
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }
            finally { SunPictures.End(); }
        }

        /// <summary>The wind goes by the game's clock again.</summary>
        internal static void WindFree() => Shader.SetGlobalVector(WindId, Vector4.zero);

        public void Dispose()
        {
            WindFree();
            foreach (var o in new UnityEngine.Component[] { driver, friend, car }) if (o != null) UnityEngine.Object.DestroyImmediate(o.gameObject);
        }
    }
}
