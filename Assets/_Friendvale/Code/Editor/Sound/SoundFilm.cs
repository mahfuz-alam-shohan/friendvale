using System.Globalization;
using System.IO;
using System.Text;
using Friendvale.People;
using Friendvale.Sound;
using Friendvale.World;
using Friendvale.World.Map;
using UnityEngine;

namespace Friendvale.EditorTools
{
    /// <summary>
    /// A walk down Garden Street in the morning, for a clip with sound: single pictures "walk-0000.jpg", and "walk-sound.txt" with
    /// what the game's own sound code asks of every voice, picture by picture. The build server has no loudspeaker, so
    /// tools/sound/film.py mixes the same files by that list. `menu` is how many pictures of the start and menu come before the walk.
    /// </summary>
    static class SoundFilm
    {
        const float Each = 1f / 30f, Pace = 1.45f;

        public static void Walk(Camera cam, int menu, int walk, int w, int h, bool draw = true)
        {
            var c = CultureInfo.InvariantCulture;
            var log = new StringBuilder();
            var town = Object.FindFirstObjectByType<TownFar>();
            var sky = Object.FindFirstObjectByType<SkyMood>();
            var stage = new GameObject("Sound of the film") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<SoundStage>();
            var person = new GameObject("Somebody who walks") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Person>();
            var from = new Vector3(995f, 0f, 1088.25f);
            const float turn = 270f;
            int picture = 0;
            Random.InitState(11);
            Deck.AtOnce = true;
            SoundStage.Started = (s, clip, loud) => log.AppendFormat(c, "start;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, System.Array.IndexOf(stage.GetComponents<AudioSource>(), s), clip.name, loud * s.volume, s.panStereo, s.pitch);
            SunPictures.Begin(cam, Object.FindFirstObjectByType<TreeField>(), Object.FindFirstObjectByType<GrassField>(), town);
            try
            {
                stage.Open();
                var steps = new Steps(stage);        // the stage's own look for the player, who isn't here
                void Hear(bool inMenu)
                {
                    stage.Step(Each, inMenu);
                    var voices = stage.GetComponents<AudioSource>();
                    for (int v = 0; v < voices.Length; v++)
                        if (voices[v].volume > 0f && voices[v].clip != null)
                            log.AppendFormat(c, "voice;{0};{1};{2};{3:0.0000};{4:0.000};{5:0.000}\n", picture, v, voices[v].clip.name, voices[v].volume, voices[v].panStereo, voices[v].pitch);
                    picture++;
                }
                sky.SetTime(TimeOfDay.Evening, true);
                for (int i = 0; i < menu; i++) Hear(true);

                sky.SetTime(TimeOfDay.Morning, true);
                cam.fieldOfView = 58f;
                cam.transform.position = from + new Vector3(5.4f, 2.2f, 0f);
                town.LookAll(cam.transform.position);
                PeoplePictures.FindGround(from + Vector3.left * walk * Each * Pace * 0.5f, walk * Each * Pace * 0.5f + 5f);
                person.Main = true;
                person.Wear(new Look("m", "m03", "red_henley", "indigo_jeans"));
                PeoplePictures.Bring(person, from, turn, Pace, false);
                for (int i = 0; i < walk; i++)
                {
                    var at = from + Vector3.left * (Pace * Each * (i + 1));
                    at.y = PeoplePictures.Ground(at);
                    person.Move(at, turn, true, 0f, false);
                    // As the game's camera: behind, a little above, turning very slowly.
                    float round = turn + 7f * Mathf.Sin(i * Each * 0.35f);
                    var way = Quaternion.Euler(9f, round, 0f);
                    cam.transform.SetPositionAndRotation(at + Vector3.up * 1.45f - way * Vector3.forward * 5f, way);
                    steps.Step(person.Mover, false, false);
                    Hear(false);
                    if (i == 0) stage.Tunes.Soon(3f);      // sooner than in the game, so that a short clip has it
                    if (!draw) continue;
                    EveningPictures.Wind(i * Each);        // or the leaves jump from picture to picture
                    var tex = SunPictures.Draw(w, h, cam.transform.position);
                    File.WriteAllBytes(Path.Combine(ProjectSetup.OutputDir, $"walk-{i:0000}.jpg"), tex.EncodeToJPG(93));
                    Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                File.WriteAllText(Path.Combine(ProjectSetup.OutputDir, "walk-sound.txt"), log.ToString());
                SoundStage.Started = null;
                Deck.AtOnce = false;
                SunPictures.End();
                EveningPictures.WindFree();
                Object.DestroyImmediate(stage.gameObject);
                Object.DestroyImmediate(person.gameObject);
            }
        }
    }
}
