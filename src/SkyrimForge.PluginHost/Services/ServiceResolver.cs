using SkyrimForge.Events;
using SkyrimForge.Game;
using SkyrimForge.Hooks;
using SkyrimForge.Infrastructure;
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
        ServiceCollection.Add<IGameSession>(() => new GameSession(events, log));
        ServiceCollection.Add<IDebug>(() => new Debug());
        ServiceCollection.Add<ITimekeeper>(() => new Timekeeper(events, ServiceCollection.GetRequired<IGameSession>(), TimeProvider.System));
        ServiceCollection.Add<IModEvents>(() => new ModEvents());
        ServiceCollection.Add<IGameFileSystem>(() => new GameFileSystem());
        ServiceCollection.Add<ISkseLogDirectory>(() => new SkseLogDirectory(skseLogDirectory));
        ServiceCollection.Add<CoSave>();
        ServiceCollection.Add<MouthAnimator>();
        ServiceCollection.Add<SubtitleSwitch>();
        ServiceCollection.Add<UnvoicedLipSync>();
        ServiceCollection.Add<VoiceSilencer>();
        ServiceCollection.Add<TopicHider>();
        ServiceCollection.Add<ICourier, Courier>();
    }

    public IGameEvents Events => ServiceCollection.GetRequired<IGameEvents>();

    public CoSave CoSave => ServiceCollection.GetRequired<CoSave>();

    public CoSave? CoSaveIfPreviouslyRequested => ServiceCollection.GetConstructedInstance<CoSave>();

    public VoiceSilencer? VoiceSilencerIfPreviouslyRequested => ServiceCollection.GetConstructedInstance<VoiceSilencer>();
}
