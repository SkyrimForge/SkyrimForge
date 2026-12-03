using SkyrimForge.Events;
using SkyrimForge.Quests;
using System;
using System.Threading;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="IRuntimeQuestFactory"/>.</summary>
public static class RuntimeQuestFactoryExtensions
{
    extension(IRuntimeQuestFactory)
    {
        /// <summary>Creates a factory for a test that runs a plugin without the game.</summary>
        /// <param name="log">Receives the messages the factory's quests write to the plugin's log in game.</param>
        /// <remarks>
        /// <see cref="IRuntimeQuestFactory.Create"/> runs the checks it runs in game, except the check that a scene's voice files in the plugin's subdirectory exist,
        /// which reads the game's Data folder. The stages of the factory's quests can be set,
        /// and starting a scene whose condition is met returns <see cref="QuestSceneStartResult.GameDataNotLoaded"/>.
        /// Each call creates a separate factory.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="log"/> is <c>null</c>.</exception>
        public static IRuntimeQuestFactory CreateWithoutGame(ILog log)
        {
            ArgumentNullException.ThrowIfNull(log);
            return RuntimeQuestFactory.CreateWithoutGame(EmptyGameEvents.Create(), new SessionWithoutGame(), IPerPluginSavedState.CreateWithoutGame(),
                // Null since only the host installs the console's hook.
                consoleCommands: null, log);
        }
    }

    private sealed class SessionWithoutGame : IGameSession
    {
        public CancellationToken NewGameOrSaveLoading => CancellationToken.None;

        public bool IsGameInProgress => false;
    }
}
