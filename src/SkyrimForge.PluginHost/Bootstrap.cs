using SkyrimForge.Events;
using SkyrimForge.Game;
using SkyrimForge.Hosting;
using SkyrimForge.Infrastructure;
using SkyrimForge.Papyrus;
using SkyrimForge.PluginHost.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SkyrimForge.PluginHost;

/// <summary>The managed entry point the native host calls once CoreCLR is running in the game process.</summary>
public static class Bootstrap
{
    internal const string StartedMessage = Product.Name + " started";

    internal const string PluginDirectoryName = "Plugins";

    internal const string SharedLibraryDirectoryName = "SharedLibraries";

    /// <summary>Starts the framework. The native host calls this through hostfxr, which resolves it by name, so it is public.</summary>
    [UnmanagedCallersOnly]
    public static int Initialize(nint logDirectory)
    {
        // The native host starts the runtime only after SKSE provides a folder, so the pointer is never zero.
        return Start(Marshal.PtrToStringUTF8(logDirectory)!);
    }

    internal static int Start(string logDirectory)
    {
        var log = new FileLog(GetLogPath(logDirectory));
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            log.Write($"Unobserved task exception: {args.Exception}");
            args.SetObserved();
        };

        // An exception thrown into the native caller terminates the process.
        try
        {
            log.Write($"{StartedMessage} on .NET {Environment.Version} in {CurrentProcessFileName} (Process ID: {Environment.ProcessId})");

            var singletonSource = new SingletonSource();
            GameTarget gameTarget = new(singletonSource);

            IGameEvents events = GameEvents.Create(log, CurrentGameEdition.Value == GameEdition.VR, () => gameTarget.UI.GameIsPaused(),
                () => PlayerCharacter.OrNull(singletonSource.GetPlayerAddress())?.ParentCell != null, new KeyboardReader(gameTarget));

            RunPlugins(gameTarget, events, log, logDirectory);
            return 0;
        }
        catch (Exception ex)
        {
            log.Write($"{nameof(Start)} failed: {ex}");
            return 1;
        }
    }

    private static void RunPlugins(GameTarget gameTarget, IGameEvents events, FileLog log, string logDirectory)
    {
        string hostDirectory = Path.GetDirectoryName(typeof(Bootstrap).Assembly.Location) ?? AppContext.BaseDirectory;
        string directory = Path.Combine(hostDirectory, PluginDirectoryName);
        TaskQueueSource.Install(log);
        NativeCallbacks.Install(log);
        ITaskQueue taskQueue = TaskQueueSource.CreateLogTaskQueue(log);
        PapyrusDispatcher.Install(new PapyrusDispatcher(gameTarget, taskQueue, log));
        PapyrusScriptObject.Install(taskQueue);
        events.OnGameEnd.Subscribe(_ => PapyrusScriptObject.ReleaseAll());

        var plugins = new PluginCollection();
        IReadOnlyDictionary<string, string> sharedLibraryPaths = SharedLibraryPaths.Find(Path.Combine(hostDirectory, SharedLibraryDirectoryName), log);
        (IReadOnlyList<IPluginServiceSource> serviceSources, IReadOnlyList<string> serviceSourceFailures) = ServiceSourceLoader.Load(sharedLibraryPaths.Values, log);
        var serviceResolver = new ServiceResolver(gameTarget, events, log, plugins, logDirectory);
        var pluginLoader = new PluginLoader(directory, log, serviceResolver, serviceSources, sharedLibraryPaths);
        plugins.AddRange(pluginLoader.Load());

        serviceResolver.CoSaveIfPreviouslyRequested?.Install();
        serviceResolver.VoiceSilencerIfPreviouslyRequested?.Install();
        serviceResolver.AddedDialogueLinesIfPreviouslyRequested?.Install();
        serviceResolver.RuntimeQuestConsoleCommandsIfPreviouslyRequested?.Install();

        var startFailures = new List<string>();
        foreach (IPlugin plugin in plugins)
        {
            try
            {
                plugin.Start();
            }
            catch (Exception ex)
            {
                log.Write($"Plugin failed: {plugin.GetType().FullName}: {ex}");
                pluginLoader.GetLog(plugin).Write($"Start failed: {ex}");
                startFailures.Add($"{plugin.GetType().FullName}: {PluginLoader.Describe(ex)}");
                continue;
            }
            log.Write($"Started {plugin.GetType().FullName}");
        }

        (string Action, IReadOnlyList<string> Failures)[] failureGroups =
            [
                ("load these service sources", serviceSourceFailures),
                ("load these plugins", pluginLoader.Failures),
                ("start these plugins", startFailures),
                ("find voice files of these plugins", pluginLoader.VoiceFileFailures)
            ];
        ShowFailuresAtMainMenuAsync(events, failureGroups).LogFault(log);
    }

    // The message is built as the main menu opens, after the game's data has loaded, so it includes the voice files found missing as the data loaded.
    private static async Task ShowFailuresAtMainMenuAsync(IGameEvents events, (string Action, IReadOnlyList<string> Failures)[] failureGroups)
    {
        await events.OnMenuOpenClose.WaitForNextAsync(args => args.MenuName == MainMenu.MenuName && args.Opening);
        string failureMessage = string.Join("\n\n", failureGroups
            .Where(group => group.Failures.Count > 0)
            .Select(group => $"{Product.Name} could not {group.Action}:\n\n{string.Join("\n\n", group.Failures)}"));
        if (failureMessage.Length > 0)
        {
            GlobalFunctions.DebugMessageBox(failureMessage);
        }
    }

    internal static string GetLogPath(string logDirectory)
    {
        return Path.Combine(logDirectory, Product.Name + ".log");
    }

    internal static string CurrentProcessFileName => Path.GetFileName(Environment.ProcessPath) ?? "unknown";
}
