using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ClosingCrew.EditorTools
{
    /// <summary>
    /// Renders review captures of the Map Generator Pipeline output with Unity's renderer, from the isometric game angle:
    /// every map's overview by day and by night, and for Map1 the store interior, parking lot at night, a home with and
    /// without its roof, an office interior, the out-of-order elevator, destruction, and the gameplay zoom.
    /// Output: Documentation/Pipelines/Map/Captures (repo root).
    /// Batch: Unity.exe -batchmode -projectPath trunk -executeMethod ClosingCrew.EditorTools.MapPipelineCapture.CaptureAllBatch
    /// </summary>
    public static class MapPipelineCapture
    {
        static string OutDir { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Documentation/Pipelines/Map/Captures")); } }

        [MenuItem("Closing Crew/Map Pipeline/Capture Review Images", false, 81)]
        public static void CaptureAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // eval D14
            Directory.CreateDirectory(OutDir);
            for (int i = 1; i <= MapPipelineBuilder.Seeds.Length; i++)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject map = Load(i);
                MapInfo info = map.GetComponent<MapInfo>();
                MapDayNight dn = map.GetComponent<MapDayNight>();
                Camera cam = MakeCamera();
                Warm(cam);
                dn.SetNight(false);
                Shot(cam, info.bounds.center, 92f, "Map" + i + "_Overview_Day.png", 2400, 1350);
                dn.SetNight(true);
                Shot(cam, info.bounds.center, 92f, "Map" + i + "_Overview_Night.png", 2400, 1350);
                if (i == 1) Details(map, info, dn, cam);
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(map);
            }
            Debug.Log("[MapPipeline] Captures written to " + OutDir);
        }

        public static void CaptureAllBatch()
        {
            try { CaptureAll(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static GameObject Load(int i)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPipelineBuilder.PrefabDir + "/Map" + i + ".prefab");
            GameObject map = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            foreach (VoxelVolume v in map.GetComponentsInChildren<VoxelVolume>()) if (v.ChunkCount == 0) v.Rebuild();
            return map;
        }

        static Camera MakeCamera()
        {
            Camera cam = new GameObject("Capture Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.045f, 0.04f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 900f;
            cam.transform.rotation = Quaternion.Euler(40f, 45f, 0f);
            return cam;
        }

        static void Warm(Camera cam)
        {
            RenderTexture rt = new RenderTexture(256, 256, 24);
            cam.targetTexture = rt;
            for (int k = 0; k < 3; k++) cam.Render();
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
        }

        static void Shot(Camera cam, Vector3 target, float size, string file, int w = 1920, int h = 1080)
        {
            target.y = 0f;
            cam.transform.position = target - cam.transform.forward * 300f;
            cam.orthographicSize = size;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        static Vector3 Centre(MapInfo info, MapRoomKind kind, int index = 0)
        {
            List<MapRoom> r = info.Rooms(kind);
            return r.Count > index ? r[index].WorldBounds.center : info.bounds.center;
        }

        static void Details(GameObject map, MapInfo info, MapDayNight dn, Camera cam)
        {
            dn.SetNight(false);
            Shot(cam, Centre(info, MapRoomKind.GroceryStore), 27f, "Store_Interior.png");
            Shot(cam, Centre(info, MapRoomKind.BreakRoom) + new Vector3(4, 0, -2), 9f, "Store_BackRooms.png");
            Shot(cam, Centre(info, MapRoomKind.LiquorShop), 9f, "Store_LiquorShop.png");
            Shot(cam, Centre(info, MapRoomKind.Checkout, 3), 12f, "GameplayZoom_Ortho12.png");
            Shot(cam, Centre(info, MapRoomKind.CorporateBuilding), 20f, "Corporate_Interior.png");
            Shot(cam, Centre(info, MapRoomKind.Elevator) + new Vector3(-3, 0, 0), 6f, "Corporate_Lobby_Elevator.png");
            Shot(cam, Centre(info, MapRoomKind.Cubicle, 20), 3.2f, "Corporate_Cubicle.png");
            Vector3 house = Centre(info, MapRoomKind.House, 2);
            Shot(cam, house, 16f, "Neighborhood_Homes.png");
            foreach (DestructibleBuilding d in map.GetComponentsInChildren<DestructibleBuilding>()) if (d.name == "Roof") d.gameObject.SetActive(false);
            Shot(cam, house, 9f, "Neighborhood_Home_NoRoof.png");
            foreach (DestructibleBuilding d in map.GetComponentsInChildren<DestructibleBuilding>(true)) if (d.name == "Roof") d.gameObject.SetActive(true);
            dn.SetNight(true);
            Shot(cam, Centre(info, MapRoomKind.ParkingLot) + new Vector3(0, 0, -15), 34f, "ParkingLot_Night.png");
            Shot(cam, house, 22f, "Neighborhood_Night.png");
            dn.SetNight(false);

            // destruction: blast the store's front wall, collapse one home
            DestructibleBuilding store = null, home = null;
            foreach (DestructibleBuilding d in map.GetComponentsInChildren<DestructibleBuilding>())
            {
                if (d.buildingName == "Grocery Store") store = d;
                if (home == null && d.buildingName.StartsWith("House") && !d.buildingName.EndsWith("Roof")) home = d;
            }
            Vector3 front = Centre(info, MapRoomKind.GroceryStore) + new Vector3(-12, 1.5f, -22f);
            for (int k = 0; k < 7; k++) store.DamageAt(front + new Vector3(k * 1.6f, (k % 2) * 1.2f, 0.25f), 1.8f);
            store.Volume.FlushDirty();
            if (home != null)
            {
                home.Collapse();
                home.Volume.FlushDirty();
                foreach (DestructibleBuilding d in home.dependents) d.Volume.FlushDirty();
            }
            Shot(cam, front + new Vector3(6, 0, 4), 10f, "Destruction_StoreFront.png");
            if (home != null) Shot(cam, home.transform.parent.position, 12f, "Destruction_HomeCollapsed.png");
        }
    }
}
