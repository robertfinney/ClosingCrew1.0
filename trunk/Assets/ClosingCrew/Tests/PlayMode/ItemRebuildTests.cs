#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ClosingCrew.Tests
{
    /// <summary>
    /// N4 (LEV-45): Build All updates the item prefabs, Item.controller, its overrides and ItemReview.unity in place
    /// instead of recreating them, so their fileIDs survive a rebuild. In-place updates must never pile up: these tests
    /// fail if a rebuild leaves a second state, transition, parameter, child, component or scene root behind. The full
    /// "two Build Alls give identical files" check is Closing Crew > Item Pipeline > Check Build All Is Deterministic
    /// (ItemPipelineRebuildCheck.CheckBatch), which needs the editor outside Play Mode.
    /// </summary>
    public class ItemRebuildTests
    {
        const string AnimDir = "Assets/ClosingCrew/Art/Items/Animations/";
        const string ScenePath = "Assets/ClosingCrew/Scenes/ItemReview.unity";

        static List<GameObject> Prefabs()
        {
            List<GameObject> list = new List<GameObject>();
            foreach (string dir in new[] { "Assets/Prefabs/Items", "Assets/Prefabs/Weapons", "Assets/Prefabs/Armor" })
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { dir }))
                    list.Add(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)));
            return list;
        }

        [Test]
        public void ItemController_HasOneOfEachParameterStateAndTransition()
        {
            AnimatorController ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimDir + "Item.controller");
            Assert.IsNotNull(ac, "Item.controller missing");
            List<string> names = new List<string>();
            foreach (AnimatorControllerParameter p in ac.parameters) names.Add(p.name);
            CollectionAssert.AreEqual(new[] { "Pickup", "Use", ItemVisual.CollectedParamName }, names, "parameters, in build order");

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            Dictionary<string, AnimatorState> states = new Dictionary<string, AnimatorState>();
            foreach (ChildAnimatorState c in sm.states)
            {
                Assert.IsFalse(states.ContainsKey(c.state.name), "two '" + c.state.name + "' states");
                states[c.state.name] = c.state;
            }
            CollectionAssert.AreEquivalent(new[] { ItemVisual.IdleState, ItemVisual.PickupState, ItemVisual.UseState }, states.Keys);
            Assert.AreSame(states[ItemVisual.IdleState], sm.defaultState);

            Assert.AreEqual(2, sm.anyStateTransitions.Length, "Any State -> Pickup and Any State -> Use only");
            HashSet<AnimatorState> targets = new HashSet<AnimatorState>();
            foreach (AnimatorStateTransition t in sm.anyStateTransitions)
            {
                Assert.IsTrue(targets.Add(t.destinationState), "two Any State transitions into " + t.destinationState.name);
                Assert.AreEqual(1, t.conditions.Length, "Any State -> " + t.destinationState.name + " conditions");
            }
            Assert.IsTrue(targets.Contains(states[ItemVisual.PickupState]) && targets.Contains(states[ItemVisual.UseState]));

            Assert.AreEqual(0, states[ItemVisual.IdleState].transitions.Length, "Idle has no exit");
            foreach (string s in new[] { ItemVisual.PickupState, ItemVisual.UseState })
            {
                AnimatorStateTransition[] tr = states[s].transitions;
                Assert.AreEqual(1, tr.Length, s + " has one way back");
                Assert.AreSame(states[ItemVisual.IdleState], tr[0].destinationState, s + " returns to Idle");
            }
            Assert.AreEqual(1, states[ItemVisual.PickupState].transitions[0].conditions.Length, "Pickup -> Idle waits for !Collected only");
            Assert.AreEqual(0, states[ItemVisual.UseState].transitions[0].conditions.Length, "Use -> Idle on exit time only");
        }

        [Test]
        public void UseOverrides_PointAtItemController_AndOverrideOnlyUse()
        {
            AnimatorController ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimDir + "Item.controller");
            AnimationClip use = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir + "Use.anim");
            foreach (string style in new[] { "Throw", "Swing", "Fire" })
            {
                AnimatorOverrideController oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(AnimDir + "Item" + style + ".overrideController");
                Assert.IsNotNull(oc, "Item" + style + ".overrideController missing");
                Assert.AreSame(ac, oc.runtimeAnimatorController, style + " overrides another controller");
                List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                oc.GetOverrides(overrides);
                foreach (KeyValuePair<AnimationClip, AnimationClip> kv in overrides)
                {
                    if (kv.Key == use) Assert.AreEqual("Use_" + style, kv.Value != null ? kv.Value.name : null, style + " Use clip");
                    else Assert.IsNull(kv.Value, style + " also overrides " + kv.Key.name);
                }
            }
        }

        [Test]
        public void ItemPrefabs_NoDuplicateChildrenOrComponents()
        {
            List<GameObject> prefabs = Prefabs();
            Assert.AreEqual(81, prefabs.Count);   // LEV-65: 36 product and item, 32 weapon and 13 armor prefabs
            foreach (GameObject p in prefabs)
            {
                foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
                {
                    HashSet<string> children = new HashSet<string>();
                    foreach (Transform c in t) Assert.IsTrue(children.Add(c.name), p.name + ": two '" + c.name + "' children under " + t.name);
                    HashSet<System.Type> types = new HashSet<System.Type>();
                    foreach (Component c in t.GetComponents<Component>())
                        Assert.IsTrue(c == null || types.Add(c.GetType()), p.name + ": two " + (c != null ? c.GetType().Name : "?") + " on " + t.name);
                }
                ItemPickup ip = p.GetComponent<ItemPickup>();
                Assert.AreEqual(ip.definition.kind != ItemKind.Product, p.GetComponent<GearMount>() != null, p.name + ": only weapons and armor carry a GearMount");
            }
        }

        /// <summary>The review scene is updated in place: exactly one of each root, one prefab instance per item plus the
        /// crew dummy and the customer.</summary>
        [Test]
        public void ReviewScene_HasEachRootOnce()
        {
            Assert.IsTrue(System.IO.File.Exists(ScenePath), "ItemReview.unity missing");
            string yaml = System.IO.File.ReadAllText(ScenePath);
            Assert.AreEqual(81 + 2, Regex.Matches(yaml, @"^--- !u!1001 &", RegexOptions.Multiline).Count, "prefab instances: 81 items, the crew dummy, the customer");
            foreach (string root in new[] { "Directional Light", "Main Camera", "Ground", "Item Review Director", "Cart Spot" })
                Assert.AreEqual(1, Regex.Matches(yaml, @"^  m_Name: " + Regex.Escape(root) + @"\r?$", RegexOptions.Multiline).Count, root);
            Assert.AreEqual(ItemReviewDirector.Rows, Regex.Matches(yaml, @"^  m_Name: Row \d+ ", RegexOptions.Multiline).Count, "one strip per review row");
        }
    }
}
#endif
