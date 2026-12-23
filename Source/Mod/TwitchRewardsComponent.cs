using Verse;

namespace TwitchColonists
{
    /// <summary>Hands queued Twitch events to the game on the main thread. Created by the game via reflection.</summary>
    public class TwitchRewardsComponent : GameComponent
    {
        public TwitchRewardsComponent(Game game)
        {
            TwitchRewards.ClearPendingChoices();
        }

        public override void GameComponentUpdate()
        {
            // Wait for a colony to deliver to; events received meanwhile stay queued. Before Playing (e.g. new-game
            // setup on the Entry scene) the game has no world yet, so AnyPlayerHomeMap would throw.
            if (Current.ProgramState != ProgramState.Playing || Find.AnyPlayerHomeMap == null)
                return;
            TwitchRewards.ProcessNotices();
            TwitchRewards.CheckConnection();
            TwitchRewards.CheckChatTimeouts();
            Window_AwaitingChat.ShowIfNeeded();
            TwitchRewards.ShowNextChoice(); // once the open choice is answered, the next one appears
        }
    }
}
