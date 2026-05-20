using System.Collections.Generic;
using Rocket.API.Collections;

namespace Teleportation2
{
    // Centralizes the long translation table away from Main.cs.
    public static class TranslationsTable
    {
        private static Dictionary<string, string> _table;

        private static TranslationList _list;

        private static void Add(string k, string v) { _list.Add(k, v); _table[k] = v; }

        public static TranslationList Defaults()
        {
            _list = new TranslationList();
            _table = new Dictionary<string, string>();

            Add("CombatModeStarted", "Combat mode started");
            Add("RaidModeStarted", "Raid mode started");
            Add("CombatModeExpired", "Combat mode expired");
            Add("RaidModeExpired", "Raid mode expired");
            Add("TPARequestSent", "You sent a TPA request to {0}!");
            Add("TPARequestReceived", "You received a TPA request from {0}!");
            Add("TPARequestExpired", "Your TPA request to {0} expired!");
            Add("TimeSecondsFormat", "{0} seconds");
            Add("TimeSecondFormat", "{0} second");
            Add("TPACooldown", "You have to wait {0} to send a TPA request again.");
            Add("TPABlockYourself", "You can't send a TPA request to yourself.");
            Add("TPABlockFromVehicle", "You can't send a request while you are in a vehicle!");
            Add("TPABlockFromUnderground", "You can't send a request while you are in the underground!");
            Add("TPABlockFromDeadzone", "You can't send a request while you are in the deadzone!");
            Add("TPASendBlockCombatEscape", "You can't send a request while you are in the combat mode!");
            Add("TPASendBlockCombatSupport", "You can't send a request to {0} because they are in the combat mode!");
            Add("TPASendBlockRaidEscape", "You can't send a request while you are in the raid mode!");
            Add("TPASendBlockRaidSupport", "You can't send a request to {0} because they are in the raid mode!");
            Add("TPASendBlockTargetNoPermission", "You can't send a request to {0} because they have no permission to accept it.");
            Add("TPAAcceptBlockCombatEscape", "You can't accept the request, because {0} is in the combat mode!");
            Add("TPAAcceptBlockCombatSupport", "You can't accept the request while you are in the combat mode!");
            Add("TPAAcceptBlockRaidEscape", "You can't accept the request, because {0} is in the raid mode!");
            Add("TPAAcceptBlockRaidSupport", "You can't accept the request while you are in the raid mode!");
            Add("TPAAcceptBlockDead", "You can't accept a TPA request from {0} because they are dead!");
            Add("TPABlockBlacklist", "You can't send a request to {0}, because they blacklisted you!");
            Add("TPADelaySender", "You will be teleported to {0} in {1}!");
            Add("TPADelayTarget", "{0} will teleport to you in {1}!");
            Add("TPABlockTeleporting", "You can't send a TPA request while you are in process of teleporting!");
            Add("TPABlockDead", "You can't send a TPA request to {0} because they are dead!");
            Add("TPAAlreadySent", "You have already sent a TPA request to {0}");
            Add("TPABlockFromVehicleSender", "Your TPA request to {0} was canceled, because you're in a vehicle!");
            Add("TPABlockFromVehicleTarget", "{0} TPA request to you was canceled, because he's in a vehicle!");
            Add("TPABlockToVehicleSender", "Your TPA request to {0} was canceled, because they are in a vehicle!");
            Add("TPABlockToVehicleTarget", "{0} TPA request to you was canceled, because you're in a vehicle!");
            Add("TPANoPendingRequests", "You don't have any pending TPA requests.");
            Add("TPARequestNotFound", "You don't have any pending TPA request from {0}.");
            Add("PlayerNotFound", "Player {0} could not be found");
            Add("TPASuccessSender", "You were teleported to {0}!");
            Add("TPASuccessTarget", "{0} was teleported to you!");
            Add("TPAFailSender", "You could not be teleported to {0}!");
            Add("TPAFailTarget", "{0} could not be teleported to you!");
            Add("TPASenderMovedSender", "Your TPA to {0} was canceled, because you moved.");
            Add("TPASenderMovedTarget", "{0} TPA to you was canceled, because they moved.");
            Add("TPATargetMovedSender", "Your TPA to {0} was canceled, because they moved.");
            Add("TPATargetMovedTarget", "{0} TPA to you was canceled, because you moved.");
            Add("TPASenderDeathCanceledSender", "Your TPA to {0} was canceled, because you died.");
            Add("TPASenderDeathCanceledTarget", "{0} TPA to you was canceled, because they died.");
            Add("TPATargetDeathCanceledSender", "Your TPA to {0} was canceled, because they died.");
            Add("TPATargetDeathCanceledTarget", "{0} TPA to you was canceled, because you died.");
            Add("TPATargetExitCanceledSender", "Your TPA to {0} was canceled, because they exited the server");
            Add("TPASenderExitCanceledTarget", "{0} TPA to you was canceled, because they exited the server");
            Add("TPAPendingRequests", "The following are pending TPA requests to you:");
            Add("TPAPendingRequestsItem", "{0}. {1}");
            Add("TPACancelNoRequests", "You haven't got any TPA requests.");
            Add("TPACancelRequestNotFound", "You haven't got any TPA request to {0}.");
            Add("TPARequestCanceledSender", "You canceled your TPA request to {0}!");
            Add("TPARequestCanceledTarget", "{0} canceled their TPA request to you!");
            Add("TPADenyNoRequests", "You haven't received any TPA requests.");
            Add("TPADenyRequestNotFound", "You haven't received any TPA request from {0}.");
            Add("TPARequestDeniedSender", "{0} denied your TPA request!");
            Add("TPARequestDeniedTarget", "You denied {0} TPA request!");
            Add("TPABlacklistAddInvalid", "You must provide a player name to add them to your blacklist!");
            Add("TPABlacklistAddYourself", "You can't add yourself to the blacklist.");
            Add("TPABlacklistAddAlready", "{0} is already in your blacklist.");
            Add("TPABlacklistAddSuccess", "Successfully added {0} to your TPA blacklist!");
            Add("TPABlacklistRemoveInvalid", "You must provide a player name to remove them from your blacklist!");
            Add("TPABlacklistRemoveNotFound", "{0} was not found in your blacklist.");
            Add("TPABlacklistRemoveSuccess", "Successfully removed {0} from your TPA blacklist!");
            Add("TPABlacklistListEmpty", "You don't have any player in your blacklist.");
            Add("TPABlacklistListHeader", "Your TPA blacklist ({0}):");
            Add("TPABlacklistListItem", "{0}. {1}");
            Add("TPAWhitelistAddInvalid", "You must provide a player name to add them to your whitelist!");
            Add("TPAWhitelistAddYourself", "You can't add yourself to the whitelist.");
            Add("TPAWhitelistAddAlready", "{0} is already in your whitelist.");
            Add("TPAWhitelistAddSuccess", "Successfully added {0} to your TPA whitelist!");
            Add("TPAWhitelistRemoveInvalid", "You must provide a player name to remove them from your whitelist!");
            Add("TPAWhitelistRemoveNotFound", "{0} was not found in your whitelist.");
            Add("TPAWhitelistRemoveSuccess", "Successfully removed {0} from your TPA whitelist!");
            Add("TPAWhitelistListEmpty", "You don't have any player in your whitelist.");
            Add("TPAWhitelistListHeader", "Your TPA whitelist ({0}):");
            Add("TPAWhitelistListItem", "{0}. {1}");
            Add("TPAHelpHeader", "TPA command help");
            Add("TPAHelpItem1", "/tpa [player] - Send TPA request to the player");
            Add("TPAHelpItem2", "/tpa accept [player] - Accept the TPA request from the player");
            Add("TPAHelpItem3", "/tpa cancel [player] - Cancel your TPA request to player");
            Add("TPAHelpItem4", "/tpa deny [player] - Deny the TPA request you received from the player");
            Add("NotConsoleCommand", "This command cannot be called from the console");
            Add("TPAWhitelistDisabled", "The TPA whitelist is disabled on this server");
            Add("TPABlacklistDisabled", "The TPA blacklist is disabled on this server");
            Add("CombatModeCommandBlocked", "Command {0} is blocked during a combat mode");
            Add("RaidModeCommandBlocked", "Command {0} is blocked during a raid mode");
            Add("TPASendNoPermission", "You don't have permission to send TPA request.");
            Add("TPAAcceptNoPermission", "You don't have permission to accept TPA request.");
            Add("TPAAutoAcceptOn", "TPA auto-accept from group members is now enabled.");
            Add("TPAAutoAcceptOff", "TPA auto-accept from group members is now disabled.");
            return _list;
        }

        public static string Get(string key)
        {
            string v;
            return (_table != null && _table.TryGetValue(key, out v)) ? v : key;
        }
    }
}
