using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The generated enemies in the real game: loads ClosingCrew.unity, starts a work day, fires the night events and
    /// checks that every event enemy is a generated prefab body (Enemy Generator Pipeline) driven by the prototype
    /// Enemy brain, that hordes move and fight, and that nothing logs an error. Saves a capture of the night.
    /// </summary>
    public class EnemyEventTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        const float Timeout = 240f;

        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(4321);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("ClosingCrew", LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            // Leave no game world behind (store geometry, camera rig, enemies, NavMesh): later fixtures build their own.
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            UnityEngine.AI.NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
        }

        static IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > Timeout) Assert.Fail("Timed out waiting for: " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator NightEvents_SpawnTheGeneratedEnemies_WhichHuntAndFight()
        {
            Assert.IsNotNull(Gm, "Bootstrap did not create the GameManager");
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            Assert.AreEqual(GameState.Playing, Gm.State);
            for (int i = 0; i < Gm.Crew.Count; i++) Gm.Crew[i].health.invulnerable = true; // keep the day going
            if (Gm.Store != null) Gm.Store.health = 1e6f;
            Assert.IsNotNull(Gm.Director, "No EventDirector");

            foreach (NightEvent e in new[] { NightEvent.ZombieOutbreak, NightEvent.PanickedMob, NightEvent.RivalStore, NightEvent.Mist, NightEvent.AlienInvasion })
                if (!Gm.Director.active.Contains(e)) Gm.Director.Trigger(e);
            Time.timeScale = 4f;
            yield return WaitUntil(() => Enemy.All.Count >= 25, "25 event enemies");

            Dictionary<Enemy, Vector3> start = new Dictionary<Enemy, Vector3>();
            HashSet<EnemyType> types = new HashSet<EnemyType>();
            foreach (Enemy e in Enemy.All)
            {
                Assert.IsNotNull(e.Body, e.name + " is a primitive prototype enemy, not a generated prefab");
                Assert.AreEqual(EnemyController.ControlMode.Puppet, e.Body.mode);
                Assert.IsEmpty(e.GetComponentsInChildren<CrewMemberInput>(true), e.name);
                start[e] = e.transform.position;
                types.Add(e.Body.enemyType);
            }
            Assert.IsTrue(types.Contains(EnemyType.Zombie), "no zombies from the outbreak");
            Assert.IsTrue(types.Contains(EnemyType.Human), "no humans from the mob / rivals");
            Assert.IsTrue(types.Contains(EnemyType.TentacleBeast), "no beasts from the mist");

            bool walked = false, attacked = false;
            float until = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < until && !(walked && attacked))
            {
                foreach (Enemy e in Enemy.All)
                {
                    if (e == null || e.Body == null) continue;
                    if (e.Body.State == EnemyController.EnemyState.Walk) walked = true;
                    if (e.Body.State == EnemyController.EnemyState.Attack) attacked = true;
                }
                yield return null;
            }
            Assert.IsTrue(walked, "no generated enemy walked toward its prey or the store");
            Assert.IsTrue(attacked, "no generated enemy attacked a crew member, customer or the store wall");
            int moved = 0;
            foreach (KeyValuePair<Enemy, Vector3> kv in start)
                if (kv.Key != null && Vector3.Distance(kv.Key.transform.position, kv.Value) > 1f) moved++;
            Assert.Greater(moved, 5, "hordes did not move");
            Time.timeScale = 1f;
            Capture();
        }

        /// <summary>The night as the player sees it, for the pipeline README (Documentation/Pipelines/Enemy/Captures).</summary>
        static void Capture()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            const int w = 1920, h = 1080;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Enemy/Captures"));
            if (Directory.Exists(dir)) File.WriteAllBytes(Path.Combine(dir, "GameNight_Events.png"), tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
