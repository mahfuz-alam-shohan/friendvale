using System;
using UnityEngine;

namespace Friendvale
{
    /// <summary>
    /// Puts what the Pen drew on the phone's screen: one canvas over everything, one mesh for each picture used (mostly one or two).
    /// It is drawn at the phone's own sharpness, whatever the quality level does to the world behind it.
    /// </summary>
    public sealed class Easel
    {
        sealed class Layer
        {
            public CanvasRenderer Drawn;
            public Mesh Mesh;
            public Ink Ink;
            public bool On;
        }

        const string Folder = "Screens/";
        readonly Canvas canvas;
        readonly Layer[] layers = new Layer[Pen.MostParts];
        readonly Texture2D[] pictures = new Texture2D[5];
        readonly Material shapes, picture;
        readonly Vector3[] places = new Vector3[Pen.MostCorners];
        readonly Color32[] colours = new Color32[Pen.MostCorners];
        readonly Vector4[] spots = new Vector4[Pen.MostCorners];
        readonly ushort[] triangles = new ushort[Pen.MostCorners * 3], own = new ushort[Pen.MostCorners * 3];
        int corners = -1, indices, parts;

        public Canvas Canvas => canvas;

        public Easel(Transform parent)
        {
            var o = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            o.transform.SetParent(parent, false);
            canvas = o.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvas.vertexColorAlwaysGammaSpace = true;     // the shader turns colours into light itself, without losing steps
            shapes = new Material(Resources.Load<Shader>(Folder + "Shapes")) { hideFlags = HideFlags.HideAndDontSave };
            picture = new Material(Resources.Load<Shader>(Folder + "Picture")) { hideFlags = HideFlags.HideAndDontSave };
        }

        /// <summary>Pictures are loaded when first shown.</summary>
        Texture2D PictureOf(Ink ink)
        {
            ref var p = ref pictures[(int)ink];
            if (p == null) p = Resources.Load<Texture2D>(Folder + NameOf(ink));
            return p != null ? p : Texture2D.whiteTexture;
        }

        ResourceRequest coming;
        Ink comingInk;

        /// <summary>Fetches a picture while something else is shown, so that nothing stops when it is first used.</summary>
        public void Prepare(Ink ink)
        {
            if (pictures[(int)ink] != null) return;
            comingInk = ink;
            coming = Resources.LoadAsync<Texture2D>(Folder + NameOf(ink));
        }

        public bool Ready
        {
            get
            {
                if (coming == null) return true;
                if (!coming.isDone) return false;
                pictures[(int)comingInk] = coming.asset as Texture2D;
                coming = null;
                return true;
            }
        }

        static string NameOf(Ink ink) => ink == Ink.Shapes ? "sheet" : ink == Ink.Map ? "map" : ink == Ink.Start ? "start" : ink == Ink.Rims ? "rims" : "clothes";

        /// <summary>Gives a picture's memory back when no screen needs it any more.</summary>
        public void Forget(Ink ink)
        {
            ref var p = ref pictures[(int)ink];
            if (p != null) Resources.UnloadAsset(p);
            p = null;
        }

        public void Show(Pen pen)
        {
            if (Same(pen)) return;
            corners = pen.Corners;
            indices = pen.Indices;
            Array.Copy(pen.Places, places, corners);
            Array.Copy(pen.Colours, colours, corners);
            Array.Copy(pen.Spots, spots, corners);
            Array.Copy(pen.Triangles, triangles, indices);
            parts = pen.PartCount;
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                if (i >= parts)
                {
                    if (layer != null && layer.On) { layer.Drawn.Clear(); layer.On = false; }
                    continue;
                }
                if (layer == null) layers[i] = layer = Make(i);
                var part = pen.Parts[i];
                int from = ushort.MaxValue, to = 0;
                for (int k = part.From; k < part.From + part.Count; k++)
                {
                    from = Mathf.Min(from, triangles[k]);
                    to = Mathf.Max(to, triangles[k]);
                }
                var mesh = layer.Mesh;
                mesh.Clear(true);
                if (part.Count > 0)
                {
                    mesh.SetVertices(places, from, to - from + 1, Quiet);
                    mesh.SetColors(colours, from, to - from + 1, Quiet);
                    mesh.SetUVs(0, spots, from, to - from + 1, Quiet);
                    for (int k = 0; k < part.Count; k++) own[k] = (ushort)(triangles[part.From + k] - from);
                    mesh.SetTriangles(own, 0, part.Count, 0, false, 0);
                    mesh.RecalculateBounds(Quiet);
                }
                if (!layer.On || layer.Ink != part.Ink)
                {
                    layer.Ink = part.Ink;
                    layer.Drawn.materialCount = 1;
                    layer.Drawn.SetMaterial(part.Ink == Ink.Shapes ? shapes : picture, 0);
                }
                layer.Drawn.SetTexture(PictureOf(part.Ink));
                layer.Drawn.SetMesh(mesh);
                layer.On = true;
            }
        }

        const UnityEngine.Rendering.MeshUpdateFlags Quiet = UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontNotifyMeshUsers;

        /// <summary>A screen where nothing moved is not sent again.</summary>
        bool Same(Pen pen) => pen.Corners == corners && pen.Indices == indices && pen.PartCount == parts
            && MemoryExtensions.SequenceEqual(new ReadOnlySpan<Color32>(pen.Colours, 0, corners).AsInts(), new ReadOnlySpan<Color32>(colours, 0, corners).AsInts())
            && MemoryExtensions.SequenceEqual(new ReadOnlySpan<Vector3>(pen.Places, 0, corners).AsInts(), new ReadOnlySpan<Vector3>(places, 0, corners).AsInts())
            && MemoryExtensions.SequenceEqual(new ReadOnlySpan<Vector4>(pen.Spots, 0, corners).AsInts(), new ReadOnlySpan<Vector4>(spots, 0, corners).AsInts());

        Layer Make(int i)
        {
            var o = new GameObject("Layer " + i, typeof(RectTransform), typeof(CanvasRenderer));
            o.transform.SetParent(canvas.transform, false);
            var r = (RectTransform)o.transform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = Vector2.zero;
            var drawn = o.GetComponent<CanvasRenderer>();
            drawn.cullTransparentMesh = false;
            var mesh = new Mesh { name = "Screen layer", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            return new Layer { Drawn = drawn, Mesh = mesh };
        }

        /// <summary>For films: the same layers drawn over a finished picture, where there is no screen to put a canvas on.</summary>
        internal void Paint(RenderTexture over)
        {
            var draws = new UnityEngine.Rendering.CommandBuffer { name = "Screen over a film" };
            var block = new MaterialPropertyBlock();
            draws.SetRenderTarget(over);
            draws.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, over.width, 0f, over.height, -1f, 1f));
            draws.SetGlobalFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            foreach (var layer in layers)
            {
                if (layer == null || !layer.On) continue;
                block.SetTexture("_MainTex", PictureOf(layer.Ink));
                draws.DrawMesh(layer.Mesh, Matrix4x4.identity, layer.Ink == Ink.Shapes ? shapes : picture, 0, 0, block);
            }
            Graphics.ExecuteCommandBuffer(draws);
            draws.Release();
        }

        public void Close()
        {
            foreach (var l in layers) if (l != null) UnityEngine.Object.DestroyImmediate(l.Mesh);
            UnityEngine.Object.DestroyImmediate(shapes);
            UnityEngine.Object.DestroyImmediate(picture);
            if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
        }
    }

    static class Ints
    {
        public static ReadOnlySpan<int> AsInts<T>(this ReadOnlySpan<T> s) where T : struct => System.Runtime.InteropServices.MemoryMarshal.Cast<T, int>(s);
    }
}
