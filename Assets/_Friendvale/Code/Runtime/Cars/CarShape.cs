using System.Threading.Tasks;
using UnityEngine;

namespace Friendvale.Cars
{
    /// <summary>
    /// The meshes one single car has for itself: bent by crashes, or standing on another car's wheels. The sums run beside the game on
    /// another thread (CarDents); only handing the finished corners to the graphics chip happens here, one version a frame.
    /// </summary>
    public sealed class CarShape
    {
        public Mesh[] Meshes { get; private set; }
        /// <summary>The other car's wheels, one mesh for each version, and the car they come from. Null: its own.</summary>
        public Mesh[] Rims { get; private set; }
        public CarModel RimsFrom { get; private set; }
        public bool Hurt { get; private set; }

        /// <summary>One version, ready for the graphics chip.</summary>
        internal struct Done { public byte[] points; public ushort[] tri; public int count, solid; }

        /// <summary>Work under way: ask Ready each frame.</summary>
        public sealed class Making
        {
            internal Task<Done[]> work;
            internal CarModel model, rims;
            internal bool hurt;
            Done[] done;
            Mesh[] meshes;
            int next;

            /// <summary>The finished shape, or null while it is still being made.</summary>
            public CarShape Ready()
            {
                if (done == null)
                {
                    if (!work.IsCompleted) return null;
                    if (work.IsFaulted) { Debug.LogException(work.Exception); return new CarShape { Meshes = (Mesh[])model.Meshes.Clone(), borrowed = true }; }
                    done = work.Result;
                    meshes = new Mesh[done.Length];
                }
                var d = done[next];
                var room = model.Box;
                room.Expand(new Vector3(1.8f, 1.2f, 1.2f));
                meshes[next] = CarModel.Make("Own shape " + next, d.points, d.count, d.tri, d.solid, room);
                if (++next < done.Length) return null;
                int n = model.Meshes.Length;
                var s = new CarShape { Meshes = new Mesh[n], Hurt = hurt, RimsFrom = rims };
                System.Array.Copy(meshes, s.Meshes, n);
                if (rims != null) { s.Rims = new Mesh[n]; System.Array.Copy(meshes, n, s.Rims, 0, n); }
                return s;
            }
        }

        bool borrowed;

        /// <summary>Starts the work. rims: the kind whose wheels it wears, null for its own.</summary>
        public static Making Begin(CarKind kind, CarHurt hurt, CarKind rims)
        {
            var model = CarModel.Get(kind.file);
            var file = CarModel.File(kind.file);
            var from = rims != null && rims != kind ? CarModel.Get(rims.file) : null;
            var other = from != null ? CarModel.File(rims.file) : null;
            var state = hurt.Copy();
            Vector4 here = model.Axles, there = from != null ? from.Axles : default;
            float radius = model.WheelRadius, was = from != null ? from.WheelRadius : 1f;
            return new Making
            {
                model = model, rims = from, hurt = !hurt.Whole,
                work = Task.Run(() =>
                {
                    var all = new Done[file.Levels * (other != null ? 2 : 1)];
                    for (int i = 0; i < file.Levels; i++)
                    {
                        var m = file.Bent(state, i);
                        if (other != null) CarDents.Wheels(m, false, 0);
                        all[i] = Finish(m);
                        if (other == null) continue;
                        var w = other.Read(i);
                        CarDents.Wheels(w, true, state.wheels >> 4);
                        CarDents.Fit(w, there, here, radius / was);
                        all[file.Levels + i] = Finish(w);
                    }
                    return all;
                }),
            };
        }

        static Done Finish(CarDents.Parts m)
        {
            var d = new Done { points = CarDents.Write(m, out var tri, out int count) };
            d.tri = tri; d.count = count; d.solid = m.Solid.Length;
            return d;
        }

        public void Away()
        {
            if (borrowed) return;
            foreach (var set in new[] { Meshes, Rims })
                if (set != null) foreach (var m in set) if (m != null) { if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m); }
        }
    }
}
