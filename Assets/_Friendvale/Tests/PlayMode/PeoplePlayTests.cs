using System.Collections;
using Friendvale.People;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    public sealed class PeoplePlayTests
    {
        [UnityTest]
        public IEnumerator ThePlayerGetsARealBody()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindAnyObjectByType<WorldStart>();
            float waited = 0f;
            while ((!start.Ready || PlayerBody.Current == null || !PlayerBody.Current.Person.Dressed) && waited < 40f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(PlayerBody.Current, "no body was added");
            var person = PlayerBody.Current.Person;
            Assert.IsTrue(person.Dressed, "not dressed in 40 s");
            for (int i = 0; i < 30; i++) yield return null;

            foreach (var r in start.player.GetComponentsInChildren<MeshRenderer>()) Assert.IsFalse(r.enabled, "the test shape still shows");
            var feet = person.transform.position;
            Assert.AreEqual(start.player.transform.position.x, feet.x, 0.1f);
            Assert.AreEqual(start.player.transform.position.y, feet.y, 0.25f);

            // A small crowd walks about without errors and stays on the ground.
            var crowd = start.player.GetComponent<TestPeople>();
            Assert.IsNotNull(crowd);
            crowd.Bring(8);
            int dressed = 0;
            waited = 0f;
            while (dressed < 9 && waited < 40f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
                dressed = 0;
                foreach (var p in Object.FindObjectsByType<Person>(FindObjectsSortMode.None))
                {
                    if (p.Dressed) dressed++;
                    Assert.Less(Mathf.Abs(p.transform.position.y - feet.y), 4f, p.name + " fell or flew");
                }
            }
            Assert.AreEqual(9, dressed, "not everybody got dressed");
            crowd.Bring(0);
            // Somebody who leaves while getting dressed must not keep everybody else waiting.
            crowd.Bring(4);
            yield return null;
            crowd.Bring(0);

            PlayerBody.Current.Choose(new Look("f", "f01", "green_tee", "sky_jeans"));
            waited = 0f;
            while (person.Mover.Skeleton != Wardrobe.Skeleton("f") && waited < 20f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.AreSame(Wardrobe.Skeleton("f"), person.Mover.Skeleton, "the new look never came");
            PlayerPrefs.DeleteKey("people.look");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ThePlayerClimbsAndCrouches()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            var start = Object.FindAnyObjectByType<WorldStart>();
            float waited = 0f;
            while ((!start.Ready || PlayerBody.Current == null || !PlayerBody.Current.Person.Dressed) && waited < 40f) { waited += Time.unscaledDeltaTime; yield return null; }
            var player = start.player;
            var me = player.GetComponent<CharacterController>();
            var mover = PlayerBody.Current.Person.Mover;

            // A little test yard high above the town: a floor, a wall of 1.2 m, a low roof and a ladder.
            var at = player.transform.position + Vector3.up * 60f;
            var yard = new GameObject("Yard");
            GameObject Box(string name, Vector3 middle, Vector3 size)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = name;
                b.transform.parent = yard.transform;
                b.transform.position = at + middle;
                b.transform.localScale = size;
                return b;
            }
            Box("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f));
            Box("Wall", new Vector3(0f, 0.6f, 3f), new Vector3(3f, 1.2f, 2f));
            Box("Roof", new Vector3(-6f, 1.7f, 0f), new Vector3(3f, 0.4f, 3f));
            Box("Tower", new Vector3(6f, 1.5f, 3f), new Vector3(3f, 3f, 2f));
            var ladder = new GameObject("Ladder").AddComponent<Ladder>();
            ladder.transform.parent = yard.transform;
            ladder.transform.position = at + new Vector3(6f, 0f, 1.95f);
            Physics.SyncTransforms();

            void Put(float x, float z)
            {
                me.enabled = false;
                player.transform.SetPositionAndRotation(at + new Vector3(x, 0.1f, z), Quaternion.identity);
                me.enabled = true;
                player.Face(0f);
            }
            player.Led = true;
            player.LedMove = Vector2.zero;

            Put(0f, 1.4f);
            for (int i = 0; i < 40; i++) yield return null;
            player.Jump();
            waited = 0f;
            while (!player.Held && waited < 2f) { waited += Time.deltaTime; yield return null; }
            Assert.IsTrue(player.Held, "the wall was not climbed");
            while (player.Held && waited < 8f) { waited += Time.deltaTime; yield return null; }
            Assert.IsFalse(player.Held, "the climb never ended");
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual(at.y + 1.2f, player.transform.position.y, 0.15f, "not standing on the wall");
            Assert.IsNull(mover.Story);

            Put(-3.5f, 0f);
            for (int i = 0; i < 20; i++) yield return null;
            player.Crouching = true;
            player.LedMove = new Vector2(-1f, 0f);
            waited = 0f;
            while (player.transform.position.x > at.x - 6f && waited < 10f) { waited += Time.deltaTime; yield return null; }
            player.LedMove = Vector2.zero;
            Assert.LessOrEqual(player.transform.position.x, at.x - 6f, "did not fit under the roof");
            player.Crouching = false;
            Assert.IsTrue(player.Crouching, "stood up into the roof");

            Put(6f, 1.4f);
            player.Crouching = false;
            Assert.IsFalse(player.Crouching);
            for (int i = 0; i < 20; i++) yield return null;
            player.Jump();
            player.LedMove = new Vector2(0f, 1f);
            waited = 0f;
            while (!player.Held && waited < 2f) { waited += Time.deltaTime; yield return null; }
            Assert.IsTrue(player.Held, "did not step onto the ladder");
            while (player.Held && waited < 15f) { waited += Time.deltaTime; yield return null; }
            player.LedMove = Vector2.zero;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual(at.y + 3f, player.transform.position.y, 0.2f, "not on top of the tower");

            player.Led = false;
            Object.Destroy(yard);
        }
    }
}
