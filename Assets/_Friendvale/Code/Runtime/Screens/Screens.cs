using System;
using Friendvale.People;
using Friendvale.World.Map;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Friendvale
{
    /// <summary>
    /// Friendvale's screens in the game: hands the thumbs to Show, answers what it asks, and puts its drawing on the phone.
    /// Starts by itself when the world is there. On the build server (batch mode) it stays away unless a test asks for it.
    /// </summary>
    [DefaultExecutionOrder(-100)]   // knows the thumbs before anybody else does
    public sealed class Screens : MonoBehaviour, IGame
    {
        public static Screens Current { get; private set; }
        /// <summary>For tests: start even in batch mode.</summary>
        public static bool Always;

        /// <summary>True while the new screens are up, so the plain test buttons for walking don't draw.</summary>
        public static bool Up => Current != null;
        /// <summary>The player walks: no sheet, map or menu is open.</summary>
        public static bool Walks => Current == null || Current.show.Free;
        /// <summary>Whether something to press is at a place on the screen (pixels from the lower left), so a thumb there doesn't walk or look.</summary>
        public static bool Covers(Vector2 at) => Current != null && Current.show.Covers(at.x / Current.pen.Scale, Current.pen.Tall - at.y / Current.pen.Scale);

        /// <summary>Where the test builds' own buttons may stand: right of the round map, left of the friends and menu buttons.</summary>
        public static float TestLeft => Current == null ? 0f : Current.show.TestLeft * Current.pen.Scale;
        public static float TestRight => Current == null ? Mathf.Max(Screen.safeArea.xMin + 8f, Screen.height * 0.05f) : Current.show.TestRight * Current.pen.Scale;

        public Show Show => show;
        public Pen Pen => pen;

        WorldStart start;
        MenuStage stage;
        Easel easel;
        Pen pen;
        Hand hand;
        Show show;
        TouchScreenKeyboard keyboard;
        Closet closet;
        string playerName;
        float began;
        Camera cam;

        // The app's own first scene is already there when code first runs, and tells nobody that it was loaded. So look once
        // right away, and again whenever a scene comes.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            SceneManager.sceneLoaded -= SceneCame;
            SceneManager.sceneLoaded += SceneCame;
            TryStart();
        }

        static void SceneCame(Scene scene, LoadSceneMode mode) => TryStart();

        public static void TryStart()
        {
            if (Current != null || Application.isBatchMode && !Always) return;
            var world = FindFirstObjectByType<WorldStart>();
            if (world == null) return;
            var o = new GameObject("Screens");
            SceneManager.MoveGameObjectToScene(o, world.gameObject.scene);
            var screens = o.AddComponent<Screens>();
            try { screens.Open(world); }
            catch (Exception e)
            {
                // Better a game without its menu than no game: the player starts on the square, as before there were screens.
                Current = null;
                Destroy(o);
                Debug.LogException(e);
            }
        }

        void Open(WorldStart world)
        {
            Current = this;
            start = world;
            Choices.Apply();
            Language.Learn(Resources.Load<TextAsset>("Screens/words_bn").text);
            playerName = Choices.Name;
            pen = new Pen(JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>("Screens/sheet").text));
            hand = new Hand();
            show = new Show(pen, hand, this) { CreditLines = Resources.Load<TextAsset>("Screens/credits").text.Split('\n') };
            closet = new Closet(Wardrobe.Catalog, Resources.Load<TextAsset>("Screens/clothes").text);
            closet.Open(Mine);
            easel = new Easel(transform);
            stage = gameObject.AddComponent<MenuStage>();
            stage.Begin(world);
            began = Time.unscaledTime;
            Wheel.Shown = true;
            LateUpdate();   // the first picture is there before the world is
            easel.Prepare(Ink.Map);
        }

        void OnDestroy()
        {
            easel?.Close();
            if (Current != this) return;
            Current = null;
            Wheel.Shown = false;
        }

        /// <summary>Phones may end an app that is out of sight without another word, so what was chosen is written down now.</summary>
        void OnApplicationPause(bool away) { if (away) PlayerPrefs.Save(); }

        // ---------------------------------------------------------------- every frame

        /// <summary>Back on the menu puts the game away, as in any other app; it stays open where it was.</summary>
        static void BehindOtherApps()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                activity?.Call<bool>("moveTaskToBack", true);
#endif
        }

        void Update()
        {
            TakeThumbs();
            var keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)   // Android's back
            {
                if (show.On == Show.Page.Menu && show.Open == Show.Paper.None && !show.Busy) BehindOtherApps();
                else show.Back();
            }
            if (keyboard == null) return;
            if (keyboard.status == TouchScreenKeyboard.Status.Visible) return;
            if (keyboard.status == TouchScreenKeyboard.Status.Done) Rename(keyboard.text);
            keyboard = null;
        }

        void LateUpdate()
        {
            bool real = Pretend.x == 0;
            pen.Begin(Size.x, Size.y);
            var safe = Screen.safeArea;
            show.SafeLeft = real ? safe.xMin / pen.Scale : 0f;
            show.SafeRight = real ? (Screen.width - safe.xMax) / pen.Scale : 0f;
            float passed = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;     // a film's pictures take longer to make than to watch
            hand.Begin(passed);
            bool still = show.StartShown, garage = show.On == Show.Page.Garage;
            var paper = show.Open;
            show.Draw(passed);
            stage.Rolls = show.On != Show.Page.Start;
            easel.Show(pen);
            if (Debug.isDebugBuild && !Application.isEditor) Tell();
            if (garage && show.On != Show.Page.Garage) easel.Forget(Ink.Rims);
            if (still && !show.StartShown) easel.Forget(Ink.Start);
            if (paper == Show.Paper.Clothes && show.Open != paper) easel.Forget(Ink.Clothes);
        }

        string told = "";

        /// <summary>One line whenever a screen is there to be used, for the check that starts the finished app on a pretend phone (tools/phone_check.py).</summary>
        void Tell()
        {
            if (show.Busy) return;
            if (show.On == told_on && show.Open == told_paper && told.Length > 0) return;
            told_on = show.On;
            told_paper = show.Open;
            told = show.Open == Show.Paper.None ? show.On.ToString() : show.Open.ToString();
            string places = "";
            foreach (var p in show.Places) places += $" {p.name} {p.x * pen.Scale:0} {p.y * pen.Scale:0}";
            Debug.Log($"[Friendvale] Screen {told} is there after {Time.unscaledTime - began:0.0} s, {pen.PartCount} draws. Press{places}");
        }

        Show.Page told_on;
        Show.Paper told_paper;

        /// <summary>For tests: a thumb that taps a place, in design units from the upper left.</summary>
        public void Press(float x, float y)
        {
            press = new Vector2(x * pen.Scale, (pen.Tall - y) * pen.Scale);
            pressing = 3;
        }

        Vector2 press;
        int pressing;

        /// <summary>For tests and films: a thumb that stays on the screen from one frame to the next, until `down` is false. Design units from the upper left.</summary>
        public void Thumb(int which, float x, float y, bool down)
        {
            thumbs[which].At = new Vector2(x, y);
            thumbs[which].Down = down;
        }

        struct Held { public Vector2 At; public bool Down, Was; }
        readonly Held[] thumbs = new Held[3];

        /// <summary>For films: the size of the phone's screen to draw for, where there is no screen.</summary>
        internal static Vector2Int Pretend;
        internal static Vector2Int Size => Pretend.x > 0 ? Pretend : new Vector2Int(Screen.width, Screen.height);
        /// <summary>For films: lays what is on the screen over a finished picture.</summary>
        internal void Paint(RenderTexture over) => easel.Paint(over);

        void TakeThumbs()
        {
            // Fingers that lifted last frame go; the others keep the button they are on.
            int n = 0;
            for (int i = 0; i < hand.Count; i++) if (!hand.Fingers[i].Ended) hand.Fingers[n++] = hand.Fingers[i];
            hand.Count = n;
            for (int i = 0; i < n; i++) { hand.Fingers[i].Began = false; hand.Fingers[i].Ended = true; }    // unless it is still there
            var screen = Touchscreen.current;
            if (screen != null)
                foreach (var t in screen.touches)
                {
                    bool down = t.press.isPressed, came = t.press.wasPressedThisFrame, went = t.press.wasReleasedThisFrame;
                    if (down || came || went) Take(t.touchId.ReadValue(), t.position.ReadValue(), came, !down);
                }
            if (pressing > 0) { Take(-9, press, pressing == 3, pressing == 1); pressing--; }
            for (int i = 0; i < thumbs.Length; i++)
            {
                var t = thumbs[i];
                if (t.Down || t.Was) Take(-20 - i, new Vector2(t.At.x * pen.Scale, (pen.Tall - t.At.y) * pen.Scale), !t.Was, !t.Down);
                thumbs[i].Was = t.Down;
            }
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame || mouse.leftButton.wasReleasedThisFrame))
                Take(-7, mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame, !mouse.leftButton.isPressed);
        }

        void Take(int id, Vector2 pixels, bool came, bool went)
        {
            var at = new Vector2(pixels.x / pen.Scale, pen.Tall - pixels.y / pen.Scale);
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand.Fingers[i].Id != id) continue;
                hand.Fingers[i].At = at;
                hand.Fingers[i].Ended = went;
                return;
            }
            if (!came || hand.Count == Hand.Most) return;
            hand.Fingers[hand.Count++] = new Hand.Finger { Id = id, At = at, From = at, Began = true, Ended = went };
        }

        // ---------------------------------------------------------------- what the screens ask

        public float Loaded => start.Ready ? 1f : Mathf.Min(0.92f, start.streamer.LoadedCount / 9f * 0.62f + (Time.unscaledTime - began) * 0.05f);
        public void Go(View view)
        {
            if (view == View.Clothes) { easel.Prepare(Ink.Clothes); closet.Open(Mine); }     // starts from what they wear now
            if (view == View.Garage) easel.Prepare(Ink.Rims);
            stage.Go(view);
        }

        public bool ViewReady => stage.Ready && easel.Ready;
        public void MakeRoom(float share) => stage.MakeRoom(share);

        public string PlayerName => playerName;

        public void AskName()
        {
            if (keyboard != null || !TouchScreenKeyboard.isSupported) return;
            keyboard = TouchScreenKeyboard.Open(playerName, TouchScreenKeyboardType.Default, false, false, false, false, Language.Say("Your name"), Choices.LongestName);
        }

        void Rename(string typed)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char c in typed.Trim()) if (pen.CanWrite(c) && clean.Length < Choices.LongestName) clean.Append(c);
            if (clean.Length == 0) return;
            Choices.Name = playerName = clean.ToString();
        }

        static Look Mine => PlayerBody.Current != null && PlayerBody.Current.Person != null && PlayerBody.Current.Person.Look.Head != null
            ? PlayerBody.Current.Person.Look : new Look("m", "m03", "red_henley", "indigo_jeans");

        int IGame.Choices(int kind) => closet.Things(kind).Length;
        public int Chosen(int kind) => closet.Chosen(kind);

        public void Choose(int kind, int which)
        {
            var look = closet.Choose(kind, which);
            if (PlayerBody.Current != null) PlayerBody.Current.Choose(look);
            stage.Wear(look);
        }

        public bool ClothesPicture(int kind, int which, out float u0, out float v0, out float u1, out float v1)
        {
            var p = closet.Picture(kind, which);
            u0 = v0 = u1 = v1 = 0f;
            if (p == null) return false;
            u0 = p.u0; v0 = p.v0; u1 = p.u1; v1 = p.v1;
            return true;
        }

        public int Tongue { get => Choices.Tongue; set => Choices.Tongue = value; }
        public int Quality { get => Choices.Quality; set => Choices.Quality = value; }
        public int Frames { get => Choices.Frames; set => Choices.Frames = value; }
        public float LookSpeed { get => Choices.Look; set => Choices.Look = value; }

        public float CameraFar { get => Choices.Camera; set => Choices.Camera = value; }
        public float Loudness { get => Choices.Sound; set => Choices.Sound = value; }
        public float MusicLoudness { get => Choices.Music; set => Choices.Music = value; }

        public MapData Map => MapLayout.Current;

        public Vector3 Player
        {
            get
            {
                var t = start.player.transform;
                return new Vector3(t.position.x, t.position.z, t.eulerAngles.y);
            }
        }

        public bool Walking => start.player.Walking;
        public Vector2 StickCentre => start.player.StickCentre;
        public Vector2 StickMove => start.player.StickMove;
        public bool JumpHeld => start.player.JumpHeld;
        public bool HitHeld => start.player.HitHeld;
        public bool Crouching => start.player.Crouching;
        float IGame.Health => People.PlayerHealth.Current != null ? People.PlayerHealth.Current.Health.Value : 1f;
        float IGame.SinceHurt => People.PlayerHealth.Current != null ? People.PlayerHealth.Current.Health.Quiet : 1000f;
        float IGame.Faint => Mathf.Max(People.PlayerHealth.Current != null ? People.PlayerHealth.Current.Dark : 0f, Places.Places.Current != null ? Places.Places.Current.Dark : 0f);
        IWorkshop IGame.Workshop => Places.Places.Current != null ? Places.Places.Current.Garage : null;
        ITogether IGame.Together => Together.Link;

        public bool OnScreen(Vector3 place, out Vector2 at)
        {
            if (cam == null) cam = Camera.main;
            at = Vector2.zero;
            if (cam == null || (place - cam.transform.position).sqrMagnitude > 60f * 60f) return false;
            var p = cam.WorldToViewportPoint(place);
            if (p.z < 0.5f || p.x < 0f || p.x > 1f || p.y < 0f || p.y > 1f) return false;
            at = new Vector2(p.x * Screen.width, p.y * Screen.height);
            return true;
        }

        const string Pages = "https://softora.cc/friendvale/";
        public void OpenPage(string page) => Application.OpenURL(Pages + page);

        public void Send(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var intentClass = new AndroidJavaClass("android.content.Intent");
            using var intent = new AndroidJavaObject("android.content.Intent", intentClass.GetStatic<string>("ACTION_SEND"));
            intent.Call<AndroidJavaObject>("setType", "text/plain")?.Dispose();
            intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text)?.Dispose();
            using var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Friendvale");
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("startActivity", chooser);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }
    }
}
