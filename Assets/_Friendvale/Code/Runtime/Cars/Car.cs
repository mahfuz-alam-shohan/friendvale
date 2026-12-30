using UnityEngine;
using UnityEngine.Rendering;

namespace Friendvale.Cars
{
    /// <summary>
    /// A car in the world: how it looks and what its wheels and lamps do. It moves with its transform (the ground under the
    /// wheels is y = 0). Whoever drives it, a player, traffic or a story, sets the angles below; the drawing follows.
    /// Two draws near by (body, windows), one further away, one for the shadow, none while out of sight.
    /// </summary>
    public sealed class Car : MonoBehaviour
    {
        static readonly int PaintId = Shader.PropertyToID("_Paint"), AxlesId = Shader.PropertyToID("_Axles"), TurnId = Shader.PropertyToID("_Turn"), DropId = Shader.PropertyToID("_Drop"),
            ColumnId = Shader.PropertyToID("_Column"), LampsId = Shader.PropertyToID("_Lamps"), UnderId = Shader.PropertyToID("_Under"), DoorsId = Shader.PropertyToID("_Doors"), FinishId = Shader.PropertyToID("_Finish"), FilmId = Shader.PropertyToID("_Film"), DustId = Shader.PropertyToID("_Dust"), SheetId = Shader.PropertyToID("_Sheet"), SurfaceId = Shader.PropertyToID("_Surface"), MirrorId = Shader.PropertyToID("_Mirror"),
            FlatId = Shader.PropertyToID("_Flat"), BurntId = Shader.PropertyToID("_Burnt"), CullId = Shader.PropertyToID("_Cull"), SrcId = Shader.PropertyToID("_Src"), DstId = Shader.PropertyToID("_Dst"), NightId = Shader.PropertyToID("_FvNight");

        /// <summary>The one the camera follows: always the finest version.</summary>
        public bool Main;
        /// <summary>Front wheels to the right, degrees.</summary>
        public float Steer;
        /// <summary>How far front and rear wheels have rolled, radians.</summary>
        public float FrontRoll, RearRoll;
        /// <summary>How far each wheel hangs below its usual place: front left, front right, rear left, rear right.</summary>
        public Vector4 Drop;
        /// <summary>How far the front doors stand open, 0 to 1.</summary>
        public float LeftDoor, RightDoor;
        /// <summary>Flat tyres, 0 to 1, in the same order; and how much of the car burnt.</summary>
        public Vector4 Flat;
        public float Burnt;
        public const float WidestDoor = 62f;
        public bool Braking, LeftIndicator, RightIndicator;
        /// <summary>Lamps come on by themselves in the dark; null leaves it to the time of day.</summary>
        public bool? LampsOn;

        public CarKind Kind { get; private set; }
        public CarModel Model { get; private set; }
        public Renderer Body => drawn;

        Material body, glass;
        MeshFilter filter, shadowFilter;
        MeshRenderer drawn, shadow;
        CarShape shape;                 // its own meshes, once it crashed or wears other wheels
        Material rims;
        MeshFilter rimFilter;
        MeshRenderer rimDrawn;
        int level = -1;
        bool opened;
        float shade = 1f;               // of the soft patch on the ground; gone before the versions without one take over
        static Camera view;

        public void Show(CarKind kind, Color paint, string finish = null)
        {
            Kind = kind;
            Model = CarModel.Get(kind.file);
            if (drawn == null) Begin();
            foreach (var m in new[] { body, glass })
            {
                m.SetTexture(SheetId, Model.Sheet);
                m.SetTexture(SurfaceId, Model.Surface);
                m.SetTexture(MirrorId, CarModel.Mirror);
                m.SetTexture(DustId, CarModel.Dust);
                m.SetVector(AxlesId, Model.Axles);
                m.SetVector(ColumnId, Model.Column);
            }
            Wear(new CarLook(finish ?? kind.finish, paint));
            level = -1;
            Refresh();
        }

        public void Show(CarKind kind, in CarLook look)
        {
            Show(kind, look.Colour, look.finish);
            Wear(look);
        }

        /// <summary>Water reaches the car (river, rain, hose, car wash): see CarLook.Water. Call it as often as water comes.</summary>
        public void Water(float high, float much)
        {
            var look = Look;
            look.Water(high, much);
            Wear(look);
        }

        float drying;
        Vector3 stood;

        void Update()
        {
            if (Look.wet <= 0f && Look.wetTop <= 0f) return;
            drying += Time.deltaTime;
            if (drying < 0.25f) return;
            var look = Look;
            look.Dry(drying, Vector3.Distance(transform.position, stood) / drying);
            stood = transform.position;
            drying = 0f;
            Wear(look);
        }

        /// <summary>What is this car's own: paint, dust, water, fuel. Change it with Wear.</summary>
        public CarLook Look { get; private set; }

        /// <summary>New paint, more dust, a wash: shown at once, costs nothing worth counting.</summary>
        public void Wear(in CarLook look)
        {
            Look = look;
            var finish = CarKinds.Finish(look.finish);
            var how = new Vector4(finish.smooth, finish.flakes, finish.flakes / (0.88f - 0.16f * finish.flakes), 0f);      // z: flakes for each bit of plain paint
            var film = new Vector4(look.dust, look.dustTop, look.wet, look.wetTop);
            var paint = look.Colour;
            foreach (var m in new[] { body, glass, rims })
            {
                if (m == null) continue;
                m.SetVector(FinishId, how); m.SetVector(FilmId, film); m.SetColor(PaintId, paint);
                if (finish.flakes > 0f) m.EnableKeyword("_FLAKES"); else m.DisableKeyword("_FLAKES");
            }
        }

        /// <summary>
        /// The car's own shape: bent, broken, or on other wheels. Null: as it was made. The old one is thrown away. A car that is whole costs
        /// nothing for this; a hurt one is drawn from both sides and reads its scratches, other wheels are one more draw.
        /// </summary>
        public void Shape(CarShape now)
        {
            if (shape != null && shape != now) shape.Away();
            shape = now;
            bool hurt = now != null && now.Hurt;
            foreach (var m in new[] { body, glass })
            {
                if (hurt) m.EnableKeyword("_HURT"); else m.DisableKeyword("_HURT");
                m.SetFloat(BurntId, Burnt);
            }
            body.SetFloat(CullId, hurt ? (float)CullMode.Off : (float)CullMode.Back);
            if (now != null && now.Rims != null)
            {
                if (rims == null)
                {
                    rims = new Material(CarModel.Shader) { hideFlags = HideFlags.HideAndDontSave };
                    var go = new GameObject("Rims") { hideFlags = gameObject.hideFlags };
                    go.transform.SetParent(transform, false);
                    rimFilter = go.AddComponent<MeshFilter>();
                    rimDrawn = Quiet(go.AddComponent<MeshRenderer>());
                    rimDrawn.shadowCastingMode = ShadowCastingMode.Off;
                    rimDrawn.sharedMaterial = rims;
                }
                rims.SetTexture(SheetId, now.RimsFrom.Sheet);
                rims.SetTexture(SurfaceId, now.RimsFrom.Surface);
                rims.SetTexture(MirrorId, CarModel.Mirror);
                rims.SetTexture(DustId, CarModel.Dust);
                rims.SetVector(AxlesId, Model.Axles);
                rims.SetFloat(BurntId, Burnt);
                if (hurt) rims.EnableKeyword("_HURT"); else rims.DisableKeyword("_HURT");
            }
            if (rimDrawn != null) rimDrawn.gameObject.SetActive(now != null && now.Rims != null);
            if (Model != null) Wear(Look);
            level = -1;
            if (Model != null) Refresh();
        }

        public CarShape Shaped => shape;

        /// <summary>It is burning: blacker with every moment, on the shape it has.</summary>
        public void Soot(float much)
        {
            Burnt = much;
            foreach (var m in new[] { body, glass, rims }) if (m != null) { m.EnableKeyword("_HURT"); m.SetFloat(BurntId, much); }
        }
        internal Material Paintwork => body;

        void Begin()
        {
            body = new Material(CarModel.Shader) { hideFlags = HideFlags.HideAndDontSave };
            glass = new Material(CarModel.Shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent };
            glass.EnableKeyword("_GLASS");
            glass.SetFloat(SrcId, (float)BlendMode.SrcAlpha);
            glass.SetFloat(DstId, (float)BlendMode.OneMinusSrcAlpha);
            filter = gameObject.AddComponent<MeshFilter>();
            drawn = Quiet(gameObject.AddComponent<MeshRenderer>());
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            var thrower = new GameObject("Shadow") { hideFlags = gameObject.hideFlags };
            thrower.transform.SetParent(transform, false);
            shadowFilter = thrower.AddComponent<MeshFilter>();
            shadow = Quiet(thrower.AddComponent<MeshRenderer>());
            shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            shadow.receiveShadows = false;
            shadow.sharedMaterial = body;
        }

        static MeshRenderer Quiet(MeshRenderer r)
        {
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }

        void LateUpdate()
        {
            if (Model != null && (drawn.isVisible || shadow.isVisible)) Refresh();
        }

        /// <summary>Hands the angles and lamps to the drawing. Runs by itself in play; pictures in the editor call it.</summary>
        public void Refresh()
        {
            PickLevel();
            float night = Shader.GetGlobalVector(NightId).x;
            bool on = LampsOn ?? night > 0.25f;
            float blink = Mathf.Repeat(Time.time * 1.5f, 1f) < 0.5f ? 2.2f : 0f;
            var lamps = new Vector4(on ? 1.3f : 0.55f, Braking ? 2.6f : on ? 1.2f : 0.12f, LeftIndicator || RightIndicator ? blink : 0f, on ? 1.6f : 0f);
            var turn = new Vector4(Steer * Mathf.Deg2Rad, Mathf.Repeat(FrontRoll, 2f * Mathf.PI), Mathf.Repeat(RearRoll, 2f * Mathf.PI), Steer * Mathf.Deg2Rad * 9f);
            Set(body, turn, lamps);
            if (rimDrawn != null && rimDrawn.gameObject.activeSelf) Set(rims, turn, lamps);
            if (level >= 2) return;
            Set(glass, turn, lamps);
            float air = Mathf.Min(Mathf.Min(Drop.x, Drop.y), Mathf.Min(Drop.z, Drop.w));   // off the ground it fades
            glass.SetFloat(UnderId, 0.8f * shade * Mathf.Clamp01(1.4f - air * 8f));
        }

        void Set(Material m, Vector4 turn, Vector4 lamps)
        {
            m.SetVector(TurnId, turn);
            m.SetVector(DropId, Drop);
            m.SetVector(FlatId, Flat);
            m.SetVector(LampsId, lamps);
            const float wide = WidestDoor * Mathf.Deg2Rad;
            m.SetVector(DoorsId, new Vector4(Ease(LeftDoor) * wide, Ease(RightDoor) * wide, Model.Hinge.x, Model.Hinge.y));
        }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>
        /// The lightest version that lies less than half a pixel beside the finest one. Going back to a finer one happens a
        /// little nearer than leaving it, so a car at the edge doesn't switch to and fro.
        /// </summary>
        void PickLevel()
        {
            if (view == null) view = Camera.main;
            int want = 0;
            shade = 1f;
            bool open = LeftDoor > 0f || RightDoor > 0f;   // only the finest version has doors
            if (!Main && !open && view != null)
            {
                float pixel = 2f * Vector3.Distance(view.transform.position, transform.position) * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, view.pixelHeight);
                shade = Mathf.Clamp01((0.8f - 0.5f * pixel / Model.Errors[2]) * 3f);
                for (int i = 1; i < Model.Errors.Length; i++)
                    if (Model.Errors[i] < pixel * (i <= level ? 0.62f : 0.5f)) want = i;
            }
            if (want == level && open == opened) return;
            level = want;
            opened = open;
            var meshes = shape != null ? shape.Meshes : Model.Meshes;
            filter.sharedMesh = meshes[want];
            drawn.sharedMaterials = meshes[want].subMeshCount > 1 ? new[] { body, glass } : new[] { body };
            if (shape != null && shape.Rims != null) rimFilter.sharedMesh = shape.Rims[want];
            shadowFilter.sharedMesh = meshes[open ? 0 : Mathf.Clamp(want + 1, 2, Model.Meshes.Length - 1)];
        }

        void OnDestroy()
        {
            if (shape != null) shape.Away();
            foreach (var m in new[] { body, glass, rims })
                if (m != null) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
        }
    }
}
