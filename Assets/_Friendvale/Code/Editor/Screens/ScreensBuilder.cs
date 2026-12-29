using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Friendvale.EditorTools
{
    /// <summary>Makes what the screens need from the map data, and takes pictures of the real screens over the real town.</summary>
    public static class ScreensBuilder
    {
        public const string Folder = ProjectSetup.Root + "/Art/Screens/Resources/Screens/";
        const int MapSize = 4096;

        /// <summary>The map's picture, painted from the map data. It isn't kept in the repo.</summary>
        public static void PaintMap(bool always)
        {
            const string file = Folder + "map.png";
            if (!always && File.Exists(file)) return;
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(ProjectSetup.Root + "/Data/World/map.json");
            var map = JsonUtility.FromJson<MapData>(data.text);
            var before = MapLayout.Current;
            MapLayout.Use(map);
            var plots = map.villages.Where(v => v.built).SelectMany(v => VillagePlanner.Plots(map, v)).ToList();
            var painted = MapPainter.Make(map, plots, MapSize);
            if (before != null) MapLayout.Use(before);

            // Unity's pictures start at the lower left.
            const int row = MapSize * 3;
            var turned = new byte[painted.Length];
            for (int y = 0; y < MapSize; y++) Buffer.BlockCopy(painted, y * row, turned, (MapSize - 1 - y) * row, row);
            File.WriteAllBytes(file, ImageConversion.EncodeArrayToPNG(turned, GraphicsFormat.R8G8B8_SRGB, MapSize, MapSize, row));
            AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceUpdate);
            Debug.Log("[Friendvale] Map picture painted.");
        }

        /// <summary>Beside the pictures: how much of the box round the word Play is ink. ScreenTests looks at it.</summary>
        public const string LettersFile = "screen-letters.txt";

        static void Letters(Texture2D tex, Pen pen)
        {
            float k = pen.Scale, wide = pen.Width("Play", 124f, Weight.Heavy);
            int x0 = Mathf.RoundToInt(176f * k), x1 = Mathf.RoundToInt((168f + wide) * k), y0 = tex.height - Mathf.RoundToInt(464f * k), y1 = tex.height - Mathf.RoundToInt(385f * k), ink = 0, all = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++, all++) if (tex.GetPixel(x, y).grayscale < 0.4f) ink++;
            float share = ink / (float)Mathf.Max(1, all);
            Debug.Log($"[Friendvale] Ink in the word Play: {share:0.00}");
            File.WriteAllText(Path.Combine(ProjectSetup.OutputDir, LettersFile), share.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>A new set of screens on a canvas of a camera, over whatever it sees.</summary>
        public static void TakePictures(Camera cam)
        {
            PaintMap(always: false);
            AssetDatabase.Refresh();
            const int w = 1608, h = 720;       // a long phone, as the usual test phone
            var keep = cam.transform.position;
            var turn = cam.transform.rotation;
            float lens = cam.fieldOfView;
            var holder = new GameObject("Screen pictures");
            Easel easel = null;
            GameObject still = null;
            var people = new List<Person>();
            var sun = RenderSettings.sun;
            var shadows = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;       // the build server can't draw them
            var grass = UnityEngine.Object.FindFirstObjectByType<GrassField>();
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            try
            {
                easel = new Easel(holder.transform);
                easel.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
                easel.Canvas.worldCamera = cam;
                easel.Canvas.planeDistance = cam.nearClipPlane + 0.02f;
                var pen = new Pen(JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Screens/sheet").text));
                var hand = new Hand();
                var game = new PretendGame();
                var show = new Show(pen, hand, game) { CreditLines = Resources.Load<TextAsset>("Screens/credits").text.Split('\n') };
                cam.targetTexture = rt;
                cam.transform.SetPositionAndRotation(new Vector3(1100f, MapLayout.HeightAt(1100f, 1080f) + 1.7f, 1080f), Quaternion.Euler(0f, -80.27f, 0f));
                cam.fieldOfView = 47.6f;

                // The street as the menu shows it: four friends walk up it towards the camera.
                UnityEngine.Object.FindFirstObjectByType<TownFar>()?.LookAll(cam.transform.position);
                still = UnityEngine.Object.FindFirstObjectByType<TreeField>()?.Still(cam, 1);
                grass?.Still(cam.transform.position, 1);
                Physics.SyncTransforms();
                PeoplePictures.FindGround(new Vector3(1096f, 0f, 1081f), 9f);
                var spots = new[] { new Vector3(3.15f, 0.55f, -4f), new Vector3(3.5f, 1.45f, 4f), new Vector3(5.0f, 0.15f, 3f), new Vector3(4.7f, 2.5f, 10f) };
                var looks = new[] { new Look("m", "m03", "red_henley", "indigo_jeans"), new Look("f", "f03", "long_kurta", "olive_trousers"),
                    new Look("m", "m01", "denim_jacket", "light_jeans"), new Look("f", "f02", "pink_shirt", "sky_jeans") };
                for (int i = 0; i < spots.Length; i++)
                {
                    var p = new GameObject("Somebody") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
                    people.Add(p);
                    p.Main = true;
                    p.Wear(looks[i]);
                    var at = cam.transform.position + cam.transform.forward * spots[i].x + cam.transform.right * spots[i].y;
                    PeoplePictures.Bring(p, new Vector3(at.x, 0f, at.z), 90f + spots[i].z * 0.4f, 1.38f, false);
                }

                void Shot(string name, Show.Page page, Show.Paper paper, Action set = null)
                {
                    game.Online = false; game.With = Company.Alone; game.Walking = false;
                    Wheel.Driving = Wheel.CanGetIn = false;
                    set?.Invoke();
                    if (paper != Show.Paper.Clothes) foreach (var p in people) p.Hidden = page != Show.Page.Menu && page != Show.Page.Buttons;
                    show.Jump(page, paper);
                    for (int i = 0; i < 30; i++) { pen.Begin(w, h); hand.Begin(0.033f); show.Draw(0.033f); }
                    easel.Show(pen);
                    Canvas.ForceUpdateCanvases();
                    // The build server draws people with the wrong cloth the very first time (its own way of copying their sheets), so draw twice.
                    cam.Render();
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, "screen-" + name + ".png"), tex.EncodeToPNG());
                    if (name == "menu") Letters(tex, pen);
                    UnityEngine.Object.DestroyImmediate(tex);
                    Debug.Log($"[Friendvale] Screen {name}: {pen.PartCount} draws, {pen.Indices / 3} triangles");
                }

                UnityEngine.Object.FindFirstObjectByType<SkyMood>()?.SetTime(Friendvale.World.TimeOfDay.Noon, true);
                game.Loaded = 0.6f;
                Shot("start", Show.Page.Start, Show.Paper.None);
                game.Loaded = 1f;
                Shot("menu", Show.Page.Menu, Show.Paper.None);
                Shot("join", Show.Page.Menu, Show.Paper.Join, () => game.Online = true);
                Shot("join-closed", Show.Page.Menu, Show.Paper.Join);
                Shot("settings", Show.Page.Menu, Show.Paper.Settings);
                Shot("play", Show.Page.Play, Show.Paper.None, () => game.Walking = true);
                Shot("friends", Show.Page.Play, Show.Paper.Friends, () => { game.Online = true; game.With = Company.Here; });
                Shot("map", Show.Page.Map, Show.Paper.None);
                Shot("buttons", Show.Page.Buttons, Show.Paper.None);
                Shot("driving", Show.Page.Play, Show.Paper.None, () => { Wheel.Driving = Wheel.CanGetOut = true; Wheel.Speed = 11.7f; });

                // The clothes screen, filmed as in the game: whoever plays, on the square, in what is marked on the sheet.
                foreach (var p in people) p.Hidden = true;
                still.SetActive(false);
                UnityEngine.Object.DestroyImmediate(still);
                cam.transform.SetPositionAndRotation(ClothesShot.Eye + Vector3.up * (MapLayout.HeightAt(ClothesShot.Eye.x, ClothesShot.Eye.z) + 1.7f), ClothesShot.Look(w, h));
                cam.fieldOfView = ClothesShot.Lens;
                UnityEngine.Object.FindFirstObjectByType<TownFar>()?.LookAll(cam.transform.position);
                still = UnityEngine.Object.FindFirstObjectByType<TreeField>()?.Still(cam, 1);
                grass?.Still(cam.transform.position, 1);
                PeoplePictures.FindGround(ClothesShot.Model, 4f);
                var model = new GameObject("Somebody") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
                model.Main = true;
                model.Wear(game.Closet.Worn);
                PeoplePictures.Bring(model, ClothesShot.Model, ClothesShot.Turn, 0f, false);
                people.Add(model);
                Shot("clothes", Show.Page.Menu, Show.Paper.Clothes);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Friendvale] Screen pictures failed: " + e);
            }
            finally
            {
                Wheel.Driving = Wheel.CanGetIn = false;
                RenderTexture.active = null;
                cam.targetTexture = null;
                cam.transform.SetPositionAndRotation(keep, turn);
                cam.fieldOfView = lens;
                easel?.Close();
                foreach (var p in people) if (p != null) UnityEngine.Object.DestroyImmediate(p.gameObject);
                if (still != null) UnityEngine.Object.DestroyImmediate(still);
                grass?.EndStill();
                if (sun != null) sun.shadows = shadows;
                UnityEngine.Object.DestroyImmediate(holder);
                rt.Release();
            }
        }
    }
}
