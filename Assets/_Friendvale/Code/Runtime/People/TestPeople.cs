using System.Collections.Generic;
using UnityEngine;

namespace Friendvale.People
{
    /// <summary>
    /// Only in test builds: a button that changes the player's clothes, and one that brings people who walk, run, jump and sit about
    /// near the player, to look at them and to see what they cost. Goes when the real screens and townspeople are made.
    /// </summary>
    public sealed class TestPeople : MonoBehaviour
    {
        sealed class Walker
        {
            public Person person;
            public CharacterController body;
            public Vector2 going;
            public float turn, speed, left, fall, ready = -1f;
            public bool crouch;
        }

        static readonly int[] Counts = { 0, 4, 8, 12 };
        readonly List<Walker> walkers = new List<Walker>();
        PlayerController player;
        SpeedTest test;
        GUIStyle button;
        int step, clothes;
        Vector3 middle;

        void Awake()
        {
            if (!Debug.isDebugBuild) { Destroy(this); return; }
            player = GetComponent<PlayerController>();
        }

        void OnDestroy() => Bring(0);

        /// <summary>That many people near the player, each in clothes of their own.</summary>
        public void Bring(int count)
        {
            while (walkers.Count > count)
            {
                var last = walkers[walkers.Count - 1];
                walkers.RemoveAt(walkers.Count - 1);
                if (last.person != null) Destroy(last.person.gameObject);
                if (last.body != null) Destroy(last.body.gameObject);
            }
            if (count > 0) middle = transform.position;
            while (walkers.Count < count)
            {
                int n = walkers.Count + 1;
                float round = n * 2.4f, far = 2.5f + n * 0.55f;
                var at = middle + new Vector3(Mathf.Sin(round) * far, 1f, Mathf.Cos(round) * far);
                var w = new Walker { turn = Random.value * 360f };
                var body = new GameObject("Test person " + n) { layer = gameObject.layer };
                body.transform.position = at;
                w.body = body.AddComponent<CharacterController>();
                w.body.height = 1.75f;
                w.body.radius = 0.28f;
                w.body.center = new Vector3(0f, 0.875f, 0f);
                w.body.stepOffset = 0.4f;
                w.person = new GameObject("Person").AddComponent<Person>();
                w.person.Wear(Wardrobe.Catalog.FromNumber(n));
                walkers.Add(w);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var w in walkers)
            {
                w.left -= dt;
                var from = w.body.transform.position;
                if (w.left <= 0f)
                {
                    // Something else to do every few seconds; back towards the middle when far away.
                    w.left = Random.Range(2.5f, 7f);
                    float what = Random.value;
                    w.speed = what < 0.3f ? 0f : what < 0.8f ? Random.Range(1.1f, 1.7f) : Random.Range(3.2f, 4.8f);
                    w.crouch = what > 0.72f && what < 0.8f;
                    var home = middle - from;
                    home.y = 0f;
                    w.turn = home.magnitude > 9f ? Mathf.Atan2(home.x, home.z) * Mathf.Rad2Deg + Random.Range(-40f, 40f) : Random.value * 360f;
                    if (w.speed > 3f && Random.value < 0.6f || Random.value < 0.08f)
                    {
                        w.ready = w.speed > 2f ? Mover.ReadyTimeRunning : Mover.ReadyTime;
                        if (w.person.Mover != null) w.person.Mover.GetReady(w.ready);
                    }
                }
                float speed = w.crouch ? 1f : w.speed;
                var way = Quaternion.Euler(0f, w.turn, 0f) * Vector3.forward * speed;
                w.going = Vector2.MoveTowards(w.going, new Vector2(way.x, way.z), 9f * dt);
                w.fall = w.body.isGrounded && w.fall <= 0f ? -3f : w.fall - 12.5f * dt;
                if (w.ready >= 0f) { w.ready -= dt; if (w.ready < 0f) w.fall = 3.4f; }
                var hit = w.body.Move(new Vector3(w.going.x, w.fall, w.going.y) * dt);
                if ((hit & CollisionFlags.Sides) != 0) { w.turn += 140f * dt; }
                if (from.y < middle.y - 20f) { w.body.enabled = false; w.body.transform.position = middle + Vector3.up; w.body.enabled = true; w.fall = 0f; }
                bool on = w.body.isGrounded && w.fall <= 0f;
                float facing = w.going.sqrMagnitude > 0.04f ? Mathf.MoveTowardsAngle(w.body.transform.eulerAngles.y, Mathf.Atan2(w.going.x, w.going.y) * Mathf.Rad2Deg, 420f * dt) : w.body.transform.eulerAngles.y;
                w.body.transform.rotation = Quaternion.Euler(0f, facing, 0f);
                w.person.Crouching = w.crouch;
                w.person.Move(w.body.transform.position - Vector3.up * w.body.skinWidth, facing, on, on ? 0f : w.fall, false);
            }
        }

        void OnGUI()
        {
            if (player == null || player.Led || !player.HasCamera || !Screens.Walks) return;
            if (test == null) test = FindAnyObjectByType<SpeedTest>();
            if (test != null && test.Showing) return;
            // One row below the test buttons of FrameTimer.
            int font = Mathf.Max(14, Screen.height / 40);
            button ??= new GUIStyle(GUI.skin.button) { fontSize = font };
            var safe = Screen.safeArea;
            float left = Mathf.Max(safe.xMin + 8f, Screen.height * 0.05f, Screens.TestLeft), top = Mathf.Max(Screen.height - safe.yMax + 8f, Screen.height * 0.035f);
            float h = Mathf.Min(font * 2.2f, (Screen.width - left - Screens.TestRight) / 16.9f), y = top + 8f + font * 3f + h * 1.2f;
            if (GUI.Button(new Rect(left, y, h * 4f, h), "Clothes", button) && PlayerBody.Current != null)
                PlayerBody.Current.Choose(Wardrobe.Catalog.FromNumber(++clothes));
            if (GUI.Button(new Rect(left + h * 4.3f, y, h * 4f, h), "People: " + walkers.Count, button))
            {
                step = (step + 1) % Counts.Length;
                Bring(Counts[step]);
            }
        }
    }
}
