using SkyrimForge.Events;
using SkyrimForge.Game;
using SkyrimForge.Hooks;
using SkyrimForge.Infrastructure;
using SkyrimForge.Papyrus;
using SkyrimForge.World;
using System;

namespace SkyrimForge.PluginHost.Services;

internal sealed class ServiceResolver
{
    public ServiceCollection ServiceCollection { get; }

    public ServiceResolver(GameTarget gameTarget, IGameEvents events, ILog log, IPluginCollection plugins, string skseLogDirectory)
    {
        ServiceCollection = new ServiceCollection();
        ServiceCollection.Add(() => gameTarget);
        ServiceCollection.Add(() => events);
        ServiceCollection.Add(() => log);
        ServiceCollection.Add(() => plugins);
        ServiceCollection.Add<IConsole>(() => new GameConsole());
        ServiceCollection.Add<IConsoleCommands>(() => new ConsoleCommands());
        ServiceCollection.Add<IFrameworkFunctionHooks>(() => new FunctionHooks(Product.Name));
        // Constructed here rather than on first request, so it receives every OnGameBegin and OnGameEnd, and its handlers run before any plugin's.
        var session = new GameSession(events, log);
        ServiceCollection.Add<IGameSession>(() => session);
        ServiceCollection.Add<IDebug>(() => new Debug());
        ServiceCollection.Add<ITimekeeper>(() => new Timekeeper(events, session, TimeProvider.System));
        ServiceCollection.Add<IModEvents>(() => new ModEvents());
        // Constructed here rather than on first request, so its handler of OnDataLoaded runs before any plugin's.
        var gameFileSystem = new GameFileSystem(events);
        ServiceCollection.Add<IGameFileSystem>(() => gameFileSystem);
        ServiceCollection.Add<ISkseLogDirectory>(() => new SkseLogDirectory(skseLogDirectory));
        ServiceCollection.Add<CoSave>();
        ServiceCollection.Add<MouthAnimator>();
        ServiceCollection.Add<SubtitleSwitch>();
        ServiceCollection.Add<UnvoicedLipSync>();
        ServiceCollection.Add<VoiceSilencer>();
        ServiceCollection.Add<TopicHider>();
        ServiceCollection.Add<ActorExchanges>();
        ServiceCollection.Add<DefaultTopicQuest>();
        ServiceCollection.Add<AddedDialogueLines>();
        ServiceCollection.Add<RuntimeQuestConsoleCommands>();
        ServiceCollection.Add<ICourier, Courier>();
        ServiceCollection.Add<IPapyrusScriptBlocker, PapyrusScriptBlocker>();
    }

    public IGameEvents Events => ServiceCollection.GetRequired<IGameEvents>();

    public CoSave CoSave => ServiceCollection.GetRequired<CoSave>();

    public CoSave? CoSaveIfPreviouslyRequested => ServiceCollection.GetConstructedInstance<CoSave>();

    public VoiceSilencer? VoiceSilencerIfPreviouslyRequested => ServiceCollection.GetConstructedInstance<VoiceSilencer>();

    public AddedDialogueLines? AddedDialogueLinesIfPreviouslyRequested => ServiceCollection.GetConstructedInstance<AddedDialogueLines>();

    public RuntimeQuestConsoleCommands? RuntimeQuestConsoleCommandsIfPreviouslyRequested => ServiceCollection.GetConstructedInstance<RuntimeQuestConsoleCommands>();
}
