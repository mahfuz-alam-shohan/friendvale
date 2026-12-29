using UnityEngine;
using UnityEngine.SceneManagement;

namespace Friendvale.People
{
    /// <summary>
    /// Gives the player a real body in place of the plain test shape. Added by itself when a scene with a player starts.
    /// The chosen look is kept on the phone.
    /// </summary>
    [DefaultExecutionOrder(50)]     // after the player has moved
    public sealed class PlayerBody : MonoBehaviour
    {
        const string Saved = "people.look";

        public static PlayerBody Current { get; private set; }

        public Person Person { get; private set; }
        /// <summary>Set to sit down on something 0.45 m high right behind the player, clear to stand up.</summary>
        public bool Sitting;

        public bool InTheAir => player != null && !player.OnGround;

        PlayerController player;
        CharacterController body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (Current != null || mode != LoadSceneMode.Single) return;   // map cells come and go beside the world
            var player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player != null) player.gameObject.AddComponent<PlayerBody>();
        }

        void Awake()
        {
            Current = this;
            player = GetComponent<PlayerController>();
            body = GetComponent<CharacterController>();
            var person = new GameObject("Player's person");
            DontDestroyOnLoad(person);
            Person = person.AddComponent<Person>();
            Person.Main = true;
            var look = Look.Read(PlayerPrefs.GetString(Saved, ""));
            Person.Wear(look.Head == null ? new Look("m", "m03", "red_henley", "indigo_jeans") : look);
            if (GetComponent<JumpButton>() == null) gameObject.AddComponent<JumpButton>().player = player;
        }

        void OnDestroy()
        {
            if (Person != null) Destroy(Person.gameObject);
            if (Current == this) Current = null;
        }

        /// <summary>Changes what the player looks like and remembers it.</summary>
        public void Choose(Look look)
        {
            Person.Wear(look);
            PlayerPrefs.SetString(Saved, Person.Look.ToString());
        }

        void Update()
        {
            if (Person.Dressed) Plain(false);
            if (player.GettingReady && Person.Mover != null) Person.Mover.GetReady(player.ReadySeconds);
            // The capsule floats its skin's width above the ground.
            var place = transform.position + body.center - Vector3.up * (body.height * 0.5f + body.skinWidth);
            Person.Move(place, transform.eulerAngles.y, player.OnGround, player.Rise, Sitting);
            // With the camera pushed right up to the player there is nothing good to see of them.
            if (Person.Dressed && player.cameraTransform != null)
            {
                Person.Hidden = player.CameraReach < (Person.Hidden ? 1f : 0.85f);
            }
        }

        bool plain = true;

        /// <summary>The test shape shows until the real body is ready.</summary>
        void Plain(bool on)
        {
            if (plain == on) return;
            plain = on;
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = on;
        }
    }
}
