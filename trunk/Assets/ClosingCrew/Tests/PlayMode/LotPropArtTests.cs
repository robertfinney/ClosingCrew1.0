using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// LEV-69: the lot props the game spawns - shopping carts, product pallets, the alien ship and the rival van - draw
    /// their own voxel-atlas meshes, not Unity's built-in cube / sphere / cylinder placeholders, and keep the parts the
    /// game and the older tests find by name. The pallet shows its damage and leaves debris when it breaks.
    /// </summary>
    public class LotPropArtTests
    {
        GameObject root;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("LotPropArtTests");
            root.transform.position = new Vector3(600f, 0f, 600f);
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root);
            foreach (ProductBox b in Object.FindObjectsByType<ProductBox>(FindObjectsSortMode.None))
                if (b.transform.position.x > 500f) Object.Destroy(b.gameObject);
        }

        /// <summary>The shared meshes of Unity's built-in primitives.</summary>
        static HashSet<Mesh> BuiltInPrimitiveMeshes()
        {
            HashSet<Mesh> set = new HashSet<Mesh>();
            foreach (PrimitiveType t in new[] { PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Capsule, PrimitiveType.Plane, PrimitiveType.Quad })
            {
                GameObject g = GameObject.CreatePrimitive(t);
                set.Add(g.GetComponent<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(g);
            }
            return set;
        }

        static void AssertNoPrimitives(GameObject prop, params string[] parts)
        {
            HashSet<Mesh> builtIn = BuiltInPrimitiveMeshes();
            MeshFilter[] filters = prop.GetComponentsInChildren<MeshFilter>(true);
            Assert.Greater(filters.Length, 0, prop.name + " draws something");
            foreach (MeshFilter f in filters)
            {
                Assert.IsNotNull(f.sharedMesh, prop.name + "/" + f.name + " has a mesh");
                Assert.IsFalse(builtIn.Contains(f.sharedMesh), prop.name + "/" + f.name + " still renders the built-in " + f.sharedMesh.name + " primitive");
                Assert.Greater(f.sharedMesh.vertexCount, 0, prop.name + "/" + f.name + " mesh is empty");
                Renderer r = f.GetComponent<Renderer>();
                Assert.IsNotNull(r, f.name + " is rendered");
                Assert.IsNotNull(r.sharedMaterial, f.name + " has a material");
            }
            Assert.AreEqual(0, prop.GetComponentsInChildren<Collider>(true).Length, prop.name + " parts stay collider-free, as before");
            foreach (string part in parts) Assert.IsNotNull(Find(prop.transform, part), prop.name + " keeps its part " + part);
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }

        [UnityTest]
        public IEnumerator ShoppingCart_IsAWireCart()
        {
            ShoppingCart cart = ShoppingCart.Spawn(root.transform, root.transform.position);
            yield return null;
            AssertNoPrimitives(cart.gameObject, "BasketFloor", "BasketBack", "BasketFront", "BasketLeft", "BasketRight", "Handle", "Base", "Frame");
            // The wire walls are see-through grids: far fewer solid voxels than a full panel would have.
            Mesh front = cart.transform.Find("BasketFront").GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(front.vertexCount, 24, "the front wall is a grid of wires, not one slab");
            // Every basket part still draws inside its old box (the unit cube in its own space).
            foreach (string part in new[] { "BasketFloor", "BasketBack", "BasketFront", "BasketLeft", "BasketRight", "Handle", "Base" })
            {
                Bounds b = cart.transform.Find(part).GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.LessOrEqual(b.max.x, 0.5001f, part); Assert.GreaterOrEqual(b.min.x, -0.5001f, part);
                Assert.LessOrEqual(b.max.y, 0.5001f, part); Assert.GreaterOrEqual(b.min.y, -0.5001f, part);
                Assert.LessOrEqual(b.max.z, 0.5001f, part); Assert.GreaterOrEqual(b.min.z, -0.5001f, part);
            }
            // Wheels on the ground.
            Bounds frame = cart.transform.Find("Frame").GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(0f, frame.min.y, 0.001f, "the casters stand on the ground");
            Assert.LessOrEqual(frame.max.y, ShoppingCart.FloorTop + 0.001f, "the chassis stays under the basket floor");
        }

        [UnityTest]
        public IEnumerator ProductPallet_IsAWrappedWoodenPallet_AndShowsItsDamage()
        {
            ProductPallet pallet = ProductPallet.Spawn(root.transform, root.transform.position);
            yield return null;
            AssertNoPrimitives(pallet.gameObject, "Visual", "Pallet", "Box", "Wrap");

            Transform visual = pallet.transform.Find("Visual");
            Transform wrap = visual.Find("Wrap");
            Mesh intactWrap = wrap.GetComponent<MeshFilter>().sharedMesh;
            Mesh intactDeck = visual.Find("Pallet").GetComponent<MeshFilter>().sharedMesh;

            pallet.ApplyNet(ProductPallet.HitsToBreak - 1);
            yield return null;
            Assert.AreNotSame(intactWrap, wrap.GetComponent<MeshFilter>().sharedMesh, "one hit tears the wrap");
            AssertNoPrimitives(pallet.gameObject);

            pallet.ApplyNet(1);
            yield return null;
            Assert.AreNotSame(intactDeck, visual.Find("Pallet").GetComponent<MeshFilter>().sharedMesh, "the deck cracks before the last hit");
            Transform film = visual.Find("WrapFilm");
            if (film != null) Assert.IsFalse(film.gameObject.activeSelf, "the clear film is gone");
            bool boxOnGround = false;
            foreach (Transform c in visual)
                if (c.name == "Box" && Mathf.Max(Mathf.Abs(c.localPosition.x), Mathf.Abs(c.localPosition.z)) > 0.9f) boxOnGround = true;
            Assert.IsTrue(boxOnGround, "a box has been knocked off the pallet");

            // The last hit breaks it down; split planks are left behind for a moment.
            pallet.ApplyNet(ProductPallet.HitsToBreak);
            for (int i = 0; i < ProductPallet.HitsToBreak; i++) pallet.ReceiveHit(1f, Team.Crew, null);
            yield return null;
            yield return null;
            PalletDebris debris = root.GetComponentInChildren<PalletDebris>();
            Assert.IsNotNull(debris, "a broken pallet leaves debris");
            AssertNoPrimitives(debris.gameObject);
        }

        [UnityTest]
        public IEnumerator AlienShip_IsAVoxelSaucerWithATranslucentBeam()
        {
            AlienShip ship = AlienShip.Spawn(root.transform, null);
            yield return null;
            AssertNoPrimitives(ship.gameObject, "Hull", "Saucer", "Dome", "TractorBeam");
            Transform beam = ship.transform.Find("TractorBeam");
            Material m = beam.GetComponent<Renderer>().sharedMaterial;
            Assert.GreaterOrEqual(m.renderQueue, 3000, "the tractor beam is drawn as a transparent");
            Bounds b = beam.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(-1f, b.min.y, 0.001f, "the beam reaches the ground (cylinder unit space)");
            Assert.AreEqual(0.5f, b.max.x, 0.001f, "the beam's footprint is the abduction radius");
        }

        [UnityTest]
        public IEnumerator RivalVan_IsAValueBarnVan()
        {
            RivalVan van = RivalVan.Build(root.transform, root.transform.position);
            yield return null;
            AssertNoPrimitives(van.gameObject, "Body", "Logo", "LogoText");
            Bounds body = van.transform.Find("Body").GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(0f, body.min.y, 0.001f, "the van stands on its wheels");
            Assert.Greater(body.size.z, body.size.x, "the van is longer than it is wide (front along +z)");
            Bounds text = van.transform.Find("LogoText").GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.Greater(text.max.x, body.max.x, "the lettering is on the right-hand side");
            Assert.Less(text.min.x, body.min.x, "and on the left-hand side");
        }
    }
}
