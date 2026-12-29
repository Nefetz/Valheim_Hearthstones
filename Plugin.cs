using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace Hearthstone
{
    [BepInPlugin(Guid, "Hearthstone", Version)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    // The mod adds items and a piece, so server and all clients need it.
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "mods.hearthstone";
        public const string Version = "1.2.0";

        // Prefab names are saved into worlds and characters: renaming one deletes existing stones.
        private const string BasicPrefab = "HS_Hearthstone";
        private const string MoltenPrefab = "HS_MoltenHearthstone";
        private const string ShipPrefab = "HS_ShipHearthstone";
        private const string MoltenShipPrefab = "HS_MoltenShipHearthstone";

        // Name tokens also identify the stones when they are used.
        public const string BasicToken = "$item_hs_hearthstone";
        public const string MoltenToken = "$item_hs_moltenhearthstone";
        public const string ShipToken = "$item_hs_shiphearthstone";
        public const string MoltenShipToken = "$item_hs_moltenshiphearthstone";

        internal static ConfigEntry<float> CooldownMinutes;
        internal static ConfigEntry<float> ShipCooldownMinutes;
        internal static ConfigEntry<float> CastSeconds;
        internal static ConfigEntry<bool> IgnorePortalRestrictions;
        internal static ConfigEntry<float> HubRange;
        internal static ConfigEntry<bool> ShowShipOnMap;

        internal static Sprite ShipPinIcon { get; private set; }

        private void Awake()
        {
            // IsAdminOnly makes Jotunn sync the server's values to all clients.
            var synced = new ConfigurationManagerAttributes { IsAdminOnly = true };

            CooldownMinutes = Config.Bind("General", "CooldownMinutes", 30f,
                new ConfigDescription("Real-time minutes between uses. Shared by the Hearthstone and the Molten Hearthstone.",
                    new AcceptableValueRange<float>(0f, 1440f), synced));
            ShipCooldownMinutes = Config.Bind("General", "ShipCooldownMinutes", 30f,
                new ConfigDescription("Real-time minutes between uses. Shared by the Seafarer's Hearthstone and the Molten Seafarer's Hearthstone.",
                    new AcceptableValueRange<float>(0f, 1440f), synced));
            CastSeconds = Config.Bind("General", "CastSeconds", 3f,
                new ConfigDescription("Seconds until the teleport starts. Moving or taking damage interrupts it.",
                    new AcceptableValueRange<float>(0f, 60f), synced));
            IgnorePortalRestrictions = Config.Bind("General", "IgnorePortalRestrictions", false,
                new ConfigDescription("Let the Hearthstone and the Seafarer's Hearthstone carry ores and metals too. The molten stones always can.",
                    null, synced));

            HubRange = Config.Bind("General", "HubRange", 4f,
                new ConfigDescription("Radius in meters around a Hearthstone Hub in which everyone travels along.",
                    new AcceptableValueRange<float>(2f, 30f), synced));

            // Personal choice, so not synced.
            ShowShipOnMap = Config.Bind("Map", "ShowShipOnMap", true,
                "Show your bound ship on the map while you carry its Seafarer's Hearthstone.");

            var localization = LocalizationManager.Instance.GetLocalization();
            localization.AddTranslation(BasicToken, "Hearthstone");
            localization.AddTranslation(BasicToken + "_desc", "A rune-carved stone that remembers the way home. Use it to return to your spawn point.");
            localization.AddTranslation(MoltenToken, "Molten Hearthstone");
            localization.AddTranslation(MoltenToken + "_desc", "Molten power stirs within. Use it to return to your spawn point, even with ores and metals.");
            localization.AddTranslation(ShipToken, "Seafarer's Hearthstone");
            localization.AddTranslation(ShipToken + "_desc", "A sailor's stone that always finds its ship. Look at a ship and use it to bind it, then use it anywhere to return on board.");
            localization.AddTranslation(MoltenShipToken, "Molten Seafarer's Hearthstone");
            localization.AddTranslation(MoltenShipToken + "_desc", "Molten power that only answers to a Drakkar. Look at one and use the stone to bind it, then return on board from anywhere, even with ores and metals.");
            localization.AddTranslation(HearthstoneUse.CooldownToken, "The hearthstone is still cold");
            localization.AddTranslation(HearthstoneUse.AttachedToken, "Stand up first");
            localization.AddTranslation(HearthstoneUse.NoSpawnToken, "The hearthstone can't find your home");

            localization.AddTranslation(HearthstoneUse.CastingToken, "Travelling");
            localization.AddTranslation(HearthstoneUse.InterruptedToken, "Interrupted");

            ShipBinding.AddTranslations(localization);
            ShipTravel.AddTranslations(localization);
            HearthHub.AddTranslations(localization);
            GroupTravel.AddTranslations(localization);
            CraftLimit.AddTranslations(localization);

            CommandManager.Instance.AddConsoleCommand(new ResetCommand());
            PrefabManager.OnVanillaPrefabsAvailable += AddItems;
            new Harmony(Guid).PatchAll(Assembly.GetExecutingAssembly());
        }

        private void Update()
        {
            ShipBinding.Update();
            ShipTravel.UpdateSearch();
            HearthstoneUse.UpdateCast();
            GroupTravel.UpdateGuest();
        }

        private static void AddItems()
        {
            // The event fires on every world load, but the items are registered once.
            PrefabManager.OnVanillaPrefabsAvailable -= AddItems;

            ShipPinIcon = LoadIcon("icon_ship_pin.png");

            AddStone(BasicPrefab, BasicToken, "Stone", "icon.png",
                new RequirementConfig("Stone", 5),
                new RequirementConfig("Flint", 2));

            // The molten stones are made from the stone ones.
            AddStone(MoltenPrefab, MoltenToken, "Grausten", "icon_molten.png",
                new RequirementConfig(BasicPrefab, 1),
                new RequirementConfig("MoltenCore", 5));

            AddStone(ShipPrefab, ShipToken, "Stone", "icon_ship.png",
                new RequirementConfig("Stone", 5),
                new RequirementConfig("Flint", 2),
                new RequirementConfig("BronzeNails", 5));

            AddStone(MoltenShipPrefab, MoltenShipToken, "Grausten", "icon_molten_ship.png",
                new RequirementConfig(ShipPrefab, 1),
                new RequirementConfig("MoltenCore", 5),
                new RequirementConfig("IronNails", 5));

            HearthHub.Register(LoadIcon("icon_hub.png"));
        }

        private static void AddStone(string prefab, string token, string model, string icon, params RequirementConfig[] cost)
        {
            ItemManager.Instance.AddItem(new CustomItem(prefab, model, new ItemConfig
            {
                Name = token,
                Description = token + "_desc",
                Icon = LoadIcon(icon),
                StackSize = 1,
                Weight = 1f,
                // No CraftingStation: craftable by hand.
                Requirements = cost
            }));
        }

        private static Sprite LoadIcon(string file)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Hearthstone." + file))
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                var texture = AssetUtils.LoadImage(buffer.ToArray());
                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
        }
    }
}
