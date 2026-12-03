using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ClosingCrew
{
    /// <summary>
    /// Human-review harness for the EnemyReview scene. The 21 enemies stand in a grid: one row per enemy type (7 rows,
    /// Human to Synthetic Robot), its three variants side by side. The five bosses (LEV-61) stand in a row behind the grid,
    /// each with a crew member beside it for scale; they come after the 21 in the Tab order. Tab / Shift+Tab selects an
    /// enemy (the camera follows; a boss is framed whole), P takes keyboard control of it
    /// (WASD move, left click attack, space dodge), H lets every enemy hunt the crew bait, R resets everyone to the grid,
    /// K knocks the selected enemy down, O toggles an overview of the whole grid. Mouse wheel zooms (3-7), Z resets zoom.
    /// A selected boss: C winds up its heavy attack (HeavyCharge), V lands it (HeavyAttack, then Stunned for its stun time).
    /// </summary>
    public class EnemyReviewDirector : MonoBehaviour
    {
        public List<EnemyController> enemies = new List<EnemyController>();
        public Camera reviewCamera;
        public Health bait;
        [Tooltip("Crew members standing beside the bosses for scale (they soak hits like the bait).")]
        public List<Health> scaleCrew = new List<Health>();
        public float cameraDistance = 30f;
        public float reviewOrthoSize = 4.5f;
        public float minOrthoSize = 3f;
        public float maxOrthoSize = 7f;
        [Tooltip("Orthographic size of the O overview (shows the whole 7 x 3 grid and the boss row).")]
        public float overviewOrthoSize = 16f;
        [Range(0.01f, 0.5f)] public float zoomPerNotch = 0.12f;
        [Tooltip("The prototype's in-game camera size (G): judge readability at the scale players see (eval D8).")]
        public float gameplayOrthoSize = 12f;
        [Tooltip("While hunting, the crew bait swings at the nearest enemy this often (shows AI dodges and hit flashes).")]
        public float baitSwingInterval = 1.4f;

        readonly List<Vector3> home = new List<Vector3>();
        readonly List<string> log = new List<string>();
        int current;
        bool hunting, overview, playerControl, gameplayZoom;
        ScriptedCharacterInput baitInput;
        float baitTimer;
        int baitPhase;
        float targetOrthoSize = -1f;
        float stunTimer;
        Animator stunnedBoss;
        GUIStyle style, tagStyle;

        public EnemyController Current { get { return enemies.Count > 0 ? enemies[current] : null; } }
        public bool Hunting { get { return hunting; } }
        public bool PlayerControl { get { return playerControl; } }

        void Start()
        {
            foreach (EnemyController e in enemies)
            {
                home.Add(e != null ? e.transform.position : Vector3.zero);
                if (e != null) e.Message += (c, m) => { log.Add(c.name + ": " + m); if (log.Count > 5) log.RemoveAt(0); };
            }
            foreach (Health h in scaleCrew) if (h != null) h.Init(9999f);
            if (bait != null)
            {
                bait.Init(9999f); // soaks every hunting enemy's hits for the whole review
                CrewMemberInput crew = bait.GetComponent<CrewMemberInput>();
                if (crew != null) baitInput = crew.UseScriptedInput(); // fights back while hunting (eval D8)
            }
            ApplyModes();
            targetOrthoSize = Mathf.Clamp(reviewOrthoSize, minOrthoSize, maxOrthoSize);
        }

        /// <summary>Selected + P: Player; H: everyone AI; otherwise Hold.</summary>
        public void ApplyModes()
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null) continue;
                EnemyController.ControlMode m = i == current && playerControl ? EnemyController.ControlMode.Player
                    : hunting ? EnemyController.ControlMode.AI : EnemyController.ControlMode.Hold;
                if (enemies[i].mode != m) enemies[i].SetMode(m);
            }
        }

        public void Select(int index)
        {
            if (enemies.Count == 0) return;
            current = (index % enemies.Count + enemies.Count) % enemies.Count;
            overview = false;
            ApplyModes();
        }

        public void SetHunting(bool on) { hunting = on; ApplyModes(); }
        public void SetPlayerControl(bool on) { playerControl = on; ApplyModes(); }

        public void ResetAll()
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController e = enemies[i];
                if (e == null) continue;
                CharacterController cc = e.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                e.transform.position = home[i];
                if (cc != null) cc.enabled = true;
                e.Revive();
                e.Face(-CrewMemberInput.ToWorld(Vector2.up));
            }
            if (bait != null) bait.Init(bait.max);
        }

        void Update()
        {
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                if (k.tabKey.wasPressedThisFrame) Select(current + (k.shiftKey.isPressed ? -1 : 1));
                if (k.pKey.wasPressedThisFrame) SetPlayerControl(!playerControl);
                if (k.hKey.wasPressedThisFrame) SetHunting(!hunting);
                if (k.rKey.wasPressedThisFrame) ResetAll();
                if (k.kKey.wasPressedThisFrame && Current != null && Current.health != null) { Current.health.invulnerable = false; Current.health.TakeDamage(9999f, null); }
                if (k.jKey.wasPressedThisFrame) HitCurrent(1f);
                if (k.oKey.wasPressedThisFrame) { overview = !overview; gameplayZoom = false; }
                if (k.gKey.wasPressedThisFrame) { gameplayZoom = !gameplayZoom; overview = false; }
                if (k.zKey.wasPressedThisFrame) { overview = false; gameplayZoom = false; targetOrthoSize = Mathf.Clamp(reviewOrthoSize, minOrthoSize, maxOrthoSize); }
                if (k.cKey.wasPressedThisFrame) ChargeHeavy(!Charging);
                if (k.vKey.wasPressedThisFrame) LandHeavy();
            }
            UpdateBait(Time.deltaTime);
            if (stunTimer > 0f && (stunTimer -= Time.deltaTime) <= 0f && stunnedBoss != null && stunnedBoss.isActiveAndEnabled) stunnedBoss.SetBool(Enemy.StunnedParam, false);
            Mouse m = Mouse.current;
            if (m != null)
            {
                float scroll = m.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    overview = false;
                    targetOrthoSize = CharacterReviewDirector.ZoomStep(targetOrthoSize > 0f ? targetOrthoSize : reviewOrthoSize, scroll, zoomPerNotch, minOrthoSize, maxOrthoSize);
                }
            }
        }

        // ---------------------------------------------------------------- bosses: the heavy attack, on demand

        Animator BossAnimator { get { return Current != null && Current.IsBoss ? Current.animator : null; } }

        bool Charging { get { Animator a = BossAnimator; return a != null && a.GetBool(Enemy.HeavyChargeParam); } }

        void SetBossBool(string param, bool on)
        {
            Animator a = BossAnimator;
            if (a != null && a.isActiveAndEnabled) a.SetBool(param, on);
        }

        /// <summary>C: the selected boss winds up (or stops winding up) its heavy attack, as its brain does in the game.</summary>
        public void ChargeHeavy(bool on)
        {
            if (BossAnimator == null) return;
            if (on) { stunTimer = 0f; SetBossBool(Enemy.StunnedParam, false); }
            SetBossBool(Enemy.HeavyChargeParam, on);
        }

        /// <summary>V: the selected boss lands its heavy attack and is stunned for its BossDef.stunTime.</summary>
        public void LandHeavy()
        {
            Animator a = BossAnimator;
            if (a == null || !a.isActiveAndEnabled) return;
            a.SetBool(Enemy.HeavyChargeParam, false);
            a.SetTrigger(Enemy.HeavyAttackParam);
            a.SetBool(Enemy.StunnedParam, true);
            stunnedBoss = a;
            stunTimer = GameConfig.Boss(Current.rig.look.BossKind).boss.stunTime;
        }

        /// <summary>J: hits the selected enemy for some damage (hit flash, dodge invulnerability, death at 0).</summary>
        public void HitCurrent(float damage)
        {
            if (Current != null && Current.health != null) Current.health.ReceiveHit(damage, Team.Crew, null);
        }

        /// <summary>While hunting, the bait turns to the nearest living enemy (one-frame step) and swings at it.</summary>
        void UpdateBait(float dt)
        {
            if (baitInput == null) return;
            baitInput.move = Vector2.zero;
            baitInput.attackHeld = false;
            if (!hunting) return;
            baitTimer -= dt;
            if (baitPhase == 1) { baitInput.attackHeld = true; baitPhase = 0; return; }
            if (baitTimer > 0f) return;
            baitTimer = baitSwingInterval;
            EnemyController nearest = null;
            float best = 3f;
            foreach (EnemyController e in enemies)
            {
                if (e == null || e.IsDead) continue;
                float d = Vector3.Distance(e.transform.position, bait.transform.position);
                if (d < best) { best = d; nearest = e; }
            }
            if (nearest == null) return;
            Vector3 to = nearest.transform.position - bait.transform.position;
            Vector3 r = CrewMemberInput.ToWorld(Vector2.right), u = CrewMemberInput.ToWorld(Vector2.up);
            baitInput.move = new Vector2(Vector3.Dot(to, r), Vector3.Dot(to, u)).normalized * 0.2f; // turn to face it
            baitPhase = 1;
        }

        /// <summary>The centre of everything on review (the grid and the boss row).</summary>
        Vector3 GridCentre()
        {
            if (home.Count == 0) return Vector3.zero;
            Bounds b = new Bounds(home[0], Vector3.zero);
            foreach (Vector3 p in home) b.Encapsulate(p);
            return b.center;
        }

        /// <summary>Camera focus height and the smallest orthographic size that frames an enemy whole: a boss (5-6.5 units
        /// tall) is framed from its feet to the top of its head, with its scale crew member beside it.</summary>
        public static void Framing(EnemyController e, float wantSize, out float focusHeight, out float size)
        {
            CharacterController cc = e != null && e.IsBoss ? e.GetComponent<CharacterController>() : null;
            if (cc == null) { focusHeight = 0.9f; size = wantSize; return; }
            focusHeight = cc.height * 0.5f;
            size = Mathf.Max(wantSize, cc.height * 0.6f + 0.8f);
        }

        void LateUpdate()
        {
            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            if (cam == null) return;
            float zoom = Mathf.Clamp(targetOrthoSize > 0f ? targetOrthoSize : reviewOrthoSize, minOrthoSize, maxOrthoSize), focusHeight, framed;
            Framing(overview ? null : Current, zoom, out focusHeight, out framed);
            Vector3 focus = overview || Current == null ? GridCentre() : Current.transform.position;
            focus += Vector3.up * focusHeight;
            Vector3 want = focus - cam.transform.forward * cameraDistance;
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float size = gameplayZoom ? gameplayOrthoSize : overview ? overviewOrthoSize : framed;
            if (cam.orthographic) cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, size, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
                style.normal.textColor = new Color(0.91f, 0.85f, 0.69f);
                tagStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, richText = true };
                tagStyle.normal.textColor = new Color(0.91f, 0.85f, 0.69f);
            }
            Camera cam = reviewCamera != null ? reviewCamera : Camera.main;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController e = enemies[i];
                if (e == null || cam == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up * 0.1f);
                if (sp.z < 0f) continue;
                EnemyRig r = e.rig;
                string label = (i == current ? "<color=#e8c050><b>" : "") + e.name + (i == current ? "</b></color>" : "") + "\n" + (r != null ? r.look.variant : "");
                GUI.Label(new Rect(sp.x - 80, Screen.height - sp.y + 4, 160, 36), label, tagStyle);
            }
            // Row labels: each type's name left of its row of three variants (eval D8c), and the boss row.
            for (int t = 0; t < EnemyAppearance.RegularTypeCount && t * 3 < home.Count && cam != null; t++)
            {
                Vector3 left = home[t * 3] - CrewMemberInput.ToWorld(Vector2.right).normalized * 1.6f + Vector3.up * 1f;
                Vector3 sp = cam.WorldToScreenPoint(left);
                if (sp.z < 0f) continue;
                string type = enemies[t * 3] != null ? EnemyAppearance.Label(enemies[t * 3].enemyType).ToUpperInvariant() : "";
                GUI.Label(new Rect(sp.x - 150, Screen.height - sp.y - 12, 150, 24), "<b>" + type + "</b>", style);
            }
            int firstBoss = EnemyAppearance.RegularTypeCount * 3;
            if (cam != null && home.Count > firstBoss)
            {
                Vector3 sp = cam.WorldToScreenPoint(home[firstBoss] - CrewMemberInput.ToWorld(Vector2.right).normalized * 4.5f + Vector3.up * 1f);
                if (sp.z >= 0f) GUI.Label(new Rect(sp.x - 150, Screen.height - sp.y - 12, 150, 24), "<b>BOSSES</b>", style);
            }
            EnemyController c = Current;
            if (c == null) return;
            string mode = playerControl ? "<b>YOU</b> (WASD move · Left click attack · Space dodge)" : hunting ? "AI hunting the crew bait" : "holding position";
            GUI.Label(new Rect(16, 12, 1100, 140),
                "<b>ENEMY REVIEW</b> — <b>" + c.name + "</b>  " + (c.rig != null ? c.rig.look.DisplayName : "") + "   State: <b>" + c.State + "</b>   Health: " +
                (c.health != null ? c.health.current.ToString("0.#") : "-") + "   Control: " + mode +
                "\nTab / Shift+Tab select · P take control · H all hunt (the bait fights back) · J hit · K knock down · R reset" +
                "\nO overview · G gameplay zoom (12) · Mouse wheel zoom · Z reset zoom" +
                (c.IsBoss ? "\nBOSS: C wind up the heavy attack" + (Charging ? " (<b>charging</b>)" : "") + " · V land it" + (stunTimer > 0f && stunnedBoss == c.animator ? " (<b>stunned</b>)" : "") : ""), style);
            for (int i = 0; i < log.Count; i++) GUI.Label(new Rect(16, Screen.height - 30 - (log.Count - i) * 22, 900, 24), log[i], style);
        }
    }
}
