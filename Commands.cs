using System.Collections.Generic;
using Rocket.API;
using Rocket.Unturned.Player;
using UnityEngine;
using Rocket.Unturned.Chat;

namespace Teleportation2
{
    // The single /tpa command dispatches to all subcommands (accept/cancel/deny/whitelist/blacklist/autoaccept).
    public class CommandTpa : IRocketCommand
    {
        public AllowedCaller AllowedCaller { get { return AllowedCaller.Player; } }
        public string Name { get { return "tpa"; } }
        public string Help { get { return "Teleport-to-another-player request system"; } }
        public string Syntax { get { return "<player> | a [player] | c [player] | d [player] | whitelist ... | blacklist ... | autoaccept"; } }
        public List<string> Aliases { get { return new List<string>(); } }
        public List<string> Permissions { get { return new List<string> { "tpa" }; } }

        public void Execute(IRocketPlayer caller, string[] command)
        {
            UnturnedPlayer player = caller as UnturnedPlayer;
            if (player == null) return;
            if (Main.Instance == null) return;

            if (command.Length == 0) { ShowHelp(player); return; }

            string sub = command[0].ToLowerInvariant();
            string[] rest = new string[command.Length - 1];
            for (int i = 1; i < command.Length; i++) rest[i - 1] = command[i];

            switch (sub)
            {
                case "a":
                case "accept":
                    HandleAccept(player, rest);
                    return;
                case "c":
                case "cancel":
                    HandleCancel(player, rest);
                    return;
                case "d":
                case "deny":
                    HandleDeny(player, rest);
                    return;
                case "whitelist":
                    HandleWhitelist(player, rest);
                    return;
                case "blacklist":
                    HandleBlacklist(player, rest);
                    return;
                case "autoaccept":
                    HandleAutoAccept(player);
                    return;
                case "help":
                    ShowHelp(player);
                    return;
                default:
                    // Treat as player name → send TPA
                    SendRequest(player, command[0]);
                    return;
            }
        }

        // ---------- helpers ----------

        private void ShowHelp(UnturnedPlayer p)
        {
            Main.Instance.Say(p, "TPAHelpHeader");
            Main.Instance.Say(p, "TPAHelpItem1");
            Main.Instance.Say(p, "TPAHelpItem2");
            Main.Instance.Say(p, "TPAHelpItem3");
            Main.Instance.Say(p, "TPAHelpItem4");
        }

        private void SendRequest(UnturnedPlayer sender, string targetName)
        {
            UnturnedPlayer target = Main.Instance.FindPlayer(targetName);
            if (target == null) { Main.Instance.Say(sender, "PlayerNotFound", targetName); return; }
            Main.Instance.HandleTpaSend(sender, target);
        }

        private void HandleAccept(UnturnedPlayer target, string[] args)
        {
            UnturnedPlayer specific = null;
            if (args.Length > 0)
            {
                specific = Main.Instance.FindPlayer(args[0]);
                if (specific == null) { Main.Instance.Say(target, "PlayerNotFound", args[0]); return; }
            }
            else
            {
                // No arg: list pending if more than one, else auto-pick the only one
                var pending = Main.Instance.GetPendingFor(target.CSteamID.m_SteamID);
                if (pending.Count == 0) { Main.Instance.Say(target, "TPANoPendingRequests"); return; }
                if (pending.Count > 1)
                {
                    Main.Instance.Say(target, "TPAPendingRequests");
                    int idx = 1;
                    foreach (var r in pending)
                    {
                        UnturnedPlayer s = UnturnedPlayer.FromCSteamID(new Steamworks.CSteamID(r.SenderId));
                        Main.Instance.Say(target, "TPAPendingRequestsItem", idx++, s != null ? s.CharacterName : ("(" + r.SenderId + ")"));
                    }
                    return;
                }
                specific = UnturnedPlayer.FromCSteamID(new Steamworks.CSteamID(pending[0].SenderId));
            }
            Main.Instance.HandleTpaAccept(target, specific);
        }

        private void HandleCancel(UnturnedPlayer sender, string[] args)
        {
            UnturnedPlayer specific = null;
            if (args.Length > 0)
            {
                specific = Main.Instance.FindPlayer(args[0]);
                if (specific == null) { Main.Instance.Say(sender, "PlayerNotFound", args[0]); return; }
            }
            Main.Instance.HandleTpaCancel(sender, specific);
        }

        private void HandleDeny(UnturnedPlayer target, string[] args)
        {
            UnturnedPlayer specific = null;
            if (args.Length > 0)
            {
                specific = Main.Instance.FindPlayer(args[0]);
                if (specific == null) { Main.Instance.Say(target, "PlayerNotFound", args[0]); return; }
            }
            Main.Instance.HandleTpaDeny(target, specific);
        }

        // ---------- whitelist ----------
        private void HandleWhitelist(UnturnedPlayer player, string[] args)
        {
            if (!Main.Instance.Configuration.Instance.Whitelist.Enabled)
            { Main.Instance.Say(player, "TPAWhitelistDisabled"); return; }

            if (args.Length == 0) { Main.Instance.Say(player, "TPAWhitelistAddInvalid"); return; }
            string action = args[0].ToLowerInvariant();

            if (action == "list")
            {
                var ids = Main.Instance.WhitelistStore.List(player.CSteamID.m_SteamID);
                if (ids.Count == 0) { Main.Instance.Say(player, "TPAWhitelistListEmpty"); return; }
                Main.Instance.Say(player, "TPAWhitelistListHeader", ids.Count);
                int i = 1;
                foreach (var id in ids) Main.Instance.Say(player, "TPAWhitelistListItem", i++, id.ToString());
                return;
            }

            if (action == "remove")
            {
                if (args.Length < 2) { Main.Instance.Say(player, "TPAWhitelistRemoveInvalid"); return; }
                UnturnedPlayer t = Main.Instance.FindPlayer(args[1]);
                ulong tid = (t != null) ? t.CSteamID.m_SteamID : 0;
                if (tid == 0 && !ulong.TryParse(args[1], out tid)) { Main.Instance.Say(player, "PlayerNotFound", args[1]); return; }
                if (Main.Instance.WhitelistStore.Remove(player.CSteamID.m_SteamID, tid))
                    Main.Instance.Say(player, "TPAWhitelistRemoveSuccess", t != null ? t.CharacterName : tid.ToString());
                else
                    Main.Instance.Say(player, "TPAWhitelistRemoveNotFound", t != null ? t.CharacterName : tid.ToString());
                return;
            }

            // Add
            UnturnedPlayer target = Main.Instance.FindPlayer(args[0]);
            ulong targetId = (target != null) ? target.CSteamID.m_SteamID : 0;
            if (targetId == 0 && !ulong.TryParse(args[0], out targetId)) { Main.Instance.Say(player, "PlayerNotFound", args[0]); return; }
            if (targetId == player.CSteamID.m_SteamID) { Main.Instance.Say(player, "TPAWhitelistAddYourself"); return; }
            if (!Main.Instance.WhitelistStore.Add(player.CSteamID.m_SteamID, targetId))
                Main.Instance.Say(player, "TPAWhitelistAddAlready", target != null ? target.CharacterName : targetId.ToString());
            else
                Main.Instance.Say(player, "TPAWhitelistAddSuccess", target != null ? target.CharacterName : targetId.ToString());
        }

        // ---------- blacklist ----------
        private void HandleBlacklist(UnturnedPlayer player, string[] args)
        {
            if (!Main.Instance.Configuration.Instance.Blacklist.Enabled)
            { Main.Instance.Say(player, "TPABlacklistDisabled"); return; }

            if (args.Length == 0) { Main.Instance.Say(player, "TPABlacklistAddInvalid"); return; }
            string action = args[0].ToLowerInvariant();

            if (action == "list")
            {
                var ids = Main.Instance.BlacklistStore.List(player.CSteamID.m_SteamID);
                if (ids.Count == 0) { Main.Instance.Say(player, "TPABlacklistListEmpty"); return; }
                Main.Instance.Say(player, "TPABlacklistListHeader", ids.Count);
                int i = 1;
                foreach (var id in ids) Main.Instance.Say(player, "TPABlacklistListItem", i++, id.ToString());
                return;
            }

            if (action == "remove")
            {
                if (args.Length < 2) { Main.Instance.Say(player, "TPABlacklistRemoveInvalid"); return; }
                UnturnedPlayer t = Main.Instance.FindPlayer(args[1]);
                ulong tid = (t != null) ? t.CSteamID.m_SteamID : 0;
                if (tid == 0 && !ulong.TryParse(args[1], out tid)) { Main.Instance.Say(player, "PlayerNotFound", args[1]); return; }
                if (Main.Instance.BlacklistStore.Remove(player.CSteamID.m_SteamID, tid))
                    Main.Instance.Say(player, "TPABlacklistRemoveSuccess", t != null ? t.CharacterName : tid.ToString());
                else
                    Main.Instance.Say(player, "TPABlacklistRemoveNotFound", t != null ? t.CharacterName : tid.ToString());
                return;
            }

            UnturnedPlayer target = Main.Instance.FindPlayer(args[0]);
            ulong targetId = (target != null) ? target.CSteamID.m_SteamID : 0;
            if (targetId == 0 && !ulong.TryParse(args[0], out targetId)) { Main.Instance.Say(player, "PlayerNotFound", args[0]); return; }
            if (targetId == player.CSteamID.m_SteamID) { Main.Instance.Say(player, "TPABlacklistAddYourself"); return; }
            if (!Main.Instance.BlacklistStore.Add(player.CSteamID.m_SteamID, targetId))
                Main.Instance.Say(player, "TPABlacklistAddAlready", target != null ? target.CharacterName : targetId.ToString());
            else
                Main.Instance.Say(player, "TPABlacklistAddSuccess", target != null ? target.CharacterName : targetId.ToString());
        }

        // ---------- autoaccept toggle ----------
        // Stored as: target id 0 in AutoAcceptDisabledStore[playerId] means "disabled"
        private void HandleAutoAccept(UnturnedPlayer player)
        {
            ulong id = player.CSteamID.m_SteamID;
            bool wasDisabled = Main.Instance.AutoAcceptDisabledStore.Contains(id, 0);
            if (wasDisabled)
            {
                Main.Instance.AutoAcceptDisabledStore.Remove(id, 0);
                Main.Instance.Say(player, "TPAAutoAcceptOn");
            }
            else
            {
                Main.Instance.AutoAcceptDisabledStore.Add(id, 0);
                Main.Instance.Say(player, "TPAAutoAcceptOff");
            }
        }
    }
}
