using System;
using System.IO;
using System.Linq;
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

                void Shot(string name, Show.Page page, Show.Paper paper, Action set = null)
                {
                    game.Online = false; game.With = Company.Alone; game.Walking = false;
                    Wheel.Driving = Wheel.CanGetIn = false;
                    set?.Invoke();
                    show.Jump(page, paper);
                    for (int i = 0; i < 30; i++) { pen.Begin(w, h); hand.Begin(0.033f); show.Draw(0.033f); }
                    easel.Show(pen);
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, "screen-" + name + ".png"), tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                    Debug.Log($"[Friendvale] Screen {name}: {pen.PartCount} draws, {pen.Indices / 3} triangles");
                }

                game.Loaded = 0.6f;
                Shot("start", Show.Page.Start, Show.Paper.None);
                game.Loaded = 1f;
                Shot("menu", Show.Page.Menu, Show.Paper.None);
                Shot("join", Show.Page.Menu, Show.Paper.Join, () => game.Online = true);
                Shot("join-closed", Show.Page.Menu, Show.Paper.Join);
                Shot("clothes", Show.Page.Menu, Show.Paper.Clothes);
                Shot("settings", Show.Page.Menu, Show.Paper.Settings);
                Shot("play", Show.Page.Play, Show.Paper.None, () => game.Walking = true);
                Shot("friends", Show.Page.Play, Show.Paper.Friends, () => { game.Online = true; game.With = Company.Here; });
                Shot("map", Show.Page.Map, Show.Paper.None);
                Shot("driving", Show.Page.Play, Show.Paper.None, () => { Wheel.Driving = Wheel.CanGetOut = true; Wheel.Speed = 11.7f; });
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
                UnityEngine.Object.DestroyImmediate(holder);
                rt.Release();
            }
        }
    }
}
