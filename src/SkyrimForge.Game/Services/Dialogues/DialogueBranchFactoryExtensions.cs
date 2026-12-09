using SkyrimForge.Dialogue;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="IDialogueBranchFactory"/>.</summary>
public static class DialogueBranchFactoryExtensions
{
    extension(IDialogueBranchFactory)
    {
        /// <summary>Creates a factory for a test that runs a plugin without the game.</summary>
        /// <remarks>
        /// Its Create methods run their in-game checks, except the check that a fixed response's voice file in the plugin's subdirectory exists.
        /// The members of its branches that take no actor can be called.
        /// </remarks>
        public static IDialogueBranchFactory CreateWithoutGame() => DialogueBranchFactory.CreateWithoutGame();
    }
}
