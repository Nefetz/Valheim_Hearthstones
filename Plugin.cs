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
    // The mod adds an item, so server and all clients need it.
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "mods.hearthstone";
        public const string Version = "1.0.0";

        // Prefab names are saved into worlds and characters: renaming one deletes existing stones.
        private const string BasicPrefab = "HS_Hearthstone";
        private const string MoltenPrefab = "HS_MoltenHearthstone";

        // Name tokens also identify the stones when they are used.
        public const string BasicToken = "$item_hs_hearthstone";
        public const string MoltenToken = "$item_hs_moltenhearthstone";

        internal static ConfigEntry<float> CooldownMinutes;
        internal static ConfigEntry<float> CastSeconds;
        internal static ConfigEntry<bool> IgnorePortalRestrictions;

        private void Awake()
        {
            // IsAdminOnly makes Jotunn sync the server's values to all clients.
            var synced = new ConfigurationManagerAttributes { IsAdminOnly = true };

            CooldownMinutes = Config.Bind("General", "CooldownMinutes", 30f,
                new ConfigDescription("Real-time minutes between uses. Both hearthstones share one cooldown.",
                    new AcceptableValueRange<float>(0f, 1440f), synced));
            CastSeconds = Config.Bind("General", "CastSeconds", 3f,
                new ConfigDescription("Seconds until the teleport starts. Moving or taking damage interrupts it.",
                    new AcceptableValueRange<float>(0f, 60f), synced));
            IgnorePortalRestrictions = Config.Bind("General", "IgnorePortalRestrictions", false,
                new ConfigDescription("Let the basic Hearthstone carry ores and metals too. The Molten Hearthstone always can.",
                    null, synced));

            var localization = LocalizationManager.Instance.GetLocalization();
            localization.AddTranslation(BasicToken, "Hearthstone");
            localization.AddTranslation(BasicToken + "_desc", "A rune-carved stone that remembers the way home. Use it to return to your spawn point.");
            localization.AddTranslation(MoltenToken, "Molten Hearthstone");
            localization.AddTranslation(MoltenToken + "_desc", "Molten power stirs within. Use it to return to your spawn point, even with ores and metals.");
            localization.AddTranslation(HearthstoneUse.CooldownToken, "The hearthstone is still cold");
            localization.AddTranslation(HearthstoneUse.AttachedToken, "Stand up first");
            localization.AddTranslation(HearthstoneUse.NoSpawnToken, "The hearthstone can't find your home");

            localization.AddTranslation(HearthstoneUse.CastingToken, "Returning home");
            localization.AddTranslation(HearthstoneUse.InterruptedToken, "Interrupted");

            CommandManager.Instance.AddConsoleCommand(new ResetCommand());
            PrefabManager.OnVanillaPrefabsAvailable += AddItems;
            new Harmony(Guid).PatchAll(Assembly.GetExecutingAssembly());
        }

        private void Update() => HearthstoneUse.UpdateCast();

        private static void AddItems()
        {
            // The event fires on every world load, but the items are registered once.
            PrefabManager.OnVanillaPrefabsAvailable -= AddItems;

            AddStone(BasicPrefab, BasicToken, "Stone", "icon.png",
                new RequirementConfig("Stone", 5),
                new RequirementConfig("Flint", 2));

            AddStone(MoltenPrefab, MoltenToken, "Grausten", "icon_molten.png",
                new RequirementConfig("MoltenCore", 5));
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
