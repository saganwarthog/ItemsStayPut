using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ItemsStayPut
{
    // When a save loads, every ship item starts with GrabbableObject.FallToGround, which raycasts straight down
    // against floor layers only. Shelves of modded furniture are not on those layers, so items placed on them
    // drop to the floor. Items in the ship that are just spawning while the ship is in orbit keep the saved
    // position instead. Items dropped by players later fall as usual.
    [BepInPlugin("itemsstayput", "ItemsStayPut", "0.2.2")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<float> _window;
        private static ConfigEntry<bool> _liftOutOfFloor;
        private static readonly Dictionary<int, float> SpawnTime = new Dictionary<int, float>();
        private static int _kept, _lifted;

        private void Awake()
        {
            Log = Logger;
            _enabled = Config.Bind("General", "Enabled", true, "Keep ship items at their saved position when a save loads.");
            _window = Config.Bind("General", "SpawnWindowSeconds", 3f,
                "How long after an item appears it counts as loading. Later drops fall normally.");
            _liftOutOfFloor = Config.Bind("General", "LiftOutOfFloor", true,
                "Raise kept items that a save holds partly inside a floor, table or shelf so they rest on it.");
            var h = new Harmony("itemsstayput");
            h.Patch(AccessTools.Method(typeof(GrabbableObject), "Start"),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(OnStart)));
            h.Patch(AccessTools.Method(typeof(GrabbableObject), "FallToGround"),
                prefix: new HarmonyMethod(typeof(Plugin), nameof(OnFallToGround)) { priority = Priority.First });
            h.Patch(AccessTools.Method(typeof(StartOfRound), "Start"),
                postfix: new HarmonyMethod(typeof(Plugin), nameof(OnRoundStart)));
            Logger.LogInfo("ItemsStayPut 0.2.2 loaded");
        }

        private static void OnRoundStart()
        {
            SpawnTime.Clear();
            _kept = 0; _lifted = 0;
            StartOfRound.Instance.StartCoroutine(Report());
        }

        private static System.Collections.IEnumerator Report()
        {
            yield return new WaitForSeconds(10f);
            Log.LogInfo($"Kept {_kept} ship items at their saved position; lifted {_lifted} out of surfaces");
        }

        private static void OnStart(GrabbableObject __instance)
        {
            if (__instance != null) SpawnTime[__instance.GetInstanceID()] = Time.realtimeSinceStartup;
        }

        private static bool OnFallToGround(GrabbableObject __instance)
        {
            if (!_enabled.Value || !ShouldKeep(__instance)) return true;
            var t = __instance.transform;
            if (_liftOutOfFloor.Value) LiftOutOfFloor(__instance, t);
            var local = t.localPosition;
            __instance.startFallingPosition = local;
            __instance.targetFloorPosition = local;
            __instance.fallTime = 1f;
            __instance.hasHitGround = true;
            __instance.reachedFloorTarget = true;
            _kept++;
            return false;
        }

        // An item rests with its pivot verticalOffset above the surface under it. Saves can hold items lower than
        // that (pivot at surface level), which sinks them into floors, tables and shelves once they no longer drop.
        // A sunk item's surface lies between its pivot and verticalOffset below it, so only that band is searched:
        // from just above the pivot, so a shelf above the item is never picked. Items are only ever raised.
        // Any solid collider counts except items, players and enemies.
        private const int SurfaceMask = ~((1 << 3) | (1 << 19));

        private static void LiftOutOfFloor(GrabbableObject g, Transform t)
        {
            var off = g.itemProperties != null ? Mathf.Max(0f, g.itemProperties.verticalOffset) : 0f;
            if (off <= 0.005f) return;
            var world = t.position;
            var from = world + Vector3.up * 0.05f;
            var top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, off + 0.05f, SurfaceMask, QueryTriggerInteraction.Ignore))
            {
                var c = hit.collider;
                if (c == null || c.transform.IsChildOf(t) || c.GetComponentInParent<GrabbableObject>() != null) continue;
                if (hit.point.y > top) top = hit.point.y;
            }
            if (float.IsNegativeInfinity(top)) return;
            var want = top + off;
            if (want <= world.y + 0.005f) return;
            world.y = want;
            t.position = world;
            _lifted++;
        }

        private static bool ShouldKeep(GrabbableObject g)
        {
            if (g == null || g.isHeld || g.playerHeldBy != null || g.isHeldByEnemy) return false;
            var round = StartOfRound.Instance;
            if (round == null || !round.inShipPhase) return false;
            if (!SpawnTime.TryGetValue(g.GetInstanceID(), out var at) || Time.realtimeSinceStartup - at > _window.Value) return false;
            var pos = g.transform.position;
            if (pos == Vector3.zero) return false;
            // In the ship: loaded items are parented to the ship; the bounds check covers clients before parenting
            // syncs. The 2-story ship's upper floor can lie outside the vanilla room bounds, hence the parent check.
            if (g.isInShipRoom || g.isInElevator) return true;
            if (round.elevatorTransform != null && g.transform.IsChildOf(round.elevatorTransform)) return true;
            var bounds = round.shipInnerRoomBounds;
            return bounds != null && bounds.bounds.Contains(pos);
        }
    }
}
