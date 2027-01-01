using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Friendvale.People
{
    /// <summary>A dressed person ready to draw: one mesh for every distance and their sheets. Shared by everybody who looks the same.</summary>
    public sealed class Outfit
    {
        public Look Look;
        public bool Small;
        public readonly List<Mesh> Meshes = new List<Mesh>();
        /// <summary>How far (m) each mesh strays from the first.</summary>
        public float[] Errors;
        public Texture Sheets, Surfaces;
        /// <summary>The second mesh once more, as numbers one can read: what lands on somebody is cut out of it (Effects/Mayo.cs).</summary>
        public DressedMesh Skin;
        internal int Users;
    }

    /// <summary>
    /// Loads heads and clothes, puts them together (Dresser) and keeps what is being worn. One person is dressed at a time and
    /// the sums run beside the game, so nobody's arrival makes the picture stop.
    /// </summary>
    public static class Wardrobe
    {
        const string Folder = "People/";
        static readonly Dictionary<string, Outfit> worn = new Dictionary<string, Outfit>();
        static readonly Dictionary<string, MotionSet> motions = new Dictionary<string, MotionSet>();
        static readonly Dictionary<string, Skeleton> skeletons = new Dictionary<string, Skeleton>();
        static Catalog catalog;
        static Shader shader;
        static MonoBehaviour dressing;     // whose clothes are being made; gone when that one is

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            worn.Clear();
            motions.Clear();
            skeletons.Clear();
            catalog = null;
            shader = null;
            dressing = null;
        }

        public static Catalog Catalog => catalog ??= JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>(Folder + "people").text);

        public static Shader Shader => shader != null ? shader : shader = Resources.Load<Shader>(Folder + "Person");

        public static MotionSet Motions(string sex)
        {
            if (!motions.TryGetValue(sex, out var set))
            {
                var file = Resources.Load<TextAsset>(Folder + "Motions/" + sex);
                motions[sex] = set = new MotionSet(file.bytes);
                Resources.UnloadAsset(file);
                // How people talk, fight, fall and cheer (tools/people/town.py).
                var town = Resources.Load<TextAsset>(Folder + "Motions/" + sex + "_town");
                if (town != null) { set.Add(town.bytes); Resources.UnloadAsset(town); }
            }
            return set;
        }

        public static Skeleton Skeleton(string sex)
        {
            if (!skeletons.TryGetValue(sex, out var s)) skeletons[sex] = s = Catalog.MakeSkeleton(sex);
            return s;
        }

        /// <summary>Gets an outfit over a few frames. `small` halves the sheets, for everybody but the player.</summary>
        public static IEnumerator Get(Look look, bool small, MonoBehaviour who, System.Action<Outfit> done)
        {
            look = Catalog.Fit(look);
            string key = Key(look, small);
            // One at a time. Somebody who disappears halfway doesn't hold up the others.
            while (dressing != null && dressing.isActiveAndEnabled) yield return null;
            if (!worn.TryGetValue(key, out var o))
            {
                dressing = who;
                try
                {
                    var w = new Work(look, small);
                    foreach (var r in w.Requests) while (!r.isDone) yield return null;
                    w.Ready();
                    var sums = Task.Run(w.Dress);
                    while (!sums.IsCompleted) yield return null;
                    if (sums.IsFaulted) { Debug.LogException(sums.Exception); yield break; }
                    for (int i = 0; i < w.Levels; i++) { w.MakeMesh(i); yield return null; }
                    w.MakeSheets();
                    worn[key] = o = w.Outfit;
                }
                finally { if (dressing == who) dressing = null; }
            }
            o.Users++;
            done(o);
        }

        /// <summary>The same at once, for pictures and tests.</summary>
        public static Outfit GetNow(Look look, bool small)
        {
            look = Catalog.Fit(look);
            string key = Key(look, small);
            if (!worn.TryGetValue(key, out var o))
            {
                var w = new Work(look, small);
                w.Ready();
                w.Dress();
                for (int i = 0; i < w.Levels; i++) w.MakeMesh(i);
                w.MakeSheets();
                worn[key] = o = w.Outfit;
            }
            o.Users++;
            return o;
        }

        public static void Release(Outfit o)
        {
            if (o == null || --o.Users > 0) return;
            worn.Remove(Key(o.Look, o.Small));
            foreach (var m in o.Meshes) Remove(m);
            Remove(o.Sheets);
            Remove(o.Surfaces);
        }

        static void Remove(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        static string Key(in Look look, bool small) => look + (small ? "/small" : "");

        /// <summary>Everything on the table while one person gets dressed.</summary>
        sealed class Work
        {
            public readonly Outfit Outfit;
            public readonly List<ResourceRequest> Requests = new List<ResourceRequest>();
            public int Levels => meshes.Length;

            readonly Catalog.Item head, top, bottom;
            readonly ResourceRequest[] models = new ResourceRequest[3], colours = new ResourceRequest[4], surfaces = new ResourceRequest[3];
            byte[][] files;
            DressedMesh[] meshes;

            public Work(Look look, bool small)
            {
                Outfit = new Outfit { Look = look, Small = small };
                head = Catalog.Find(Wardrobe.Catalog.heads, look.Head, look.Sex);
                top = Catalog.Find(Wardrobe.Catalog.tops, look.Top, look.Sex);
                bottom = Catalog.Find(Wardrobe.Catalog.bottoms, look.Bottom, look.Sex);
                models[0] = Ask<TextAsset>("Models/" + head.id);
                models[1] = Ask<TextAsset>($"Models/{top.id}_{look.Sex}");
                models[2] = Ask<TextAsset>($"Models/{bottom.id}_{look.Sex}");
                string[] sheets = { head.id, top.sheet, bottom.sheet };
                for (int i = 0; i < 3; i++)
                {
                    colours[i] = Ask<Texture2D>($"Sheets/{sheets[i]}_color");
                    surfaces[i] = Ask<Texture2D>($"Sheets/{sheets[i]}_surface");
                }
                if (head.hair) colours[3] = Ask<Texture2D>($"Sheets/{head.id}_hair");
            }

            ResourceRequest Ask<T>(string path) where T : Object
            {
                var r = Resources.LoadAsync<T>(Folder + path);
                Requests.Add(r);
                return r;
            }

            /// <summary>Reading the bytes needs Unity's own thread, the sums after it don't.</summary>
            public void Ready()
            {
                files = new byte[3][];
                for (int i = 0; i < 3; i++)
                {
                    var text = (TextAsset)models[i].asset;
                    files[i] = text.bytes;
                    Resources.UnloadAsset(text);
                }
            }

            public void Dress()
            {
                Part[] h = Part.Read(files[0]), t = Part.Read(files[1]), b = Part.Read(files[2]);
                var made = new DressedMesh[Mathf.Min(h.Length, Mathf.Min(t.Length, b.Length))];
                for (int i = 0; i < made.Length; i++) made[i] = Dresser.Dress(head, h[i], top, t[i], bottom, b[i]);
                meshes = made;
            }

            static readonly VertexAttributeDescriptor[] Layout =
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.UNorm8, 4, 0),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord4, VertexAttributeFormat.UNorm8, 4, 0),
            };

            public void MakeMesh(int i)
            {
                const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
                var d = meshes[i];
                var m = new Mesh { name = $"{Outfit.Look} {i}", hideFlags = HideFlags.HideAndDontSave };
                m.SetVertexBufferParams(d.Places.Length, Layout);
                m.SetVertexBufferData(d.Places, 0, 0, d.Places.Length, 0, Quiet);
                m.SetVertexBufferData(d.Paints, 0, 0, d.Paints.Length, 1, Quiet);
                m.SetIndexBufferParams(d.Triangles.Length, IndexFormat.UInt16);
                m.SetIndexBufferData(d.Triangles, 0, 0, d.Triangles.Length, Quiet);
                m.subMeshCount = 1;
                m.SetSubMesh(0, new SubMeshDescriptor(0, d.Triangles.Length) { bounds = Person.Reach, vertexCount = d.Places.Length }, Quiet);
                m.bounds = Person.Reach;
                m.UploadMeshData(true);
                Outfit.Meshes.Add(m);
                Outfit.Errors ??= new float[meshes.Length];
                Outfit.Errors[i] = d.Error;
                if (i == Mathf.Min(1, meshes.Length - 1)) Outfit.Skin = d;
                meshes[i] = null;
            }

            public void MakeSheets()
            {
                Outfit.Sheets = Stack(colours, true);
                Outfit.Surfaces = Stack(surfaces, false);
            }

            /// <summary>Copies the sheets into the layers of one array, inside the graphics chip.</summary>
            Texture Stack(ResourceRequest[] from, bool colour)
            {
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;   // tests without a screen
                var first = (Texture2D)from[0].asset;
                int layers = from.Length, skip = Outfit.Small && first.mipmapCount > 4 ? 1 : 0, size = first.width >> skip, mips = first.mipmapCount - skip;
                Texture made;
                bool straight = SystemInfo.IsFormatSupported(first.graphicsFormat, GraphicsFormatUsage.Sample) && (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes) != 0;
                if (straight)
                {
                    var array = new Texture2DArray(size, size, layers, first.graphicsFormat, TextureCreationFlags.MipChain, mips);
                    array.Apply(false, true);
                    made = array;
                }
                else
                {
                    // A computer without the phone's texture formats (the build server): draw them over instead.
                    var target = new RenderTexture(size, size, 0, colour ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm)
                    {
                        dimension = TextureDimension.Tex2DArray, volumeDepth = layers, useMipMap = true, autoGenerateMips = false
                    };
                    target.Create();
                    made = target;
                }
                for (int i = 0; i < layers; i++)
                {
                    var sheet = from[i]?.asset as Texture2D;
                    if (sheet == null) continue;
                    if (!straight) Graphics.Blit(sheet, (RenderTexture)made, 0, i);
                    else if (sheet.graphicsFormat == first.graphicsFormat && sheet.width == first.width)
                        for (int m = 0; m < mips; m++) Graphics.CopyTexture(sheet, 0, m + skip, made, i, m);
                    else Debug.LogError($"[Friendvale] {sheet.name} has another size or format than {first.name}");
                }
                if (!straight) ((RenderTexture)made).GenerateMips();
                foreach (var r in from) if (r?.asset != null) Resources.UnloadAsset(r.asset);
                made.name = Outfit.Look + (colour ? " colour" : " surface");
                made.wrapMode = TextureWrapMode.Clamp;
                made.filterMode = FilterMode.Bilinear;
                made.anisoLevel = colour ? 2 : 1;
                made.hideFlags = HideFlags.HideAndDontSave;
                return made;
            }
        }
    }
}
