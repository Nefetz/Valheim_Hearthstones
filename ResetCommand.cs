using Jotunn.Entities;

namespace Hearthstone
{
    // For testing. Not marked as a cheat, because running a cheat command permanently flags the character.
    // Limited to singleplayer and the host instead, so players on a server can't skip the cooldown.
    internal class ResetCommand : ConsoleCommand
    {
        public override string Name => "hearthstone_reset";
        public override string Help => "Resets the hearthstone cooldowns";
        public override bool OnlyServer => true;

        public override void Run(string[] args)
        {
            if (!Player.m_localPlayer)
                return;

            HearthstoneUse.ResetCooldowns(Player.m_localPlayer);
            Console.instance.Print("Hearthstone cooldowns reset");
        }
    }
}
