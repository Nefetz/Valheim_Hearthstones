using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthstone
{
    // Both displays borrow the stack size text, which the game leaves unused on items that don't stack.
    internal static class CooldownDisplay
    {
        internal static readonly Color IconColor = new Color(0.35f, 0.35f, 0.35f, 1f);
    }

    [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
    internal static class InventoryCooldownPatch
    {
        // The game resets text and color of every slot before this runs.
        private static void Postfix(Inventory ___m_inventory, List<InventoryElement> ___m_elements, int ___m_width)
        {
            if (!Player.m_localPlayer)
                return;

            foreach (var item in ___m_inventory.GetAllItems())
            {
                if (!HearthstoneUse.IsHearthstone(item))
                    continue;

                var cooldown = HearthstoneUse.GetCooldownText(Player.m_localPlayer, item);
                if (cooldown == null)
                    continue;

                var index = item.m_gridPos.y * ___m_width + item.m_gridPos.x;
                if (index < 0 || index >= ___m_elements.Count)
                    continue;

                var element = ___m_elements[index];
                element.m_icon.color = CooldownDisplay.IconColor;
                element.m_amount.enabled = true;
                element.m_amount.text = cooldown;
            }
        }
    }

    [HarmonyPatch(typeof(HotkeyBar), "UpdateIcons")]
    internal static class HotbarCooldownPatch
    {
        // The slot class is private to the game.
        private static readonly System.Type SlotType = AccessTools.Inner(typeof(HotkeyBar), "ElementData");
        private static readonly FieldInfo IconField = AccessTools.Field(SlotType, "m_icon");
        private static readonly FieldInfo AmountField = AccessTools.Field(SlotType, "m_amount");
        private static readonly FieldInfo StackTextField = AccessTools.Field(SlotType, "m_stackText");

        private static readonly List<Image> Darkened = new List<Image>();

        private static void Postfix(Player player, IList ___m_elements, List<ItemDrop.ItemData> ___m_items)
        {
            // Unlike the inventory, the hotbar never resets icon colors itself.
            foreach (var icon in Darkened)
            {
                if (icon)
                    icon.color = Color.white;
            }

            Darkened.Clear();

            if (!player || player.IsDead())
                return;

            foreach (var item in ___m_items)
            {
                if (!HearthstoneUse.IsHearthstone(item))
                    continue;

                var cooldown = HearthstoneUse.GetCooldownText(player, item);
                if (cooldown == null)
                    continue;

                if (item.m_gridPos.x >= ___m_elements.Count)
                    continue;

                var slot = ___m_elements[item.m_gridPos.x];
                var icon = (Image)IconField.GetValue(slot);
                icon.color = CooldownDisplay.IconColor;
                Darkened.Add(icon);

                var amount = (TMP_Text)AmountField.GetValue(slot);
                amount.gameObject.SetActive(true);
                amount.text = cooldown;

                // Makes the game rewrite the text when a stackable item takes this slot.
                StackTextField.SetValue(slot, -1);
            }
        }
    }
}
