using HarmonyLib;
using Jotunn.Entities;

namespace Hearthstone
{
    /// <summary>Nobody can craft a stone while carrying one of the same kind.</summary>
    internal static class CraftLimit
    {
        private const string LimitToken = "$msg_hs_onlyone";

        internal static void AddTranslations(CustomLocalization localization) =>
            localization.AddTranslation(LimitToken, "You already carry one of these. You can craft only one of each kind.");

        internal static bool IsLimited(Player player, Recipe recipe, bool several)
        {
            if (!player || !recipe || !recipe.m_item || !HearthstoneUse.IsHearthstone(recipe.m_item.m_itemData))
                return false;

            return several || player.GetInventory().HaveItem(recipe.m_item.m_itemData.m_shared.m_name, false);
        }

        // Grays out the recipe in the list and the craft button.
        [HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Recipe), typeof(bool), typeof(int), typeof(int))]
        private static class HaveRequirementsPatch
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Player __instance, Recipe recipe, bool discover, int amount, ref bool __result)
            {
                // Learning the recipe isn't limited.
                if (__result && !discover && IsLimited(__instance, recipe, amount > 1))
                    __result = false;
            }
        }

        // Says why. The game writes the description anew every frame.
        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
        private static class ExplainPatch
        {
            private static void Postfix(InventoryGui __instance, Player player)
            {
                var recipe = Traverse.Create(__instance).Field("m_selectedRecipe").Property("Recipe").GetValue<Recipe>();
                if (!IsLimited(player, recipe, false))
                    return;

                __instance.m_craftButton.interactable = false;
                __instance.m_recipeDecription.text +=
                    Localization.instance.Localize($"\n\n<color=orange>{LimitToken}</color>");
            }
        }

        // Without crafting costs, the game doesn't ask for the requirements at all.
        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        private static class DoCraftingPatch
        {
            private static bool Prefix(Player player, Recipe ___m_craftRecipe, bool ___m_multiCrafting) =>
                !IsLimited(player, ___m_craftRecipe, ___m_multiCrafting);
        }
    }
}
