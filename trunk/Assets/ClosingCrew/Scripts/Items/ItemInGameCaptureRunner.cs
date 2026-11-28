using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

namespace ClosingCrew
{
    /// <summary>
    /// Item Generator Pipeline in-game captures (I4, LEV-34). Plays a solo work day on Map1 and saves a ScreenCapture of
    /// each staged view: the HUD hotbar (a weapon, an armor, 3 items with the Vodka charging a throw), the service desk
    /// variant strip, a customer carrying the basket, a loaded cart from the gameplay camera, and real LootDrop loot on
    /// Map1's lot at night. The HUD is IMGUI, which only renders to a real window, so this runs in the Editor's Game view
    /// (Closing Crew > Item Pipeline > Capture In-Game Images), never in batch mode. The Stage* steps are public so the
    /// PlayMode tests check the staging without taking screenshots.
    /// </summary>
    public class ItemInGameCaptureRunner : MonoBehaviour
    {
        public const int Map1 = 0; // StoreBuilder.MapIndex
        public const string Hotbar = "InGame_1_Hotbar", ServiceDesk = "InGame_2_ServiceDeskStrip", Basket = "InGame_3_CustomerBasket",
            LoadedCart = "InGame_4_LoadedCart", NightLoot = "InGame_5_NightLootMap1";

        /// <summary>Set when the run ends; Error is null when every shot was taken.</summary>
        public static bool Finished { get; private set; }
        public static string Error { get; private set; }

        string folder;

        public static ItemInGameCaptureRunner Begin(string folder)
        {
            Finished = false;
            Error = null;
            GameObject go = new GameObject("Item In-Game Capture");
            DontDestroyOnLoad(go);
            ItemInGameCaptureRunner r = go.AddComponent<ItemInGameCaptureRunner>();
            r.folder = folder;
            return r;
        }

        /// <summary>Runs the shots and records any exception (a coroutine can't yield inside try/catch).</summary>
        IEnumerator Start()
        {
            IEnumerator run = Run();
            while (true)
            {
                object step;
                try
                {
                    if (!run.MoveNext()) break;
                    step = run.Current;
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                    Error = e.Message;
                    break;
                }
                yield return step;
            }
            StoreBuilder.MapIndex = -1;
            Finished = true;
            Destroy(gameObject);
        }

        IEnumerator Run()
        {
            Directory.CreateDirectory(folder);
            float waited = 0f;
            while (GameManager.Instance == null && waited < 10f) { waited += Time.unscaledDeltaTime; yield return null; }
            GameManager gm = GameManager.Instance;
            if (gm == null) throw new System.Exception("No GameManager: play the ClosingCrew scene");
            yield return StartDay(gm);
            CrewMember crew = gm.Crew[0];

            StageHotbar(crew);
            yield return new WaitForSeconds(1f);
            yield return Shot(Hotbar);

            if (!StageServiceDesk(crew)) throw new System.Exception("No walkable spot in the service desk's reach");
            yield return new WaitForSeconds(1.2f); // the camera eases over to the crew member
            yield return Shot(ServiceDesk);

            Customer shopper = SpawnBasketCustomer(gm, crew);
            float t = 0f;
            while (!shopper.BasketSprite.gameObject.activeSelf && t < 2f) { t += Time.deltaTime; yield return null; }
            HoldStill(shopper);
            yield return new WaitForSeconds(0.5f);
            yield return Shot(Basket);
            Destroy(shopper.gameObject);

            StageLoadedCart(gm, crew);
            yield return new WaitForSeconds(1.5f);
            yield return Shot(LoadedCart);

            StageNightLoot(gm, crew);
            yield return new WaitForSeconds(2.5f); // night lighting, mist and the loot's spawn pop settle
            yield return Shot(NightLoot);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            Debug.Log("[ItemPipeline] In-game capture " + name + ".png");
            yield return null;
            yield return null; // the screenshot is written at the end of the next frame
        }

        // ---------------------------------------------------------------- staging (used by ItemInGameCaptureTests)

        /// <summary>A solo work day on Map1 with an invulnerable crew member and store.</summary>
        public static IEnumerator StartDay(GameManager gm)
        {
            StoreBuilder.MapIndex = Map1;
            gm.GoToHuddle();
            yield return null;
            gm.StartWorkDay();
            gm.Crew[0].health.invulnerable = true;
            if (gm.Store != null) gm.Store.health = 1e6f;
            yield return null;
        }

        /// <summary>
        /// Fire Axe and Riot Armor on, a Candy Bar, an Energy Drink and a Vodka in the slots, the Vodka's key held to
        /// 60% of a throw. The crew member is frozen for the rest of the run: otherwise the real (released) key would
        /// drink the Vodka on the next Update. Frozen crew can still be teleported, and the camera still follows them.
        /// </summary>
        public static void StageHotbar(CrewMember c)
        {
            c.EquipForReview(GameConfig.FireAxe, GameConfig.RiotArmor);
            ProductDef[] put = { GameConfig.CandyBar, GameConfig.EnergyDrink, GameConfig.Vodka };
            for (int i = 0; i < c.items.Length; i++)
            {
                c.items[i] = i < put.Length ? put[i] : null;
                c.itemVariants[i] = (byte)(i % 3 + 1);
            }
            c.frozen = true;
            int vodka = put.Length - 1;
            c.UpdateItemKey(vodka, true, true, 0f);
            c.UpdateItemKey(vodka, false, true, GameConfig.ThrowHoldTime * 0.6f);
        }

        /// <summary>Stands the crew member on a walkable spot within the service desk's reach (its variant strip shows).</summary>
        public static bool StageServiceDesk(CrewMember c)
        {
            PurchaseCounter desk = PurchaseCounter.Instance;
            if (desk == null) return false;
            Vector3 p = desk.transform.position;
            for (float r = 1.2f; r > 0.3f; r -= 0.3f)
            {
                for (int a = 0; a < 8; a++)
                {
                    NavMeshHit hit;
                    Vector3 q = p + Quaternion.Euler(0f, a * 45f, 0f) * Vector3.back * r;
                    if (!NavMesh.SamplePosition(q, out hit, 0.4f, NavMesh.AllAreas) || !desk.InRange(hit.position)) continue;
                    c.Teleport(hit.position);
                    return true;
                }
            }
            return false;
        }

        /// <summary>A customer beside the crew member (screen right) carrying a basket with three products.</summary>
        public static Customer SpawnBasketCustomer(GameManager gm, CrewMember c)
        {
            Vector3 right = CameraRig.Instance != null ? CameraRig.Instance.transform.right : Vector3.right;
            right.y = 0f;
            Vector3 at = Walkable(c.transform.position + right.normalized * 1.8f);
            Customer shopper = Customer.Spawn(gm.WorldRoot, at, at, at, 40, 11);
            ProductDef[] put = { GameConfig.Beer, GameConfig.Wine, GameConfig.Lasagna };
            for (int i = 0; i < put.Length; i++) { shopper.basket.Add(put[i]); shopper.basketVariants.Add((byte)(i + 1)); }
            return shopper;
        }

        /// <summary>Stops a customer's AI and walking where it stands (its basket stays as it is).</summary>
        public static void HoldStill(Customer shopper)
        {
            Vector3 at = shopper.transform.position;
            NavMeshAgent agent = shopper.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            NavMover mover = shopper.GetComponent<NavMover>();
            if (mover != null) mover.enabled = false;
            shopper.enabled = false;
            shopper.transform.position = at;
        }

        /// <summary>Fills the cart nearest the crew member with boxes and stands the crew member beside it, so the
        /// gameplay camera (which follows the crew) frames the loaded cart.</summary>
        public static ShoppingCart StageLoadedCart(GameManager gm, CrewMember c)
        {
            ShoppingCart cart = null;
            foreach (ShoppingCart s in ShoppingCart.All)
                if (s != null && s.CanLoad && (cart == null || Art.FlatDistance(s.transform.position, c.transform.position) < Art.FlatDistance(cart.transform.position, c.transform.position))) cart = s;
            if (cart == null) cart = ShoppingCart.Spawn(gm.WorldRoot, Walkable(c.transform.position + Vector3.forward * 2f));
            while (cart.CanLoad)
            {
                ProductBox box = ProductBox.Spawn(gm.WorldRoot, cart.transform.position + Vector3.up * 5f);
                if (!cart.Load(box)) { Destroy(box.gameObject); break; }
            }
            Vector3 left = CameraRig.Instance != null ? -CameraRig.Instance.transform.right : Vector3.left;
            left.y = 0f;
            c.Teleport(Walkable(cart.transform.position + left.normalized * 1.6f));
            return cart;
        }

        /// <summary>Where the night loot lies: the middle of Map1's first stray-cart drive aisle on the front lot.</summary>
        public static Vector3 LotSpot(GameManager gm)
        {
            if (gm.Layout != null && gm.Layout.strayCartAreas.Count > 0)
            {
                Rect a = gm.Layout.strayCartAreas[0];
                return Walkable(new Vector3(a.center.x, 0f, a.center.y));
            }
            return Walkable(new Vector3(0f, 0f, -29f));
        }

        /// <summary>Night falls, and weapons, armor and product variants drop round the crew member on the lot.</summary>
        public static List<LootDrop> StageNightLoot(GameManager gm, CrewMember c)
        {
            Vector3 spot = LotSpot(gm);
            c.Teleport(spot);
            gm.SetDayElapsedForReview(GameConfig.DaytimeLength + 1f);
            List<LootDrop> loot = new List<LootDrop>();
            WeaponDef[] weapons = { GameConfig.BaseballBat, GameConfig.Crowbar, GameConfig.ShockRifle };
            ArmorDef[] armor = { GameConfig.SafetyVest, GameConfig.AlienPlating };
            ProductDef[] products = { GameConfig.Lasagna, GameConfig.Wine, GameConfig.Beer, GameConfig.BeefJerky, GameConfig.TeriyakiBowl };
            int n = weapons.Length + armor.Length + products.Length, k = 0;
            foreach (WeaponDef w in weapons) loot.Add(LootDrop.Spawn(gm.WorldRoot, Ring(spot, k++, n), LootKind.Weapon, w, null, null));
            foreach (ArmorDef a in armor) loot.Add(LootDrop.Spawn(gm.WorldRoot, Ring(spot, k++, n), LootKind.Armor, null, a, null));
            for (int i = 0; i < products.Length; i++)
                loot.Add(LootDrop.Spawn(gm.WorldRoot, Ring(spot, k++, n), LootKind.Product, null, null, products[i], i % 3 + 1));
            return loot;
        }

        /// <summary>Point k of n on two staggered rings round the centre (inner 1.6, outer 2.6 world units).</summary>
        static Vector3 Ring(Vector3 centre, int k, int n)
        {
            float a = k * Mathf.PI * 2f / n;
            float r = k % 2 == 0 ? 1.6f : 2.6f;
            return centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        static Vector3 Walkable(Vector3 p)
        {
            NavMeshHit hit;
            return NavMesh.SamplePosition(p, out hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }
    }
}
