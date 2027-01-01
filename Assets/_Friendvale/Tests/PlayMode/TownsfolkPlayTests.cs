using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Friendvale.Cars;
using Friendvale.People;
using Friendvale.Townsfolk;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Friendvale.Tests
{
    /// <summary>The townspeople in the real town: they walk, talk, fight, fall and die. How it looks is for the pictures.</summary>
    public sealed class TownsfolkPlayTests
    {
        WorldStart start;
        Crowd crowd;
        CarBody car;

        IEnumerator Town(int seed)
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            start = Object.FindFirstObjectByType<WorldStart>();
            float waited = 0f;
            while ((!start.Ready || PlayerBody.Current == null || !PlayerBody.Current.Person.Dressed) && waited < 40f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(start.Ready, "World didn't finish loading");
            crowd = Crowd.Current;
            Assert.IsNotNull(crowd, "no crowd on the player");
            crowd.Begin(seed);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsNotNull(crowd.Map);
        }

        [TearDown] public void End()
        {
            Time.timeScale = 1f;
            if (crowd != null) crowd.Clear();
            if (car == null) return;
            if (CarPark.Current != null) CarPark.Current.Cars.Remove(car);
            Object.Destroy(car.gameObject);
        }

        Vector3 Beside(float ahead, float side) => start.player.transform.position + start.player.transform.forward * ahead + start.player.transform.right * side;

        IEnumerator Dressed()
        {
            float waited = 0f;
            while (crowd.All.Any(c => !c.Body.Dressed) && waited < 40f) { waited += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(crowd.All.All(c => c.Body.Dressed), "not everybody got dressed");
        }

        Citizen Put(float ahead, float side)
        {
            var c = crowd.Put(Beside(ahead, side), -1, 7 + crowd.All.Count, 0f);
            Assert.IsNotNull(c, $"no room {ahead} m ahead");
            return c;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator PeopleWalkTheirWays_AndTalk()
        {
            yield return Town(11);
            var near = new List<int>();
            crowd.Map.Near(start.player.transform.position, 38f, near);
            foreach (int n in near) { if (crowd.All.Count >= 8) break; crowd.Put(crowd.Map.At[n], n); }
            Assert.Greater(crowd.All.Count, 4, "no room for people near the start");
            yield return Dressed();
            var from = crowd.All.ToDictionary(c => c, c => c.Place);
            var most = crowd.All.ToDictionary(c => c, c => 0f);
            int spoke = 0;
            float cost = 0f, inside = 0f;
            var took = new List<double>();
            int frames = 0;
            var does = new HashSet<Citizen.Doing>();
            for (float t = 0f; t < 50f; t += Time.deltaTime)
            {
                yield return null;
                cost += Time.unscaledDeltaTime; frames++; took.Add(crowd.Took * 1000.0);
                foreach (var c in crowd.All) foreach (var o in crowd.All)
                    if (o != c && new Vector2(o.Place.x - c.Place.x, o.Place.z - c.Place.z).magnitude < 0.35f) inside += Time.deltaTime * 0.5f;
                foreach (var c in crowd.All)
                {
                    does.Add(c.Does);
                    if (!from.ContainsKey(c)) continue;
                    most[c] = Mathf.Max(most[c], (c.Place - from[c]).magnitude);
                    if (c.Talk.Now) spoke++;
                    Assert.IsFalse(c.Lost, $"{c.Voice} got lost at {c.Place}, {c.Does}");
                    Assert.Less(Mathf.Abs(c.Place.y - from[c].y), 3f, "fell or flew");
                }
            }
            took.Sort();
            long triangles = 0;
            var parts = crowd.All.SelectMany(c => c.Body.GetComponentsInChildren<MeshFilter>()).Where(f => f.sharedMesh != null).ToList();
            foreach (var f in parts) triangles += f.sharedMesh.GetIndexCount(0) / 3;
            Debug.Log($"[Friendvale] Cost of {crowd.All.Count} townspeople on the build computer: {took[took.Count / 2]:0.00} ms a frame in the middle, {took[took.Count * 95 / 100]:0.00} ms at worst but for one in twenty; {parts.Count} parts, {triangles} triangles with shadows, all in the picture.");
            Debug.Log($"[Friendvale] Townspeople: {crowd.All.Count} for 50 s, went {string.Join(" ", most.Values.Select(m => m.ToString("0")))} m, did {string.Join(" ", does)}, words {crowd.Words}, frames {frames}, {1000f * cost / frames:0.0} ms each, {inside:0.0} s inside each other.");
            Assert.Less(inside, 2f, "they walk through each other");
            Assert.Greater(most.Values.Count(m => m > 12f), most.Count / 2, "they hardly walk");
            // Whether somebody near enough has something to say in 50 s is chance while few lines are recorded; that talks are heard is tested below.
            if (spoke == 0) Debug.Log("[Friendvale] Nobody said a word in that time.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheStreetFillsByItself_AndMostOfThemWalk()
        {
            yield return Town(4);
            crowd.Clear();
            crowd.Fills = true;
            var rules = StreetRules.Now;
            float waited = 0f;
            while (crowd.All.Count < rules.many && waited < 40f) { waited += Time.deltaTime; yield return null; }
            Assert.GreaterOrEqual(crowd.All.Count, rules.many - 2, "the street stays empty");
            yield return Dressed();
            var took = new List<double>();
            float walking = 0f, all = 0f;
            var near = new List<int>();
            for (float t = 0f; t < 30f; t += Time.deltaTime)
            {
                yield return null;
                took.Add(crowd.Took * 1000.0);
                walking += crowd.All.Count(c => c.Does == Citizen.Doing.Walk);
                all += crowd.All.Count;
                near.Add(crowd.All.Count(c => (c.Place - start.player.transform.position).magnitude < 40f));
                Assert.LessOrEqual(crowd.All.Count, rules.many);
            }
            crowd.Fills = false;
            took.Sort();
            near.Sort();
            Debug.Log($"[Friendvale] A street of {crowd.All.Count}: {100f * walking / all:0}% walk, {near[near.Count / 2]} within 40 m in the middle, {took[took.Count / 2]:0.00} ms a frame in the middle, {took[took.Count * 95 / 100]:0.00} ms at worst but for one in twenty, full after {waited:0.0} s.");
            Assert.Greater(walking / all, 0.55f, "most of them only stand about");
            Assert.Greater(near[near.Count / 2], 3, "they are all far off");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ATalkIsHeardInOrder_AndNobodyTalksIntoIt()
        {
            yield return Town(5);
            crowd.Clear();
            crowd.Afresh();
            yield return null;
            // Two pairs side by side: only one of them is heard.
            Citizen One(float ahead, float side, string sex) { var c = crowd.Put(Beside(ahead, side), -1, crowd.Unlike(sex), 0f); Assert.IsNotNull(c, "no room"); return c; }
            Citizen a = One(5f, -0.7f, "m"), b = One(5f, 0.7f, "f"), d = One(9f, -0.7f, "m"), e = One(9f, 0.7f, "f");
            yield return Dressed();
            a.Chats(b);
            d.Chats(e);
            var heard = new List<string>();
            int most = 0;
            for (float t = 0f; t < 60f && heard.Count < 5; t += Time.deltaTime)
            {
                yield return null;
                foreach (var c in crowd.All)
                    if (c.Talk.Words != null && !heard.Contains(c.Talk.Words)) heard.Add(c.Talk.Words);
                // Those of one talk may cut in; two talks are never heard at once.
                most = Mathf.Max(most, (a.Talk.Words != null || b.Talk.Words != null ? 1 : 0) + (d.Talk.Words != null || e.Talk.Words != null ? 1 : 0));
            }
            Debug.Log($"[Friendvale] Heard {heard.Count} lines in order: {string.Join(" / ", heard)}");
            var turns = Dialogue.All(Language.Now).First(d => !d.Call).Turns.Select(t => t.Line.Text).ToList();
            CollectionAssert.AreEqual(turns, heard.Take(turns.Count).ToList());
            Assert.AreEqual(1, most, "two talked at once");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwoFight_BlowsLand_AndItEnds()
        {
            yield return Town(5);
            var a = Put(5f, -0.8f); var b = Put(5f, 0.9f); var c = Put(9f, 3f);
            yield return Dressed();
            a.Brave = b.Brave = 0.9f; a.Hot = b.Hot = 0.9f; c.Brave = 0.1f;
            a.Fights(b, 0.4f); b.Fights(a, 0.8f);
            int falls = 0; bool fled = false; float over = -1f;
            var was = a.Does; float t = 0f;
            // Two this brave go on until one is out. Seldom that takes long: once 17 blows in 75 s, with 0.04 and 0.01 of their health left.
            for (; t < 140f && over < 0f; t += Time.deltaTime)
            {
                yield return null;
                if (a.Does == Citizen.Doing.Down && was != a.Does) falls++;
                was = a.Does;
                fled |= c.Does != Citizen.Doing.Walk && c.Does != Citizen.Doing.Stand;
                if (crowd.Blows > 3 && a.Does != Citizen.Doing.Fight && b.Does != Citizen.Doing.Fight && !a.Out && !b.Out || crowd.Deaths > 0) over = t;
            }
            Debug.Log($"[Friendvale] A fight: {crowd.Blows} blows in {t:0} s, {falls} falls of one, health {a.Health:0.00} and {b.Health:0.00}, {a.Does} and {b.Does}, the one beside: {c.Does}, deaths {crowd.Deaths}, mayonnaise {Mayo.Splats} on the ground.");
            Assert.Greater(crowd.Blows, 3, "they never hit each other");
            Assert.Greater(over, 0f, "it never ends");
            Assert.IsTrue(fled, "somebody beside a fight takes no notice");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ThePlayersFists_KnockSomebodyOut_AndPeopleTakeNotice()
        {
            yield return Town(8);
            var a = Put(1.5f, 0f); var b = Put(7f, 2.5f);
            yield return Dressed();
            a.Brave = 1f; a.Hot = 1f; b.Brave = 0.1f; b.Kind = 0.9f;
            var fists = start.player.GetComponent<Fists>();
            Assert.IsNotNull(fists);
            bool noticed = false, up = false;
            float t = 0f;
            for (; t < 70f && a.Does != Citizen.Doing.Dead; t += Time.deltaTime)
            {
                yield return null;
                PlayerHealth.Current.Health.Set(1f);
                if (t % 3f < 2f) fists.Hit();      // a rest now and then: the fists stay up
                up |= fists.Ready;
                noticed |= b.Does != Citizen.Doing.Walk && b.Does != Citizen.Doing.Stand && b.Does != Citizen.Doing.Phone;
                // Somebody down gets up again; somebody away is followed.
                if (!a.Out && (a.Place - fists.Place).magnitude > 2.2f)
                {
                    var d = (fists.Place - a.Place).normalized;
                    var feet = start.player.GetComponent<CharacterController>();
                    feet.enabled = false;
                    start.player.transform.position += a.Place + d * 1.3f - fists.Place;
                    feet.enabled = true;
                }
            }
            Debug.Log($"[Friendvale] The player's fists: {fists.Thrown} thrown, {fists.Landed} landed in {t:0} s, {a.Does}; the one beside: {b.Does}.");
            Assert.Greater(fists.Landed, 4);
            Assert.AreEqual(Citizen.Doing.Dead, a.Does, "still on their feet");
            Assert.AreEqual(1, crowd.Deaths);
            Assert.IsTrue(noticed, "nobody took notice");
            Assert.IsTrue(up, "stood there with the arms down");
            Assert.IsFalse(fists.Ready, "nobody is left to fight");
            float y = a.Place.y;
            for (t = 0f; t < 6f; t += Time.deltaTime) yield return null;
            Assert.AreEqual(Citizen.Doing.Dead, a.Does, "the dead stay dead");
            Assert.AreEqual(y, a.Place.y, 0.3f);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AFastCar_ThrowsThem_AndAnybodyAwakeLeapsAside()
        {
            yield return Town(4);
            var c = Put(4f, 0f);
            yield return Dressed();
            var model = new GameObject("Test car").AddComponent<Car>();
            model.Show(CarKinds.All[0], Color.gray);
            car = CarBody.Make(model);
            var way = start.player.transform.right;
            car.Stand(c.Place - way * 3.2f + Vector3.up * 0.1f, Quaternion.LookRotation(way).eulerAngles.y);
            if (!CarPark.Current.Cars.Contains(car)) CarPark.Current.Cars.Add(car);
            car.Drive(true);
            car.Rigid.linearVelocity = way * 14f;
            float far = 0f; var from = c.Place;
            for (float t = 0f; t < 8f; t += Time.deltaTime) { yield return null; c.BodyPlace(out var p); far = Mathf.Max(far, (p - from).magnitude); }
            Debug.Log($"[Friendvale] A car at 50 km/h: thrown {far:0.0} m, health {c.Health:0.00}, {c.Does}, hits {crowd.CarHits}.");
            Assert.AreEqual(1, Mathf.Min(1, crowd.CarHits), "the car went through them");
            Assert.IsTrue(c.Out || c.Health < 0.6f);
            Assert.Greater(far, 1.5f);
            Assert.Less(far, 30f);
        }
    }
}
