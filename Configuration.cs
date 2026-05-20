using System.Collections.Generic;
using System.Xml.Serialization;
using Rocket.API;

namespace Teleportation2
{
    [XmlRoot("Teleportation2Configuration")]
    public class Configuration : IRocketPluginConfiguration
    {
        public string MessageColor;
        public string MessageIconUrl;
        public bool Debug;

        public DatabaseSection Database;
        public GeneralRulesSection GeneralRules;
        public CooldownSection Cooldown;
        public DelaySection Delay;
        public CombatSection CombatMode;
        public CombatSection RaidMode;
        public WhitelistSection Whitelist;
        public BlacklistSection Blacklist;
        public EffectsSection Effects;

        public void LoadDefaults()
        {
            MessageColor = "#BDBDBD";
            MessageIconUrl = "https://i.imgur.com/UOKFZ5k.png";
            Debug = false;

            Database = new DatabaseSection
            {
                Provider = "json",
                MySQLConnectionString = "SERVER=localhost;DATABASE=unturned;UID=root;PASSWORD=123456",
                BlacklistTableName = "TPABlacklists",
                WhitelistTableName = "TPAWhitelists",
                AutoAcceptDisabledTableName = "TPAAutoAcceptDisabled"
            };

            GeneralRules = new GeneralRulesSection
            {
                UseUnsafeTeleport = false,
                BlockFromUnderground = false,
                BlockToUnderground = false,
                BlockFromVehicles = false,
                BlockToVehicles = false,
                BlockFromDeadzone = false,
                BlockToDeadzone = false,
                CancelOnSenderMove = true,
                CancelOnTargetMove = false,
                MaxMoveDistance = 3f,
                RequestExpiryTime = 30,
                EnableSeparatePermissions = false
            };

            Cooldown = new CooldownSection
            {
                Enabled = true,
                DefaultCooldown = 60,
                ResetOnDeath = false,
                ResetWhenCanceled = true,
                EnabledForAdmins = false,
                VIPCooldowns = new List<VIPCooldown>
                {
                    new VIPCooldown { Permission = "teleportation2.vip", Cooldown = 30 },
                    new VIPCooldown { Permission = "teleportation2.mvp", Cooldown = 20 }
                }
            };

            Delay = new DelaySection
            {
                Enabled = true,
                DefaultDelay = 10,
                CountdownSenderInChat = true,
                CountdownTargetInChat = false,
                AdminHasZeroDelay = true,
                VIPDelays = new List<VIPDelay>
                {
                    new VIPDelay { Permission = "teleportation2.vip", Delay = 5 },
                    new VIPDelay { Permission = "teleportation2.mvp", Delay = 3 }
                }
            };

            CombatMode = new CombatSection
            {
                Enabled = true,
                Duration = 20,
                NotifyWhenStarted = true,
                NotifyWhenExpired = true,
                ResetOnDeath = true,
                BlockTPAEscape = true,
                BlockTPASupport = false,
                BypassAdmin = true,
                BlockedCommands = new List<string> { "home", "vault" }
            };

            RaidMode = new CombatSection
            {
                Enabled = true,
                Duration = 30,
                NotifyWhenStarted = true,
                NotifyWhenExpired = true,
                ResetOnDeath = true,
                BlockTPAEscape = true,
                BlockTPASupport = false,
                BypassAdmin = true,
                BlockedCommands = new List<string> { "home", "vault" }
            };

            Whitelist = new WhitelistSection
            {
                Enabled = true,
                WhitelistGroupMembers = true,
                WhitelistAdmins = false
            };

            Blacklist = new BlacklistSection { Enabled = true };

            Effects = new EffectsSection
            {
                TeleportFromEffectId = 147,
                TeleportToEffectId = 147,
                ReceivedTPAEffectId = 61,
                AcceptedTPAEffectId = 61,
                CanceledTPAEffectId = 61,
                DeniedTPAEffectId = 61
            };
        }
    }

    public class DatabaseSection
    {
        public string Provider;
        public string MySQLConnectionString;
        public string BlacklistTableName;
        public string WhitelistTableName;
        public string AutoAcceptDisabledTableName;
    }

    public class GeneralRulesSection
    {
        public bool UseUnsafeTeleport;
        public bool BlockFromUnderground;
        public bool BlockToUnderground;
        public bool BlockFromVehicles;
        public bool BlockToVehicles;
        public bool BlockFromDeadzone;
        public bool BlockToDeadzone;
        public bool CancelOnSenderMove;
        public bool CancelOnTargetMove;
        public float MaxMoveDistance;
        public int RequestExpiryTime;
        public bool EnableSeparatePermissions;
    }

    public class CooldownSection
    {
        [XmlAttribute] public bool Enabled;
        public int DefaultCooldown;
        public bool ResetOnDeath;
        public bool ResetWhenCanceled;
        public bool EnabledForAdmins;
        [XmlArray] [XmlArrayItem("VIPCooldown")]
        public List<VIPCooldown> VIPCooldowns;
    }

    public class VIPCooldown
    {
        [XmlAttribute] public string Permission;
        [XmlAttribute] public int Cooldown;
    }

    public class DelaySection
    {
        [XmlAttribute] public bool Enabled;
        public int DefaultDelay;
        public bool CountdownSenderInChat;
        public bool CountdownTargetInChat;
        public bool AdminHasZeroDelay;
        [XmlArray] [XmlArrayItem("VIPDelay")]
        public List<VIPDelay> VIPDelays;
    }

    public class VIPDelay
    {
        [XmlAttribute] public string Permission;
        [XmlAttribute] public int Delay;
    }

    public class CombatSection
    {
        [XmlAttribute] public bool Enabled;
        public int Duration;
        public bool NotifyWhenStarted;
        public bool NotifyWhenExpired;
        public bool ResetOnDeath;
        public bool BlockTPAEscape;
        public bool BlockTPASupport;
        public bool BypassAdmin;
        [XmlArray] [XmlArrayItem("BlockedCommand")]
        public List<string> BlockedCommands;
    }

    public class WhitelistSection
    {
        [XmlAttribute] public bool Enabled;
        public bool WhitelistGroupMembers;
        public bool WhitelistAdmins;
    }

    public class BlacklistSection
    {
        [XmlAttribute] public bool Enabled;
    }

    public class EffectsSection
    {
        public ushort TeleportFromEffectId;
        public ushort TeleportToEffectId;
        public ushort ReceivedTPAEffectId;
        public ushort AcceptedTPAEffectId;
        public ushort CanceledTPAEffectId;
        public ushort DeniedTPAEffectId;
    }
}
