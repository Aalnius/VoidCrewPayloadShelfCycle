using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using CG.Objects;
using CG.Ship.Hull;
using CG.Ship.Modules;
using CG.Ship.Modules.PayloadLauncher;
using Gameplay.Carryables;
using HarmonyLib;
using RSG;
using UnityEngine;

namespace VoidCrewSlotCycle
{
    [BepInPlugin(Id, "Payload Shelf Cycle", "1.1.1")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "voidcrew.payloadshelfcycle";
        internal static new BepInEx.Logging.ManualLogSource Logger;

        private void Awake()
        {
            Logger = base.Logger;
            new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
            // Void Crew modding guidelines: a mod that changes what other players see must register as a session mod.
            // (It is also listed in Void Manager as a Session mod: see PayloadShelfCycleVoidPlugin.)
            try { ModdingUtils.RegisterSessionMod(); Logger.LogInfo("Registered as a session mod"); }
            catch (System.Exception e) { Logger.LogWarning("Could not register session mod: " + e.Message); }
            Logger.LogInfo("Payload Shelf Cycle loaded");
        }
    }

    // Per-launcher state.
    internal class Box
    {
        public int Last = -1;       // shelf index last swapped into the launcher slot
        public bool Busy;           // a swap is in flight
        public float BusySince;     // realtime the current swap started
        public int Token;           // identifies the current swap so a stale one cannot clear a newer one
    }

    internal static class Mover
    {
        // If a swap never finishes (dropped network request, ownership never granted) stop blocking input after this long.
        private const float SwapTimeoutSeconds = 5f;

        private static readonly ConditionalWeakTable<PayloadLauncherModule, Box> table = new ConditionalWeakTable<PayloadLauncherModule, Box>();
        private static Box Get(PayloadLauncherModule m) { return table.GetOrCreateValue(m); }

        private struct Entry
        {
            public int Module;
            public int Shelf;
            public CarryablesSocket Launcher;
            public CarryablesSocket ShelfSocket;
        }

        // The launcher module's own "loaded" slot (the first socket of its loader).
        private static CarryablesSocket LauncherSocket(PayloadLauncherModule m, out HashSet<CarryablesSocket> all)
        {
            all = new HashSet<CarryablesSocket>();
            CarryablesSocket first = null;
            foreach (var loader in m.Loaders)
            {
                var prov = Traverse.Create(loader).Field("socketProvider").GetValue<CarryablesSocketProvider>();
                if (prov == null || prov.Sockets == null) continue;
                foreach (var s in prov.Sockets)
                {
                    if (first == null) first = s;
                    all.Add(s);
                }
            }
            return first;
        }

        private static bool Has(CarryablesSocket s) { return s && s.Payload ? true : false; }

        private static IPromise Done() { var p = new Promise(); p.Resolve(); return p; }

        // True while a swap is in flight on this launcher (and has not timed out).
        private static bool IsBusy(PayloadLauncherModule m)
        {
            var b = Get(m);
            if (!b.Busy) return false;
            if (Time.realtimeSinceStartup - b.BusySince < SwapTimeoutSeconds) return true;
            Plugin.Logger.LogWarning("Shelf swap timed out; unblocking cycling");
            b.Busy = false;
            return false;
        }

        // Shelf slots of this launcher that could be swapped into its launcher slot right now.
        private static void CollectEntries(PayloadLauncherModule m, int moduleIndex, List<Entry> into)
        {
            HashSet<CarryablesSocket> launcherSockets;
            var L = LauncherSocket(m, out launcherSockets);
            if (L == null || L.CurrentState != SocketState.Open) return;

            var shelves = new List<CarryablesSocket>();
            foreach (var s in m.CarryablesSockets)
                if (s && !launcherSockets.Contains(s)) shelves.Add(s);

            for (int i = 0; i < shelves.Count; i++)
            {
                var s = shelves[i];
                if (!Has(s) || s.CurrentState != SocketState.Open) continue;
                if (!L.DoesAccept(s.Payload)) continue;
                if (Has(L) && !s.DoesAccept(L.Payload)) continue;
                into.Add(new Entry { Module = moduleIndex, Shelf = i, Launcher = L, ShelfSocket = s });
            }
        }

        private static int Compare(int moduleA, int shelfA, int moduleB, int shelfB)
        {
            return moduleA != moduleB ? moduleA.CompareTo(moduleB) : shelfA.CompareTo(shelfB);
        }

        // Steps through every shelf slot of every launcher, in launcher order.
        // Returns true if the press was handled (swap started, or ignored because one is in progress).
        public static bool TryCycle(ShipPayloadLaunchSystem sys, int dir)
        {
            // Only act when the room is marked as a session mod; otherwise leave vanilla behaviour alone.
            if (!ModdingUtils.IsCurrentSessionModded()) return false;

            var launchers = sys.Launchers;
            foreach (var m in launchers)
                if (IsBusy(m) || m.LaunchStateIndicator.Value) return true;

            var entries = new List<Entry>();
            for (int i = 0; i < launchers.Count; i++)
                CollectEntries(launchers[i], i, entries);
            if (entries.Count == 0) return false;

            // Current position: the launcher that is selected and the shelf slot it last swapped from.
            int sel = sys.SelectedLauncherIndex;
            bool hasSel = sel >= 0 && sel < launchers.Count;
            int curModule = hasSel ? sel : -1;
            int curShelf = hasSel ? Get(launchers[sel]).Last : -1;

            int pick = -1;
            if (dir > 0)
            {
                for (int k = 0; k < entries.Count; k++)
                    if (Compare(entries[k].Module, entries[k].Shelf, curModule, curShelf) > 0) { pick = k; break; }
                if (pick < 0) pick = 0;
            }
            else
            {
                for (int k = entries.Count - 1; k >= 0; k--)
                    if (Compare(entries[k].Module, entries[k].Shelf, curModule, curShelf) < 0) { pick = k; break; }
                if (pick < 0) pick = entries.Count - 1;
            }
            Execute(sys, entries[pick]);
            return true;
        }

        private static void Execute(ShipPayloadLaunchSystem sys, Entry e)
        {
            var m = sys.Launchers[e.Module];
            var L = e.Launcher;
            var shelf = e.ShelfSocket;
            var incoming = shelf.Payload;
            var outgoing = L.Payload; // may be null

            var box = Get(m);
            int token = ++box.Token;
            box.Busy = true;
            box.BusySince = Time.realtimeSinceStartup;

            shelf.TryReleaseCarryable()
                .Then(() => outgoing ? L.TryReleaseCarryable() : Done())
                .Then(() => L.TryInsertCarryable(incoming))
                .Then(() => outgoing ? shelf.TryInsertCarryable(outgoing) : Done())
                .Then(() =>
                {
                    if (box.Token != token) return; // superseded after a timeout
                    box.Last = e.Shelf;
                    // make the launcher that just received the item the one that fires
                    int idx = sys.Launchers.IndexOf(m);
                    if (idx >= 0)
                    {
                        sys.SelectedLauncherIndex = idx;
                        sys.OnSelectedLauncherIndexUpdate?.Invoke(idx);
                    }
                })
                .Catch(ex =>
                {
                    Plugin.Logger.LogWarning("Shelf cycle failed: " + ex.Message + " - putting items back");
                    // Put each item back where it came from; fall back to the other slot if that one is taken.
                    Restore(incoming, shelf, L);
                    Restore(outgoing, L, shelf);
                })
                .Finally(() => { if (box.Token == token) box.Busy = false; });
        }

        // Re-socket an item that a failed swap may have left loose.
        private static void Restore(CarryableObject item, CarryablesSocket preferred, CarryablesSocket other)
        {
            if (!item) return;
            if (preferred.Payload == item || other.Payload == item) return; // already seated
            var target = !Has(preferred) ? preferred : (!Has(other) ? other : null);
            if (target == null) { Plugin.Logger.LogWarning("No free slot to put " + item.name + " back"); return; }
            target.TryInsertCarryable(item).Catch(ex => Plugin.Logger.LogWarning("Could not put item back: " + ex.Message));
        }
    }

    [HarmonyPatch(typeof(ShipPayloadLaunchSystem))]
    internal static class Patch_System
    {
        // If a shelf swap is possible do that; otherwise fall back to vanilla (switch launcher module).
        [HarmonyPrefix, HarmonyPatch("CycleUpwards")]
        static bool Up(ShipPayloadLaunchSystem __instance) { return !Mover.TryCycle(__instance, +1); }

        [HarmonyPrefix, HarmonyPatch("CycleDownwards")]
        static bool Down(ShipPayloadLaunchSystem __instance) { return !Mover.TryCycle(__instance, -1); }
    }
}
