using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ClosingCrew
{
    /// <summary>
    /// Shader warm-up at load (follow-up to the Style Guide stress hitch). The first time a material draws, the GPU
    /// builds its pipeline state, and on D3D12 that can stall a frame for hundreds of ms. Enemies, fires, the hit-flash
    /// material and the shock-rifle effects first draw at night, all at once, so the first horde stuttered.
    ///
    /// Each time a world is built (huddle, work day, or joining a LAN game) this draws one tiny copy of each of them
    /// in front of the camera, out of sight (scaled to a speck), for about a second, then removes them. Enemy copies
    /// are bare sprite and mesh renderers copied from the prefabs (the prefabs are never instantiated), so they never
    /// join the enemy lists, the hit tests or LAN replication. Visual only, so it runs on the host and on clients.
    /// </summary>
    public class ShaderWarmup : MonoBehaviour
    {
        /// <summary>How long the copies stay drawn: long enough for the particle systems to emit and draw.</summary>
        public const float HoldSeconds = 1.0f;
        /// <summary>The copies are scaled to a speck: still drawn (so the pipeline gets built), never noticed.</summary>
        const float Speck = 0.004f;

        static readonly EnemyDef[] Defs = { GameConfig.Protester, GameConfig.RivalCrew, GameConfig.Zombie, GameConfig.AlienTrooper, GameConfig.TentacleBeast, GameConfig.Demon, GameConfig.GiantWorm, GameConfig.SyntheticRobot };

        /// <summary>True while a warm-up is drawing (for tests and the review tools).</summary>
        public bool Running { get; private set; }
        /// <summary>How many renderers the last warm-up drew.</summary>
        public int RendererCount { get; private set; }

        /// <summary>Starts a warm-up for this world (replaces any warm-up still running for an older world).</summary>
        public static ShaderWarmup Run(Transform world)
        {
            if (world == null) return null;
            ShaderWarmup w = world.GetComponent<ShaderWarmup>();
            if (w == null) w = world.gameObject.AddComponent<ShaderWarmup>();
            w.StopAllCoroutines();
            w.StartCoroutine(w.WarmUp());
            return w;
        }

        IEnumerator WarmUp()
        {
            Running = true;
            yield return null; // let the camera snap to the huddle first
            Camera cam = CameraRig.Instance != null ? CameraRig.Instance.Cam : null;
            if (cam == null) { Running = false; yield break; }

            GameObject root = new GameObject("Shader Warm-up");
            root.transform.SetParent(transform, false);
            // Just in front of the near plane, at the centre of the view: inside the frustum, so it is drawn.
            Vector3 at = cam.transform.position + cam.transform.forward * (cam.nearClipPlane + 1.5f);
            root.transform.position = at;

            // Enemy bodies: one plain copy of each distinct material and texture their renderers use (the prefabs are
            // never instantiated, so nothing joins gameplay), plus one sprite on the hit-flash material.
            Shader flash = Resources.Load<Shader>("ClosingCrewSpriteFlash");
            Material flashMat = flash != null && flash.isSupported ? new Material(flash) { name = "Warm-up Flash", hideFlags = HideFlags.DontSave } : null;
            Transform bodies = new GameObject("Bodies").transform;
            bodies.SetParent(root.transform, false);
            bodies.localScale = Vector3.one * Speck;
            EnemyPrefabSet set = EnemyPrefabSet.Load();
            HashSet<GameObject> seenPrefabs = new HashSet<GameObject>();
            HashSet<(Material, Texture)> seenLooks = new HashSet<(Material, Texture)>();
            Sprite anySprite = null;
            if (set != null)
                foreach (EnemyDef def in Defs)
                {
                    GameObject[] options = set.For(def);
                    if (options == null) continue;
                    foreach (GameObject prefab in options)
                    {
                        if (prefab == null || !seenPrefabs.Add(prefab)) continue;
                        foreach (SpriteRenderer r in prefab.GetComponentsInChildren<SpriteRenderer>(true))
                        {
                            if (r.sprite == null) continue;
                            if (anySprite == null) anySprite = r.sprite;
                            if (!seenLooks.Add((r.sharedMaterial, r.sprite.texture))) continue;
                            SpriteRenderer c = new GameObject("Warm-up Sprite").AddComponent<SpriteRenderer>();
                            c.transform.SetParent(bodies, false);
                            c.sprite = r.sprite;
                            c.sharedMaterial = r.sharedMaterial;
                            c.color = r.color;
                            c.sortingLayerID = r.sortingLayerID;
                            c.sortingOrder = r.sortingOrder;
                        }
                        foreach (MeshRenderer r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            MeshFilter mf = r.GetComponent<MeshFilter>();
                            if (mf == null || mf.sharedMesh == null || r.sharedMaterial == null) continue;
                            if (!seenLooks.Add((r.sharedMaterial, null))) continue;
                            GameObject g = new GameObject("Warm-up Mesh");
                            g.transform.SetParent(bodies, false);
                            g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                            g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                        }
                    }
                }
            if (flashMat != null && anySprite != null)
            {
                SpriteRenderer f = new GameObject("Warm-up Flash").AddComponent<SpriteRenderer>();
                f.transform.SetParent(bodies, false);
                f.sprite = anySprite;
                f.sharedMaterial = flashMat;
            }

            // The burning Vodka: scorch decal, flipbook flames and embers.
            GameObject fire = new GameObject("Fire");
            fire.transform.SetParent(root.transform, false);
            fire.transform.localScale = Vector3.one * Speck;
            FirePatch.WarmUpVisuals(fire.transform);

            // The shock rifle's impact and muzzle flash (pooled: they return to the pool on their own).
            Vfx.ShockImpact(root.transform, at);
            Vfx.MuzzleFlash(root.transform, at);

            RendererCount = root.GetComponentsInChildren<Renderer>(true).Length;
            float until = Time.unscaledTime + HoldSeconds;
            while (Time.unscaledTime < until) yield return null;

            // Hand any pooled effect still under the root back before the root goes.
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = root.transform.GetChild(i);
                if (c.name == "Shock Impact" || c.name == "Muzzle Flash") c.SetParent(transform, true);
            }
            Destroy(root);
            if (flashMat != null) Destroy(flashMat);
            Running = false;
        }
    }
}
