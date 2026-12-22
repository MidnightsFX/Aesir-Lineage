using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AesirLineage.common;

namespace AesirLineage.ragnarok {
    // The server's side of the Ragnarok cycle, ticked once a second while a world is loaded.
    //
    //   Countdown  counts the cycle down; heralds appear in its last part
    //   Ragnarok   world bosses rise in remote places (inside the ring's last circle, with the ring on), and Ragnarok
    //              lasts until they are killed. Heralds keep coming. Then the next cycle starts.
    //
    // Heralds, and a world boss left by al-ragnarok restart, outlive the cycle they came in.
    internal static class RagnarokServer {
        private const float TickSeconds = 1f;
        // Real seconds before the end at which everyone is told it is at hand.
        private const double ImminentSeconds = 60;
        // Real seconds between tries to raise the world bosses, when no place for one was found.
        private const float RaiseRetrySeconds = 30f;

        private static int dayWarnedCycle;
        private static int imminentWarnedCycle;
        private static bool loaded;
        // Whether this Ragnarok's world bosses have risen, so that none left means it is over.
        private static bool bossesRisen;
        private static float nextRaise;

        private static RagnarokState State => RagnarokSave.State;

        internal static IEnumerator Run() {
            WaitForSeconds wait = new WaitForSeconds(TickSeconds);
            while (ZNet.instance != null && State != null) {
                yield return wait;
                try {
                    Tick();
                } catch (Exception e) {
                    Logger.LogWarning($"Ragnarok tick failed: {e}");
                }
            }
        }

        internal static void Reset() {
            dayWarnedCycle = 0;
            imminentWarnedCycle = 0;
            loaded = false;
            bossesRisen = false;
            nextRaise = 0f;
            RagnarokTracker.Reset();
            RagnarokHeralds.ResetTimer();
        }

        private static void Tick() {
            RagnarokState state = State;
            // Still loading: the world's time is not known yet.
            if (state == null || ZoneSystem.instance == null || !ZoneSystem.instance.LocationsGenerated) { return; }
            if (!loaded) {
                loaded = true;
                RagnarokTracker.FindInWorld();
                // None in the world means the server went down before saving them, so they rise again.
                bossesRisen = RagnarokTracker.WorldBosses.Any();
            }
            List<RagnarokWorldBosses.WorldBoss> slain = RagnarokTracker.Update();
            if (ValConfig.RagnarokEnabled.Value && !state.CycleStarted) {
                StartCycle(state, advance: false);
            }
            // A cycle saved by a build without the ring.
            if (state.CycleStarted && state.RingRadius <= 0f) {
                RagnarokRing.Choose(state);
                RagnarokSave.Save();
            }
            PublishIfChanged(state);
            if (!Ragnarok.Current.Active) { return; }

            if (slain.Count > 0) {
                bool last = state.Phase == RagnarokPhase.Ragnarok && !RagnarokTracker.WorldBosses.Any();
                RagnarokNetwork.BroadcastWorldBosses(last ? WorldBossNews.LastSlain : WorldBossNews.Slain, slain);
            }
            if (state.Phase == RagnarokPhase.Countdown) {
                double left = Ragnarok.SecondsLeft;
                if (left <= Ragnarok.DayLengthSeconds && dayWarnedCycle != state.Cycle) {
                    dayWarnedCycle = state.Cycle;
                    MessageHud.instance?.MessageAll(MessageHud.MessageType.Center, "$al_ragnarok_day");
                }
                if (left <= ImminentSeconds && imminentWarnedCycle != state.Cycle) {
                    imminentWarnedCycle = state.Cycle;
                    MessageHud.instance?.MessageAll(MessageHud.MessageType.Center, "$al_ragnarok_imminent");
                }
                if (left <= 0) { BeginRagnarok(state); }
            } else if (TickRagnarok(state)) {
                return;
            }
            RagnarokHeralds.Tick();
        }

        internal static double CycleEnd(RagnarokState state) {
            return state.CycleStartSeconds + ValConfig.RagnarokCycleDays.Value * Ragnarok.DayLengthSeconds;
        }

        private static void StartCycle(RagnarokState state, bool advance) {
            if (advance) { state.Cycle++; }
            state.CycleStarted = true;
            state.CycleStartSeconds = Ragnarok.Now;
            state.Phase = RagnarokPhase.Countdown;
            state.RingRadius = 0f;
            RagnarokRing.Choose(state);
            RagnarokHeralds.ResetTimer();
            RagnarokSave.Save();
            Logger.LogInfo($"Ragnarok cycle {state.Cycle} begins: {ValConfig.RagnarokCycleDays.Value} in-game days until Ragnarok.");
        }

        // Settings can move the end of the cycle, so the snapshot is rebuilt every tick and sent only when it changed.
        private static void PublishIfChanged(RagnarokState state) {
            RagnarokSnapshot next = new RagnarokSnapshot(ValConfig.RagnarokEnabled.Value && state.CycleStarted, state.Phase, state.Cycle,
                state.CycleStartSeconds, CycleEnd(state), RagnarokTracker.Snapshot(),
                new Vector2(state.RingX, state.RingZ), state.RingRadius);
            if (next.SameAs(Ragnarok.Current)) { return; }
            RagnarokNetwork.BroadcastState(next);
        }

        private static void BeginRagnarok(RagnarokState state) {
            state.Phase = RagnarokPhase.Ragnarok;
            bossesRisen = false;
            nextRaise = 0f;
            RagnarokSave.Save();
            // The ring closes to its last circle, which the world bosses rise in.
            PublishIfChanged(state);
            Logger.LogWarning($"Ragnarok: cycle {state.Cycle} has run out. Ragnarok lasts until its world bosses are killed.");
        }

        // Raises the world bosses, and ends Ragnarok once they are dead. True when it ended. With World Boss off there
        // is nothing to kill, and Ragnarok passes at once.
        private static bool TickRagnarok(RagnarokState state) {
            if (bossesRisen) {
                if (RagnarokTracker.WorldBosses.Any()) { return false; }
                Logger.LogWarning($"Ragnarok: its world bosses are dead; cycle {state.Cycle} is over.");
                EndRagnarok(state);
                return true;
            }
            if (!ValConfig.RagnarokWorldBoss.Value) {
                MessageHud.instance?.MessageAll(MessageHud.MessageType.Center, "$al_ragnarok_passes");
                Logger.LogWarning($"Ragnarok: cycle {state.Cycle} passes with no world boss.");
                EndRagnarok(state);
                return true;
            }
            RaiseWorldBosses(state);
            return false;
        }

        // Up to MaxWorldBosses, counting any still alive from before.
        private static void RaiseWorldBosses(RagnarokState state) {
            if (Time.realtimeSinceStartup < nextRaise) { return; }
            nextRaise = Time.realtimeSinceStartup + RaiseRetrySeconds;
            List<RagnarokWorldBosses.WorldBoss> risen = new List<RagnarokWorldBosses.WorldBoss>();
            Heightmap.Biome biome = Heightmap.Biome.None;
            while (RagnarokTracker.WorldBosses.Count() < ValConfig.MaxWorldBosses.Value
                && RagnarokWorldBosses.TryRaise(out RagnarokWorldBosses.WorldBoss boss, out Vector3 position)) {
                risen.Add(boss);
                biome = WorldGenerator.instance.GetBiome(position);
            }
            bossesRisen = RagnarokTracker.WorldBosses.Any();
            if (!bossesRisen) {
                Logger.LogWarning($"Ragnarok: no place for a world boss was found. Trying again in {RaiseRetrySeconds:0} seconds.");
                return;
            }
            PublishIfChanged(state);
            if (risen.Count > 0) {
                RagnarokNetwork.BroadcastWorldBosses(WorldBossNews.Risen, risen, biome);
            } else {
                MessageHud.instance?.MessageAll(MessageHud.MessageType.Center, "$al_ragnarok_begins");
            }
        }

        private static void EndRagnarok(RagnarokState state) {
            StartCycle(state, advance: true);
            PublishIfChanged(state);
        }

        // ---------------------------------------------------------------------------------------
        // Admin control and Ascension
        // ---------------------------------------------------------------------------------------

        private static bool TryGetRunningState(out RagnarokState state, out string message) {
            state = State;
            message = null;
            if (state == null) { message = "No world is loaded on this server."; return false; }
            if (!ValConfig.RagnarokEnabled.Value || !state.CycleStarted) { message = "The Ragnarok cycle is not running."; return false; }
            if (state.Phase != RagnarokPhase.Countdown) { message = "Ragnarok is already under way; it ends when its world bosses are killed."; return false; }
            return true;
        }

        internal static bool TriggerNow(out string message) {
            if (!TryGetRunningState(out RagnarokState state, out message)) { return false; }
            if (ZoneSystem.instance == null || !ZoneSystem.instance.LocationsGenerated) { message = "The world is still loading."; return false; }
            BeginRagnarok(state);
            message = "Ragnarok has begun. Its world bosses rise in the main world, and it lasts until they are killed.";
            return true;
        }

        internal static bool SetDaysLeft(float days, out string message) {
            if (!TryGetRunningState(out RagnarokState state, out message)) { return false; }
            double length = ValConfig.RagnarokCycleDays.Value * Ragnarok.DayLengthSeconds;
            double left = Math.Max(0, Math.Min(days * Ragnarok.DayLengthSeconds, length));
            state.CycleStartSeconds = Ragnarok.Now - (length - left);
            RagnarokSave.Save();
            PublishIfChanged(state);
            message = $"Ragnarok in {left / Ragnarok.DayLengthSeconds:0.##} in-game days.";
            return true;
        }

        // Brings Ragnarok closer by some in-game days, on a player's Ascension (AscensionRagnarok). It never brings
        // it closer than minDaysLeft from now: a jump that would pass the end stops there instead, so players still
        // get warning. A countdown already closer than that is left where it is. `moved` is how many days it came.
        internal static bool Advance(float days, float minDaysLeft, string reason, out float moved) {
            moved = 0f;
            if (!TryGetRunningState(out RagnarokState state, out string message)) {
                Logger.LogDebug($"{reason} did not move Ragnarok: {message}");
                return false;
            }
            if (days <= 0f) { return false; }
            double dayLength = Ragnarok.DayLengthSeconds;
            double left = CycleEnd(state) - Ragnarok.Now;
            double floor = Math.Min(left, Math.Max(0f, minDaysLeft) * dayLength);
            double after = Math.Max(left - days * dayLength, floor);
            if (after >= left) {
                Logger.LogDebug($"{reason} did not move Ragnarok: it is already {left / dayLength:0.##} in-game days away.");
                return false;
            }
            state.CycleStartSeconds -= left - after;
            RagnarokSave.Save();
            PublishIfChanged(state);
            moved = (float)((left - after) / dayLength);
            Logger.LogInfo($"{reason} brought Ragnarok {moved:0.##} in-game days closer: it is now {after / dayLength:0.##} days away.");
            return true;
        }

        // Starts the countdown over, ending Ragnarok if it is under way. A world boss already risen stays in the
        // world, and holds the next Ragnarok if it is still alive then.
        internal static bool Restart(out string message) {
            RagnarokState state = State;
            if (state == null) { message = "No world is loaded on this server."; return false; }
            StartCycle(state, advance: false);
            PublishIfChanged(state);
            message = $"The countdown starts over: {ValConfig.RagnarokCycleDays.Value} in-game days until Ragnarok.";
            return true;
        }
    }
}
