using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Timers;
using Rocket.API;
using Rocket.API.Collections;
using Rocket.API.Extensions;
using Rocket.Core;
using Rocket.Core.Commands;
using Rocket.Core.Plugins;
using Rocket.Unturned;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Events;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using Logger = Rocket.Core.Logging.Logger;

namespace Teleportation2
{
    public class Main : RocketPlugin<Configuration>
    {
        public static Main Instance { get; private set; }

        // Pending TPA requests keyed by sender SteamID.
        private readonly Dictionary<ulong, TPARequest> _requests = new Dictionary<ulong, TPARequest>();

        // Cooldown expiry time per sender SteamID.
        private readonly Dictionary<ulong, DateTime> _cooldowns = new Dictionary<ulong, DateTime>();

        // Combat / Raid mode tracking — value is the expiry DateTime
        private readonly Dictionary<ulong, DateTime> _combat = new Dictionary<ulong, DateTime>();
        private readonly Dictionary<ulong, DateTime> _raid = new Dictionary<ulong, DateTime>();

        // Storage backends (interface — backed by JSON or MySQL based on config)
        public IStorage WhitelistStore;
        public IStorage BlacklistStore;
        public IStorage AutoAcceptDisabledStore;

        // Global tick for delays, expirations, combat/raid timeouts
        private Timer _tick;

        private Color _msgColor;

        protected override void Load()
        {
            Instance = this;

            string provider = (Configuration.Instance.Database != null && Configuration.Instance.Database.Provider != null)
                ? Configuration.Instance.Database.Provider.Trim().ToLowerInvariant()
                : "json";

            if (provider == "mysql")
            {
                string conn = Configuration.Instance.Database.MySQLConnectionString;
                WhitelistStore = new MySqlStorage(conn, Configuration.Instance.Database.WhitelistTableName);
                BlacklistStore = new MySqlStorage(conn, Configuration.Instance.Database.BlacklistTableName);
                AutoAcceptDisabledStore = new MySqlStorage(conn, Configuration.Instance.Database.AutoAcceptDisabledTableName);
                Logger.Log("[Teleportation2] Using MySQL storage provider.");
            }
            else
            {
                string dataDir = Path.Combine(base.Directory, "Data");
                System.IO.Directory.CreateDirectory(dataDir);
                WhitelistStore = new JsonStorage(Path.Combine(dataDir, "Whitelists.json"));
                BlacklistStore = new JsonStorage(Path.Combine(dataDir, "Blacklists.json"));
                AutoAcceptDisabledStore = new JsonStorage(Path.Combine(dataDir, "AutoAcceptDisabled.json"));
                Logger.Log("[Teleportation2] Using JSON storage provider at " + dataDir);
            }

            _msgColor = ParseColor(Configuration.Instance.MessageColor);

            // Event hooks
            UnturnedPlayerEvents.OnPlayerDeath += OnPlayerDeath;
            U.Events.OnPlayerDisconnected += OnPlayerDisconnected;
            DamageTool.damagePlayerRequested += OnDamagePlayer;
            BarricadeManager.onDamageBarricadeRequested += OnDamageBarricade;
            StructureManager.onDamageStructureRequested += OnDamageStructure;
            R.Commands.OnExecuteCommand += OnExecuteCommand;

            // Global tick — every 1 second
            _tick = new Timer(1000);
            _tick.AutoReset = true;
            _tick.Elapsed += (s, e) =>
            {
                try { Rocket.Core.Utils.TaskDispatcher.QueueOnMainThread(OnTick); }
                catch (Exception ex) { Logger.LogException(ex, "[Teleportation2] Tick scheduling failed"); }
            };
            _tick.Start();

            Logger.Log("==================================================");
            Logger.Log("[Teleportation2] Plugin loaded");
            Logger.Log("[Teleportation2] Cooldown=" + Configuration.Instance.Cooldown.Enabled
                + " Delay=" + Configuration.Instance.Delay.Enabled
                + " Combat=" + Configuration.Instance.CombatMode.Enabled
                + " Raid=" + Configuration.Instance.RaidMode.Enabled);
            Logger.Log("==================================================");
        }

        protected override void Unload()
        {
            UnturnedPlayerEvents.OnPlayerDeath -= OnPlayerDeath;
            U.Events.OnPlayerDisconnected -= OnPlayerDisconnected;
            DamageTool.damagePlayerRequested -= OnDamagePlayer;
            BarricadeManager.onDamageBarricadeRequested -= OnDamageBarricade;
            StructureManager.onDamageStructureRequested -= OnDamageStructure;
            R.Commands.OnExecuteCommand -= OnExecuteCommand;

            if (_tick != null) { _tick.Stop(); _tick.Dispose(); _tick = null; }

            _requests.Clear();
            _cooldowns.Clear();
            _combat.Clear();
            _raid.Clear();

            Instance = null;
            Logger.Log("[Teleportation2] Plugin unloaded");
        }

        public override TranslationList DefaultTranslations
        {
            get { return TranslationsTable.Defaults(); }
        }

        // ============================================================
        // === Main tick: handle delays, expirations, combat/raid TTLs ===
        // ============================================================
        private void OnTick()
        {
            DateTime now = DateTime.UtcNow;

            // Combat/Raid expirations
            ExpireMode(_combat, Configuration.Instance.CombatMode, "CombatModeExpired", now);
            ExpireMode(_raid, Configuration.Instance.RaidMode, "RaidModeExpired", now);

            // Pending TPA requests: handle expiry, delay countdown, movement check
            List<ulong> toRemove = new List<ulong>();
            foreach (var kv in _requests)
            {
                TPARequest req = kv.Value;

                // Request not yet accepted → expire if past expiry time
                if (!req.Accepted)
                {
                    if ((now - req.CreatedAt).TotalSeconds >= Configuration.Instance.GeneralRules.RequestExpiryTime)
                    {
                        UnturnedPlayer sender = UnturnedPlayer.FromCSteamID(new CSteamID(req.SenderId));
                        if (sender != null)
                        {
                            UnturnedPlayer target = UnturnedPlayer.FromCSteamID(new CSteamID(req.TargetId));
                            string targetName = target != null ? target.CharacterName : ("(" + req.TargetId + ")");
                            Say(sender, "TPARequestExpired", targetName);
                        }
                        toRemove.Add(kv.Key);
                    }
                    continue;
                }

                // Accepted → in delay phase
                UnturnedPlayer s = UnturnedPlayer.FromCSteamID(new CSteamID(req.SenderId));
                UnturnedPlayer t = UnturnedPlayer.FromCSteamID(new CSteamID(req.TargetId));
                if (s == null || t == null) { toRemove.Add(kv.Key); continue; }

                // Movement check
                if (Configuration.Instance.GeneralRules.CancelOnSenderMove
                    && Vector3.Distance(s.Position, req.SenderStartPos) > Configuration.Instance.GeneralRules.MaxMoveDistance)
                {
                    Say(s, "TPASenderMovedSender", t.CharacterName);
                    Say(t, "TPASenderMovedTarget", s.CharacterName);
                    toRemove.Add(kv.Key);
                    continue;
                }
                if (Configuration.Instance.GeneralRules.CancelOnTargetMove
                    && Vector3.Distance(t.Position, req.TargetStartPos) > Configuration.Instance.GeneralRules.MaxMoveDistance)
                {
                    Say(s, "TPATargetMovedSender", t.CharacterName);
                    Say(t, "TPATargetMovedTarget", s.CharacterName);
                    toRemove.Add(kv.Key);
                    continue;
                }

                req.RemainingSeconds--;

                // Countdown chat
                if (req.RemainingSeconds > 0)
                {
                    if (Configuration.Instance.Delay.CountdownSenderInChat)
                        Say(s, "TPADelaySender", t.CharacterName, FormatTime(req.RemainingSeconds));
                    if (Configuration.Instance.Delay.CountdownTargetInChat)
                        Say(t, "TPADelayTarget", s.CharacterName, FormatTime(req.RemainingSeconds));
                }
                else
                {
                    // Time to teleport
                    DoTeleport(s, t);
                    toRemove.Add(kv.Key);
                }
            }
            foreach (var id in toRemove) _requests.Remove(id);
        }

        private void ExpireMode(Dictionary<ulong, DateTime> map, CombatSection sec, string expiredKey, DateTime now)
        {
            List<ulong> toClear = new List<ulong>();
            foreach (var kv in map)
                if (now >= kv.Value) toClear.Add(kv.Key);
            foreach (var id in toClear)
            {
                map.Remove(id);
                if (sec.NotifyWhenExpired)
                {
                    UnturnedPlayer p = UnturnedPlayer.FromCSteamID(new CSteamID(id));
                    if (p != null) Say(p, expiredKey);
                }
            }
        }

        // ============================================================
        // === TPA flow: send / accept / cancel / deny / do_teleport ===
        // ============================================================
        public void HandleTpaSend(UnturnedPlayer sender, UnturnedPlayer target)
        {
            if (sender == null || target == null) return;
            ulong sid = sender.CSteamID.m_SteamID;
            ulong tid = target.CSteamID.m_SteamID;

            if (sid == tid) { Say(sender, "TPABlockYourself"); return; }

            // Already-sent check
            if (_requests.ContainsKey(sid) && _requests[sid].TargetId == tid)
            { Say(sender, "TPAAlreadySent", target.CharacterName); return; }

            // Already mid-teleport
            if (_requests.ContainsKey(sid) && _requests[sid].Accepted)
            { Say(sender, "TPABlockTeleporting"); return; }

            // Separate permission check
            if (Configuration.Instance.GeneralRules.EnableSeparatePermissions)
            {
                if (!sender.HasPermission("tpa.send")) { Say(sender, "TPASendNoPermission"); return; }
                if (!target.HasPermission("tpa.accept"))
                { Say(sender, "TPASendBlockTargetNoPermission", target.CharacterName); return; }
            }

            // Dead checks
            if (target.Dead) { Say(sender, "TPABlockDead", target.CharacterName); return; }
            if (sender.Dead) return;

            // Blacklist
            if (Configuration.Instance.Blacklist.Enabled && BlacklistStore.Contains(tid, sid))
            { Say(sender, "TPABlockBlacklist", target.CharacterName); return; }

            // Combat/Raid escape
            if (IsInCombat(sid) && Configuration.Instance.CombatMode.BlockTPAEscape && !CombatBypass(sender))
            { Say(sender, "TPASendBlockCombatEscape"); return; }
            if (IsInRaid(sid) && Configuration.Instance.RaidMode.BlockTPAEscape && !RaidBypass(sender))
            { Say(sender, "TPASendBlockRaidEscape"); return; }

            // Combat/Raid support
            if (IsInCombat(tid) && Configuration.Instance.CombatMode.BlockTPASupport)
            { Say(sender, "TPASendBlockCombatSupport", target.CharacterName); return; }
            if (IsInRaid(tid) && Configuration.Instance.RaidMode.BlockTPASupport)
            { Say(sender, "TPASendBlockRaidSupport", target.CharacterName); return; }

            // From-* general rules
            if (Configuration.Instance.GeneralRules.BlockFromVehicles && sender.Player.movement.getVehicle() != null)
            { Say(sender, "TPABlockFromVehicle"); return; }
            if (Configuration.Instance.GeneralRules.BlockFromUnderground && IsUnderground(sender))
            { Say(sender, "TPABlockFromUnderground"); return; }
            if (Configuration.Instance.GeneralRules.BlockFromDeadzone && IsInDeadzone(sender))
            { Say(sender, "TPABlockFromDeadzone"); return; }

            // Cooldown
            int cooldownRemaining = GetCooldownRemaining(sender);
            if (cooldownRemaining > 0)
            { Say(sender, "TPACooldown", FormatTime(cooldownRemaining)); return; }

            // Auto-accept: same group + tpa.groupaccept perm + autoaccept enabled
            bool autoAccept = false;
            if (Configuration.Instance.Whitelist.Enabled
                && Configuration.Instance.Whitelist.WhitelistGroupMembers
                && IsSameGroup(sender, target)
                && !AutoAcceptDisabledStore.Contains(tid, 0)
                && (!Configuration.Instance.GeneralRules.EnableSeparatePermissions
                    || target.HasPermission("tpa.groupaccept")))
                autoAccept = true;

            if (Configuration.Instance.Whitelist.Enabled
                && Configuration.Instance.Whitelist.WhitelistAdmins
                && target.IsAdmin)
                autoAccept = true;

            // Whitelist match
            if (Configuration.Instance.Whitelist.Enabled && WhitelistStore.Contains(tid, sid))
                autoAccept = true;

            // Create the request
            TPARequest req = new TPARequest
            {
                SenderId = sid,
                TargetId = tid,
                CreatedAt = DateTime.UtcNow,
                Accepted = false
            };
            _requests[sid] = req;

            Say(sender, "TPARequestSent", target.CharacterName);
            Say(target, "TPARequestReceived", sender.CharacterName);
            SendEffect(target, Configuration.Instance.Effects.ReceivedTPAEffectId);

            if (autoAccept) HandleTpaAccept(target, sender);
        }

        public void HandleTpaAccept(UnturnedPlayer target, UnturnedPlayer specificSender)
        {
            if (target == null) return;
            ulong tid = target.CSteamID.m_SteamID;

            TPARequest req = FindRequestForTarget(tid, specificSender == null ? (ulong?)null : specificSender.CSteamID.m_SteamID);
            if (req == null)
            {
                if (specificSender != null) Say(target, "TPARequestNotFound", specificSender.CharacterName);
                else Say(target, "TPANoPendingRequests");
                return;
            }

            UnturnedPlayer sender = UnturnedPlayer.FromCSteamID(new CSteamID(req.SenderId));
            if (sender == null) { _requests.Remove(req.SenderId); return; }

            // Dead checks at accept time
            if (sender.Dead) { Say(target, "TPAAcceptBlockDead", sender.CharacterName); _requests.Remove(req.SenderId); return; }

            // Combat/Raid blocks at accept time
            if (IsInCombat(sender.CSteamID.m_SteamID) && Configuration.Instance.CombatMode.BlockTPAEscape && !CombatBypass(sender))
            { Say(target, "TPAAcceptBlockCombatEscape", sender.CharacterName); return; }
            if (IsInCombat(tid) && Configuration.Instance.CombatMode.BlockTPASupport && !CombatBypass(target))
            { Say(target, "TPAAcceptBlockCombatSupport"); return; }
            if (IsInRaid(sender.CSteamID.m_SteamID) && Configuration.Instance.RaidMode.BlockTPAEscape && !RaidBypass(sender))
            { Say(target, "TPAAcceptBlockRaidEscape", sender.CharacterName); return; }
            if (IsInRaid(tid) && Configuration.Instance.RaidMode.BlockTPASupport && !RaidBypass(target))
            { Say(target, "TPAAcceptBlockRaidSupport"); return; }

            // Mark as accepted, start delay countdown
            req.Accepted = true;
            req.RemainingSeconds = GetDelayForPlayer(sender);
            req.SenderStartPos = sender.Position;
            req.TargetStartPos = target.Position;

            SendEffect(sender, Configuration.Instance.Effects.AcceptedTPAEffectId);

            // Start cooldown for the sender
            ApplyCooldown(sender);

            if (req.RemainingSeconds <= 0)
            {
                DoTeleport(sender, target);
                _requests.Remove(req.SenderId);
                return;
            }

            // Initial countdown announce
            if (Configuration.Instance.Delay.CountdownSenderInChat)
                Say(sender, "TPADelaySender", target.CharacterName, FormatTime(req.RemainingSeconds));
            if (Configuration.Instance.Delay.CountdownTargetInChat)
                Say(target, "TPADelayTarget", sender.CharacterName, FormatTime(req.RemainingSeconds));
        }

        public void HandleTpaCancel(UnturnedPlayer sender, UnturnedPlayer specificTarget)
        {
            if (sender == null) return;
            ulong sid = sender.CSteamID.m_SteamID;
            TPARequest req;
            if (!_requests.TryGetValue(sid, out req))
            {
                if (specificTarget != null) Say(sender, "TPACancelRequestNotFound", specificTarget.CharacterName);
                else Say(sender, "TPACancelNoRequests");
                return;
            }
            if (specificTarget != null && req.TargetId != specificTarget.CSteamID.m_SteamID)
            { Say(sender, "TPACancelRequestNotFound", specificTarget.CharacterName); return; }

            UnturnedPlayer target = UnturnedPlayer.FromCSteamID(new CSteamID(req.TargetId));
            string tname = target != null ? target.CharacterName : ("(" + req.TargetId + ")");

            _requests.Remove(sid);
            Say(sender, "TPARequestCanceledSender", tname);
            if (target != null) Say(target, "TPARequestCanceledTarget", sender.CharacterName);
            SendEffect(sender, Configuration.Instance.Effects.CanceledTPAEffectId);

            if (Configuration.Instance.Cooldown.Enabled && Configuration.Instance.Cooldown.ResetWhenCanceled)
                _cooldowns.Remove(sid);
        }

        public void HandleTpaDeny(UnturnedPlayer target, UnturnedPlayer specificSender)
        {
            if (target == null) return;
            ulong tid = target.CSteamID.m_SteamID;
            TPARequest req = FindRequestForTarget(tid, specificSender == null ? (ulong?)null : specificSender.CSteamID.m_SteamID);
            if (req == null)
            {
                if (specificSender != null) Say(target, "TPADenyRequestNotFound", specificSender.CharacterName);
                else Say(target, "TPADenyNoRequests");
                return;
            }

            UnturnedPlayer sender = UnturnedPlayer.FromCSteamID(new CSteamID(req.SenderId));
            _requests.Remove(req.SenderId);

            string sname = sender != null ? sender.CharacterName : ("(" + req.SenderId + ")");
            Say(target, "TPARequestDeniedTarget", sname);
            if (sender != null)
            {
                Say(sender, "TPARequestDeniedSender", target.CharacterName);
                SendEffect(sender, Configuration.Instance.Effects.DeniedTPAEffectId);
            }
        }

        private void DoTeleport(UnturnedPlayer sender, UnturnedPlayer target)
        {
            try
            {
                // Re-check rules before teleport
                if (sender.Dead || target.Dead) return;

                if (Configuration.Instance.GeneralRules.BlockFromVehicles && sender.Player.movement.getVehicle() != null)
                { Say(sender, "TPABlockFromVehicleSender", target.CharacterName); Say(target, "TPABlockFromVehicleTarget", sender.CharacterName); return; }
                if (Configuration.Instance.GeneralRules.BlockToVehicles && target.Player.movement.getVehicle() != null)
                { Say(sender, "TPABlockToVehicleSender", target.CharacterName); Say(target, "TPABlockToVehicleTarget", sender.CharacterName); return; }

                Vector3 fromPos = sender.Position;
                Vector3 toPos = target.Position;

                if (Configuration.Instance.GeneralRules.UseUnsafeTeleport)
                    sender.Player.teleportToLocationUnsafe(toPos, target.Rotation);
                else
                    sender.Teleport(toPos, target.Rotation);

                Say(sender, "TPASuccessSender", target.CharacterName);
                Say(target, "TPASuccessTarget", sender.CharacterName);

                // Visual effects (broadcast to all players)
                SendEffectAt(fromPos, Configuration.Instance.Effects.TeleportFromEffectId);
                SendEffectAt(toPos, Configuration.Instance.Effects.TeleportToEffectId);
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "[Teleportation2] DoTeleport failed");
                Say(sender, "TPAFailSender", target.CharacterName);
                Say(target, "TPAFailTarget", sender.CharacterName);
            }
        }

        // ============================================================
        // === Helpers ================================================
        // ============================================================
        private TPARequest FindRequestForTarget(ulong tid, ulong? specificSender)
        {
            foreach (var kv in _requests)
            {
                if (kv.Value.TargetId != tid) continue;
                if (specificSender.HasValue && kv.Key != specificSender.Value) continue;
                return kv.Value;
            }
            return null;
        }

        public List<TPARequest> GetPendingFor(ulong tid)
        {
            List<TPARequest> result = new List<TPARequest>();
            foreach (var kv in _requests)
                if (kv.Value.TargetId == tid && !kv.Value.Accepted)
                    result.Add(kv.Value);
            return result;
        }

        private bool IsSameGroup(UnturnedPlayer a, UnturnedPlayer b)
        {
            try
            {
                ulong ga = a.Player.quests.groupID.m_SteamID;
                ulong gb = b.Player.quests.groupID.m_SteamID;
                return ga != 0 && ga == gb;
            }
            catch { return false; }
        }

        private bool IsUnderground(UnturnedPlayer p)
        {
            // Best-effort: Unturned doesn't expose a stable public API for
            // "is in the underground". If you don't use Hawaii/cave maps,
            // leave BlockFromUnderground / BlockToUnderground off.
            return false;
        }

        private bool IsInDeadzone(UnturnedPlayer p)
        {
            try
            {
                // PlayerLife exposes an isInDeadzone-like field on some versions.
                // Fall back to false if not available.
                return p.Player.life.isBleeding && false; // disabled — no public API
            }
            catch { return false; }
        }

        private int GetCooldownRemaining(UnturnedPlayer sender)
        {
            if (!Configuration.Instance.Cooldown.Enabled) return 0;
            if (sender.IsAdmin && !Configuration.Instance.Cooldown.EnabledForAdmins) return 0;
            DateTime expiry;
            if (!_cooldowns.TryGetValue(sender.CSteamID.m_SteamID, out expiry)) return 0;
            int remaining = (int)Math.Ceiling((expiry - DateTime.UtcNow).TotalSeconds);
            return Math.Max(0, remaining);
        }

        private void ApplyCooldown(UnturnedPlayer sender)
        {
            if (!Configuration.Instance.Cooldown.Enabled) return;
            if (sender.IsAdmin && !Configuration.Instance.Cooldown.EnabledForAdmins) return;
            int seconds = Configuration.Instance.Cooldown.DefaultCooldown;
            if (Configuration.Instance.Cooldown.VIPCooldowns != null)
                foreach (var vip in Configuration.Instance.Cooldown.VIPCooldowns)
                    if (!string.IsNullOrEmpty(vip.Permission) && sender.HasPermission(vip.Permission) && vip.Cooldown < seconds)
                        seconds = vip.Cooldown;
            _cooldowns[sender.CSteamID.m_SteamID] = DateTime.UtcNow.AddSeconds(seconds);
        }

        private int GetDelayForPlayer(UnturnedPlayer p)
        {
            if (!Configuration.Instance.Delay.Enabled) return 0;
            if (p.IsAdmin && Configuration.Instance.Delay.AdminHasZeroDelay) return 0;
            int delay = Configuration.Instance.Delay.DefaultDelay;
            if (Configuration.Instance.Delay.VIPDelays != null)
                foreach (var vip in Configuration.Instance.Delay.VIPDelays)
                    if (!string.IsNullOrEmpty(vip.Permission) && p.HasPermission(vip.Permission) && vip.Delay < delay)
                        delay = vip.Delay;
            return delay;
        }

        public bool IsInCombat(ulong id) { return _combat.ContainsKey(id) && _combat[id] > DateTime.UtcNow; }
        public bool IsInRaid(ulong id) { return _raid.ContainsKey(id) && _raid[id] > DateTime.UtcNow; }
        private bool CombatBypass(UnturnedPlayer p) { return Configuration.Instance.CombatMode.BypassAdmin && p.IsAdmin; }
        private bool RaidBypass(UnturnedPlayer p) { return Configuration.Instance.RaidMode.BypassAdmin && p.IsAdmin; }

        private void EnterCombat(UnturnedPlayer p)
        {
            if (p == null || !Configuration.Instance.CombatMode.Enabled) return;
            ulong id = p.CSteamID.m_SteamID;
            bool fresh = !IsInCombat(id);
            _combat[id] = DateTime.UtcNow.AddSeconds(Configuration.Instance.CombatMode.Duration);
            if (fresh && Configuration.Instance.CombatMode.NotifyWhenStarted) Say(p, "CombatModeStarted");
        }

        private void EnterRaid(UnturnedPlayer p)
        {
            if (p == null || !Configuration.Instance.RaidMode.Enabled) return;
            ulong id = p.CSteamID.m_SteamID;
            bool fresh = !IsInRaid(id);
            _raid[id] = DateTime.UtcNow.AddSeconds(Configuration.Instance.RaidMode.Duration);
            if (fresh && Configuration.Instance.RaidMode.NotifyWhenStarted) Say(p, "RaidModeStarted");
        }

        // ============================================================
        // === Event handlers =========================================
        // ============================================================
        private void OnPlayerDeath(UnturnedPlayer player, EDeathCause cause, ELimb limb, CSteamID murderer)
        {
            ulong id = player.CSteamID.m_SteamID;

            // Cancel any active request involving this player
            List<ulong> toRemove = new List<ulong>();
            foreach (var kv in _requests)
            {
                if (kv.Value.SenderId == id || kv.Value.TargetId == id)
                {
                    UnturnedPlayer s = UnturnedPlayer.FromCSteamID(new CSteamID(kv.Value.SenderId));
                    UnturnedPlayer t = UnturnedPlayer.FromCSteamID(new CSteamID(kv.Value.TargetId));
                    if (kv.Value.SenderId == id)
                    {
                        if (s != null) Say(s, "TPASenderDeathCanceledSender", t != null ? t.CharacterName : "?");
                        if (t != null) Say(t, "TPASenderDeathCanceledTarget", s != null ? s.CharacterName : "?");
                    }
                    else
                    {
                        if (s != null) Say(s, "TPATargetDeathCanceledSender", t != null ? t.CharacterName : "?");
                        if (t != null) Say(t, "TPATargetDeathCanceledTarget", s != null ? s.CharacterName : "?");
                    }
                    toRemove.Add(kv.Key);
                }
            }
            foreach (var k in toRemove) _requests.Remove(k);

            if (Configuration.Instance.Cooldown.ResetOnDeath) _cooldowns.Remove(id);
            if (Configuration.Instance.CombatMode.ResetOnDeath) _combat.Remove(id);
            if (Configuration.Instance.RaidMode.ResetOnDeath) _raid.Remove(id);
        }

        private void OnPlayerDisconnected(UnturnedPlayer player)
        {
            ulong id = player.CSteamID.m_SteamID;
            List<ulong> toRemove = new List<ulong>();
            foreach (var kv in _requests)
            {
                if (kv.Value.SenderId == id || kv.Value.TargetId == id)
                {
                    UnturnedPlayer s = UnturnedPlayer.FromCSteamID(new CSteamID(kv.Value.SenderId));
                    UnturnedPlayer t = UnturnedPlayer.FromCSteamID(new CSteamID(kv.Value.TargetId));
                    if (kv.Value.SenderId == id && t != null) Say(t, "TPASenderExitCanceledTarget", player.CharacterName);
                    if (kv.Value.TargetId == id && s != null) Say(s, "TPATargetExitCanceledSender", player.CharacterName);
                    toRemove.Add(kv.Key);
                }
            }
            foreach (var k in toRemove) _requests.Remove(k);
        }

        private void OnDamagePlayer(ref DamagePlayerParameters parameters, ref bool shouldAllow)
        {
            if (!shouldAllow) return;
            if (parameters.cause == EDeathCause.SENTRY || parameters.cause == EDeathCause.LANDMINE
                || parameters.cause == EDeathCause.SHRED || parameters.cause == EDeathCause.CHARGE)
                return;
            CSteamID killer = parameters.killer;
            if (killer == CSteamID.Nil || killer.m_SteamID == 0) return;
            UnturnedPlayer attacker = UnturnedPlayer.FromCSteamID(killer);
            UnturnedPlayer victim = UnturnedPlayer.FromPlayer(parameters.player);
            if (attacker == null || victim == null) return;
            if (attacker.CSteamID == victim.CSteamID) return;
            EnterCombat(attacker);
            EnterCombat(victim);
        }

        private void OnDamageBarricade(CSteamID instigatorSteamID, Transform barricadeTransform,
            ref ushort pendingTotalDamage, ref bool shouldAllow, EDamageOrigin damageOrigin)
        {
            if (!shouldAllow) return;
            if (instigatorSteamID == CSteamID.Nil || instigatorSteamID.m_SteamID == 0) return;
            UnturnedPlayer p = UnturnedPlayer.FromCSteamID(instigatorSteamID);
            if (p == null) return;
            EnterRaid(p);
        }

        private void OnDamageStructure(CSteamID instigatorSteamID, Transform structureTransform,
            ref ushort pendingTotalDamage, ref bool shouldAllow, EDamageOrigin damageOrigin)
        {
            if (!shouldAllow) return;
            if (instigatorSteamID == CSteamID.Nil || instigatorSteamID.m_SteamID == 0) return;
            UnturnedPlayer p = UnturnedPlayer.FromCSteamID(instigatorSteamID);
            if (p == null) return;
            EnterRaid(p);
        }

        private void OnExecuteCommand(IRocketPlayer caller, IRocketCommand command, ref bool cancel)
        {
            if (caller == null || !(caller is UnturnedPlayer)) return;
            UnturnedPlayer p = (UnturnedPlayer)caller;
            ulong id = p.CSteamID.m_SteamID;
            string name = command.Name.ToLowerInvariant();

            if (IsInCombat(id) && Configuration.Instance.CombatMode.BlockedCommands != null
                && Configuration.Instance.CombatMode.BlockedCommands.Any(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase))
                && !CombatBypass(p))
            { Say(p, "CombatModeCommandBlocked", name); cancel = true; return; }

            if (IsInRaid(id) && Configuration.Instance.RaidMode.BlockedCommands != null
                && Configuration.Instance.RaidMode.BlockedCommands.Any(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase))
                && !RaidBypass(p))
            { Say(p, "RaidModeCommandBlocked", name); cancel = true; }
        }

        // ============================================================
        // === Chat / Effect helpers ==================================
        // ============================================================
        public void Say(IRocketPlayer to, string key, params object[] args)
        {
            string template = Translate(key);
            string msg;
            try { msg = args.Length > 0 ? string.Format(template, args) : template; } catch { msg = template; }
            UnturnedChat.Say(to, msg, _msgColor);
        }

        public string Translate(string key, params object[] args)
        {
            string t = TranslationsTable.Get(key);
            try { return args.Length > 0 ? string.Format(t, args) : t; } catch { return t; }
        }

        public string FormatTime(int seconds)
        {
            return seconds == 1
                ? string.Format(Translate("TimeSecondFormat"), seconds)
                : string.Format(Translate("TimeSecondsFormat"), seconds);
        }

        private void SendEffect(UnturnedPlayer to, ushort id)
        {
            if (id == 0 || to == null) return;
            try { EffectManager.sendEffect(id, to.CSteamID, to.Position); } catch { }
        }

        private void SendEffectAt(Vector3 point, ushort id)
        {
            if (id == 0) return;
            try { EffectManager.sendEffect(id, 128f, point); } catch { }
        }

        private Color ParseColor(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            try
            {
                string s = hex.Trim();
                if (s.StartsWith("#")) s = s.Substring(1);
                if (s.Length != 6 && s.Length != 8) return Color.white;
                int r = Convert.ToInt32(s.Substring(0, 2), 16);
                int g = Convert.ToInt32(s.Substring(2, 2), 16);
                int b = Convert.ToInt32(s.Substring(4, 2), 16);
                int a = s.Length == 8 ? Convert.ToInt32(s.Substring(6, 2), 16) : 255;
                return new Color(r / 255f, g / 255f, b / 255f, a / 255f);
            }
            catch { return Color.white; }
        }

        public UnturnedPlayer FindPlayer(string nameOrId)
        {
            if (string.IsNullOrEmpty(nameOrId)) return null;
            ulong id;
            if (ulong.TryParse(nameOrId, out id))
            {
                UnturnedPlayer byId = UnturnedPlayer.FromCSteamID(new CSteamID(id));
                if (byId != null) return byId;
            }
            UnturnedPlayer best = null;
            int bestScore = int.MaxValue;
            string needle = nameOrId.ToLowerInvariant();
            foreach (SteamPlayer sp in Provider.clients)
            {
                UnturnedPlayer up = UnturnedPlayer.FromSteamPlayer(sp);
                if (up == null) continue;
                string n = up.CharacterName.ToLowerInvariant();
                if (n == needle) return up;
                int idx = n.IndexOf(needle, StringComparison.Ordinal);
                if (idx >= 0 && idx < bestScore) { bestScore = idx; best = up; }
            }
            return best;
        }
    }

    public class TPARequest
    {
        public ulong SenderId;
        public ulong TargetId;
        public DateTime CreatedAt;
        public bool Accepted;
        public int RemainingSeconds;
        public Vector3 SenderStartPos;
        public Vector3 TargetStartPos;
    }
}
