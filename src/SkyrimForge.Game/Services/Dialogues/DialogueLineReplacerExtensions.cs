using SkyrimForge.Dialogue;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="IDialogueLineReplacer"/>.</summary>
public static class DialogueLineReplacerExtensions
{
    extension(IDialogueLineReplacer)
    {
        /// <summary>Creates a line replacer for a test that runs a plugin without the game.</summary>
        /// <remarks>
        /// <see cref="IDialogueLineReplacer.Add"/> runs its in-game checks, except the checks that voice files exist.
        /// </remarks>
        public static IDialogueLineReplacer CreateWithoutGame() => DialogueLineReplacer.CreateWithoutGame();
    }
}
