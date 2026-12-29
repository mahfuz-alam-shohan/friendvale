using System.Collections;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale
{
    /// <summary>The clothes screen's picture of the player on the square.</summary>
    public static class ClothesShot
    {
        public static readonly Vector3 Eye = new Vector3(1024f, 0f, 982f), Model = new Vector3(1025.9f, 0f, 985.6f);
        public const float Turn = 202f, Lens = 42f, Down = 7.4f;

        /// <summary>The middle of what the sheet leaves free and of the screen's right edge, half way up, in the screens' design units.</summary>
        public static float Free(float wide, float tall, out float from)
        {
            from = Show.SheetTop - tall * 0.5f * Pen.Slope;
            return (from - 20f + wide) * 0.5f;
        }

        /// <summary>Degrees to the right of north for a screen of this size in pixels: the model stands in the middle of what is free, on tablets too.</summary>
        public static float Heading(float width, float height)
        {
            float k = Mathf.Min(height / 1080f, width / 1800f), wide = width / k, tall = height / k;
            float aside = Free(wide, tall, out _) - wide * 0.5f, lens = tall * 0.5f / Mathf.Tan(Lens * 0.5f * Mathf.Deg2Rad);
            return (Mathf.Atan2(Model.x - Eye.x, Model.z - Eye.z) - Mathf.Atan2(aside, lens)) * Mathf.Rad2Deg;
        }

        public static Quaternion Look(float width, float height) => Quaternion.Euler(Down, Heading(width, height), 0f);
    }

    /// <summary>
    /// The living picture behind the menu: four friends walk up Garden Street towards the camera, which goes back in front of them.
    /// For the clothes screen the player stands on the square. Uses the world as it is, at the world's own time of day.
    /// </summary>
    sealed class MenuStage : MonoBehaviour
    {
        WorldStart start;
        SceneStage stage;
        Camera cam;
        readonly Person[] walkers = new Person[4];
        Person model;
        View showing = View.Play;
        bool moves, wasOn;
        float way, room;

        public bool Ready { get; private set; }

        // Garden Street runs along x. The camera looks back along it, a little across, from the height of somebody's eyes.
        const float From = 1022f, To = 1128f, Lane = 1080f, Eye = 1.7f, Heading = -80.27f, Lens = 47.6f, Pace = 1.38f;
        // How far in front of the camera each one walks, how far to its right, and how they turn from straight ahead.
        static readonly Vector3[] Spots = { new Vector3(3.15f, 0.55f, -4f), new Vector3(3.5f, 1.45f, 4f), new Vector3(5.0f, 0.15f, 3f), new Vector3(4.7f, 2.5f, 10f) };
        static readonly Look[] Friends =
        {
            new Look("f", "f03", "long_kurta", "olive_trousers"), new Look("m", "m01", "denim_jacket", "light_jeans"), new Look("f", "f02", "pink_shirt", "sky_jeans"),
            new Look("m", "m04", "striped_polo", "chinos")
        };

        public void Begin(WorldStart world)
        {
            start = world;
            stage = gameObject.AddComponent<SceneStage>();
            cam = Camera.main;
        }

        Look Mine => PlayerBody.Current != null && PlayerBody.Current.Person != null ? PlayerBody.Current.Person.Look : new Look("m", "m03", "red_henley", "indigo_jeans");

        public void Go(View view)
        {
            StopAllCoroutines();
            Ready = false;
            StartCoroutine(view == View.Menu ? Street() : view == View.Clothes ? Square() : Play());
        }

        void Leave()
        {
            if (cam == null) cam = Camera.main;
            if (!SceneStage.Active) { wasOn = start.player.enabled; stage.Take(); }
            // The ground under a player far away may be gone meanwhile, so they wait.
            start.player.enabled = false;
        }

        IEnumerator Street()
        {
            while (!start.Ready) yield return null;
            Leave();
            var eye = On(From, Lane) + Vector3.up * Eye;
            yield return stage.Prepare(eye);
            showing = View.Menu;
            way = 0f;
            Bare(ref model);
            var mine = Mine;
            for (int i = 0; i < walkers.Length; i++)
            {
                if (walkers[i] == null) walkers[i] = Somebody(i < 2);
                // Nobody walks beside their own double.
                var look = i == 0 ? mine : Friends[i - 1].Head == mine.Head ? Friends[3] : Friends[i - 1];
                walkers[i].Wear(look);
            }
            stage.CutTo(eye, Quaternion.Euler(0f, Heading, 0f), Lens);
            while (!Dressed()) yield return null;
            moves = true;
            for (int i = 0; i < 12; i++) yield return null;     // so they are in step when seen
            Ready = true;
        }

        IEnumerator Square()
        {
            Leave();
            var eye = On(ClothesShot.Eye.x, ClothesShot.Eye.z) + Vector3.up * Eye;
            yield return stage.Prepare(eye);
            showing = View.Clothes;
            for (int i = 0; i < walkers.Length; i++) Bare(ref walkers[i]);
            if (model == null) model = Somebody(true);
            model.Wear(Mine);
            Aim();
            stage.CutTo(eye, cam.transform.rotation, ClothesShot.Lens);
            while (!model.Dressed) yield return null;
            for (int i = 0; i < 6; i++) yield return null;
            Ready = true;
        }

        IEnumerator Play()
        {
            showing = View.Play;
            moves = false;
            for (int i = 0; i < walkers.Length; i++) Bare(ref walkers[i]);
            Bare(ref model);
            if (SceneStage.Active)
            {
                yield return stage.Prepare(start.player.transform.position);
                stage.GiveBack();
                start.player.enabled = wasOn;
                yield return null;
                FindFirstObjectByType<TownFar>()?.LookAll(cam.transform.position);
                FindFirstObjectByType<GrassField>()?.FillNow(cam.transform.position);
            }
            for (int i = 0; i < 3; i++) yield return null;
            Ready = true;
        }

        /// <summary>The model wears it at once, or as soon as it is loaded.</summary>
        public void Wear(Look look) { if (model != null) model.Wear(look); }

        public void MakeRoom(float share) => room = share;

        static Person Somebody(bool near)
        {
            var p = new GameObject("Somebody in the menu").AddComponent<Person>();
            p.Main = near;
            return p;
        }

        static void Bare(ref Person p)
        {
            if (p != null) Destroy(p.gameObject);
            p = null;
        }

        bool Dressed()
        {
            foreach (var w in walkers) if (w == null || !w.Dressed) return false;
            return true;
        }

        void Update()
        {
            if (showing == View.Menu && moves)
            {
                // At the end of the street they come to a stop and stay there.
                float left = To - From - way, speed = Pace * Mathf.Clamp01(left / 1.2f);
                way = Mathf.Min(way + speed * Time.deltaTime, To - From - 0.02f);
                var look = Quaternion.Euler(0f, Heading, 0f);
                Vector3 ahead = look * Vector3.forward, right = look * Vector3.right;
                for (int i = 0; i < walkers.Length; i++)
                {
                    var p = new Vector3(From + way, 0f, Lane) + ahead * Spots[i].x + right * Spots[i].y;
                    walkers[i].Move(On(p.x, p.z), 90f + Spots[i].z * 0.4f, true, 0f, false);
                }
            }
            else if (showing == View.Clothes && model != null)
            {
                model.Move(On(ClothesShot.Model.x, ClothesShot.Model.z), ClothesShot.Turn, true, 0f, false);
            }
        }

        void LateUpdate()
        {
            if (!SceneStage.Active || cam == null) return;
            // The player waits where they stopped, and must not stand in the picture. PlayerBody shows them again.
            if (PlayerBody.Current != null && PlayerBody.Current.Person != null) PlayerBody.Current.Person.Hidden = true;
            if (showing == View.Menu)
            {
                cam.transform.SetPositionAndRotation(On(From + way, Lane, true) + Vector3.up * Eye, Quaternion.Euler(0f, Heading - 9f * room, 0f));
                cam.fieldOfView = Lens;
            }
            else if (showing == View.Clothes) Aim();
        }

        void Aim() => cam.transform.rotation = ClothesShot.Look(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));

        float lastHeight;

        /// <summary>The ground or road under a place. The camera's height changes slowly.</summary>
        Vector3 On(float x, float z, bool smooth = false)
        {
            float y = MapLayout.HeightAt(x, z);
            if (Physics.Raycast(new Vector3(x, y + 1.4f, z), Vector3.down, out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            if (smooth) y = lastHeight = Mathf.Abs(lastHeight - y) > 1f ? y : Mathf.Lerp(lastHeight, y, 1f - Mathf.Exp(-3f * Time.deltaTime));
            return new Vector3(x, y, z);
        }
    }
}
