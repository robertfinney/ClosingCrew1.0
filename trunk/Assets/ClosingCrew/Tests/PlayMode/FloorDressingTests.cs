using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// The expired-products pile is a small group of products, the mop puddle is a wavy-edged flat mesh clear of every
    /// store floor, and a street light's head no longer shares a face with its pole arm (all three z-fought or read
    /// as placeholders before).
    /// </summary>
    public class FloorDressingTests
    {
        const string ScenePath = "Assets/ClosingCrew/Scenes/ClosingCrew.unity";
        static GameManager Gm { get { return GameManager.Instance; } }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            Random.InitState(777);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(ScenePath), LoadSceneMode.Single);
#endif
            yield return null;
            yield return null;
            Gm.GoToHuddle();
            yield return null;
            Gm.StartWorkDay();
            yield return null;
        }

        [Test]
        public void ExpiredPile_IsASmallGroupOfProductSprites()
        {
            GameObject host = new GameObject("PileHost");
            try
            {
                GameObject pile = FloorDressing.ExpiredPile(host.transform);
                SpriteRenderer[] products = pile.GetComponentsInChildren<SpriteRenderer>();
                Assert.AreEqual(FloorDressing.ExpiredPileSize, products.Length, "the pile is not a group of product sprites");
                foreach (SpriteRenderer r in products)
                {
                    Assert.IsNotNull(r.sprite);
                    Assert.IsNotNull(r.GetComponent<ItemCard>(), r.name + " does not face the camera");
                    Assert.Less(r.transform.localPosition.magnitude, 0.35f, r.name + " strays from the pile");
                }
                Assert.IsNull(pile.GetComponentInChildren<MeshFilter>(), "the old olive box is still drawn");
            }
            finally { Object.Destroy(host); }
        }

        [Test]
        public void Puddle_IsFlat_WavyEdged_AndClearOfTheFloor()
        {
            GameObject host = new GameObject("PuddleHost");
            try
            {
                GameObject puddle = FloorDressing.Puddle(host.transform, 0.8f, 0.6f, Color.gray);
                MeshFilter[] layers = puddle.GetComponentsInChildren<MeshFilter>();
                Assert.AreEqual(2, layers.Length, "water and wet rim");
                foreach (MeshFilter f in layers)
                {
                    Vector3[] v = f.sharedMesh.vertices;
                    float y = v[0].y, minR = float.MaxValue, maxR = 0f;
                    for (int i = 1; i < v.Length; i++)
                    {
                        Assert.AreEqual(y, v[i].y, 1e-5f, f.name + " is not flat");
                        float r = new Vector2(v[i].x / 0.8f, v[i].z / 0.6f).magnitude;
                        minR = Mathf.Min(minR, r);
                        maxR = Mathf.Max(maxR, r);
                    }
                    Assert.Greater(maxR - minR, 0.2f, f.name + "'s edge is not wavy");
                    Assert.GreaterOrEqual(y, MapGenerator.FloorLift + 0.005f, f.name + " is not clear of the map store floor (z-fighting)");
                    Assert.Less(y, MapGenerator.FloorLift + 0.03f, f.name + " floats above the floor");
                    Assert.AreEqual(Vector3.up, f.sharedMesh.normals[0], f.name + " faces down");
                }
                Assert.Greater(FloorDressing.PuddleY, FloorDressing.WetRimY, "the water is not above its wet rim");
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator ClosingTasks_BathroomIsAPuddle_FacingIsASeeThroughProductRow()
        {
            yield return null;
            StoreBuilder.SpawnClosingTasks(Gm.Layout);
            yield return null;
            int baths = 0, rows = 0;
            foreach (TaskZone t in Object.FindObjectsByType<TaskZone>(FindObjectsSortMode.None))
            {
                if (t.kind == "bathroom")
                {
                    Assert.IsNotNull(t.dirtVisual, t.name);
                    Assert.AreEqual("Puddle", t.dirtVisual.name, "the restroom marker is not the wavy puddle");
                    Assert.AreEqual(2, t.dirtVisual.GetComponentsInChildren<MeshFilter>().Length);
                    baths++;
                }
                else if (t.kind == "face")
                {
                    Assert.IsNotNull(t.dirtVisual, t.name);
                    Assert.AreEqual("FacingRow", t.dirtVisual.name, "the facing marker is not a product row");
                    Assert.IsNull(t.dirtVisual.GetComponentInChildren<MeshFilter>(), "the old cube bar is still drawn");
                    SpriteRenderer[] products = t.dirtVisual.GetComponentsInChildren<SpriteRenderer>();
                    Assert.AreEqual(FloorDressing.FacingRowSize, products.Length);
                    foreach (SpriteRenderer r in products)
                        Assert.AreEqual(FloorDressing.FacingRowAlpha, r.color.a, 0.001f, r.name + " is not partially transparent");
                    rows++;
                }
            }
            Assert.Greater(baths, 0, "no restroom task");
            Assert.Greater(rows, 0, "no face-products task");
        }

        [Test]
        public void FacingRow_RunsAlongTheShelfOnItsTop()
        {
            ProductContainer shelf = Object.FindAnyObjectByType<ProductContainer>();
            Assert.IsNotNull(shelf);
            GameObject host = new GameObject("RowHost");
            try
            {
                GameObject row = FloorDressing.FacingRow(host.transform, shelf);
                SpriteRenderer[] p = row.GetComponentsInChildren<SpriteRenderer>();
                Assert.AreEqual(FloorDressing.FacingRowSize, p.Length);
                Vector3 axis = shelf.aisleAxis.normalized;
                Vector3 first = p[0].transform.position, last = p[p.Length - 1].transform.position;
                Assert.Greater(Mathf.Abs(Vector3.Dot(last - first, axis)), 2f, "the row does not run along the shelf");
                Vector3 across = (last - first) - Vector3.Project(last - first, axis);
                across.y = 0f;
                Assert.Less(across.magnitude, 0.05f, "the row is not straight along the shelf");
                foreach (SpriteRenderer r in p) Assert.AreEqual(FloorDressing.ShelfTopY, r.transform.parent.position.y, 0.01f, "the row is not on the shelf top");
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator ExpiredPiles_StandOnTheCameraSideOfTheirShelf()
        {
            yield return null;
            Vector3 camForward = new Vector3(1f, 0f, 1f).normalized;
            int found = 0;
            foreach (ExpiredProductTask t in Object.FindObjectsByType<ExpiredProductTask>(FindObjectsSortMode.None))
            {
                ProductContainer shelf = null;
                float best = float.MaxValue;
                foreach (ProductContainer c in Object.FindObjectsByType<ProductContainer>(FindObjectsSortMode.None))
                {
                    float d = Vector3.Distance(c.transform.position, t.transform.position);
                    if (d < best) { best = d; shelf = c; }
                }
                Assert.IsNotNull(shelf);
                Vector3 off = t.transform.position - shelf.transform.position;
                off -= Vector3.Project(off, shelf.aisleAxis);
                off.y = 0f;
                Assert.Less(Vector3.Dot(off, camForward), 0f, t.name + " stands behind its shelf, hidden from the camera");
                found++;
            }
            Assert.Greater(found, 0, "no expired-products task in the store");
        }

        [UnityTest]
        public IEnumerator StreetLight_HeadSharesNoFaceWithThePoleArm()
        {
            yield return null;
            StreetLight light = Object.FindAnyObjectByType<StreetLight>();
            Assert.IsNotNull(light, "the map has no street light");
            Transform head = light.transform.Find("Head"), pole = light.transform.Find("Pole");
            Assert.IsNotNull(head);
            Assert.IsNotNull(pole);
            Bounds hb = head.GetComponent<MeshFilter>().sharedMesh.bounds;
            float headBottom = head.localPosition.y + hb.min.y, headTop = head.localPosition.y + hb.max.y;
            float armTop = float.MinValue, armBottom = float.MaxValue;
            foreach (Vector3 v in pole.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                if (v.z > -0.15f || v.y < 6f) continue; // the arm reaches from the shaft toward the head (local -z)
                armTop = Mathf.Max(armTop, v.y);
                armBottom = Mathf.Min(armBottom, v.y);
            }
            Assert.Greater(armTop, 6f, "no arm found on the pole mesh");
            Assert.Greater(headTop - armTop, 0.01f, "the arm's top lies in the head's top face (z-fighting)");
            Assert.Greater(armBottom - headBottom, 0.01f, "the arm's bottom lies in the head's bottom face (z-fighting)");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (GameManager.Instance != null) Object.Destroy(GameManager.Instance.gameObject);
            for (int s = 0; s < SceneManager.sceneCount; s++)
                foreach (GameObject root in SceneManager.GetSceneAt(s).GetRootGameObjects()) Object.Destroy(root);
            UnityEngine.AI.NavMesh.RemoveAllNavMeshData();
            yield return null;
            yield return null;
            CameraRig.ResetStatics();
            Enemy.All.Clear();
        }
    }
}
