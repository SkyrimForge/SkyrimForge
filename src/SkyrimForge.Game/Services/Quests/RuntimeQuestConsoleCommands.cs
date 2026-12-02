using SkyrimForge.Hooks;
using SkyrimForge.Quests;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

/// <summary>
/// Runs GetStage, GetStageDone, SetStage, and ShowQuestStages (SQS) on a runtime quest whose key, case ignored, a line passes in place of an editor ID.
/// Every other line, including one that passes the editor ID of a quest in a data file, goes to the game unchanged.
/// </summary>
internal sealed unsafe class RuntimeQuestConsoleCommands(IFrameworkFunctionHooks functionHooks, IConsole console, IGameSession session, ILog log)
{
    private static readonly Dictionary<string, Command> commands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GetStage"] = Command.GetStage,
        ["GetStageDone"] = Command.GetStageDone,
        ["SetStage"] = Command.SetStage,
        ["ShowQuestStages"] = Command.ShowQuestStages,
        ["SQS"] = Command.ShowQuestStages
    };

    private static RuntimeQuestConsoleCommands? instance;
    private static delegate* unmanaged<Script, nint, int, nint, void> originalCompileAndRun;

    // A key is unique only among one plugin's quests.
    private readonly List<IReadOnlyList<IRuntimeQuest>> questFactoryQuests = [];

    // Install runs on the game's thread. A runtime quest is not read on another thread, so the game runs a line a plugin compiles there.
    private int gameThreadId;

    private enum Command
    {
        GetStage,
        GetStageDone,
        SetStage,
        ShowQuestStages
    }

    internal void Add(IReadOnlyList<IRuntimeQuest> quests) => questFactoryQuests.Add(quests);

    internal void Install()
    {
        gameThreadId = Environment.CurrentManagedThreadId;
        instance = this;
        try
        {
            delegate* unmanaged<Script, nint, int, nint, void> replacement = &OnCompileAndRun;
            originalCompileAndRun = (delegate* unmanaged<Script, nint, int, nint, void>)functionHooks.DetourFunction(GameFunction.Script__CompileAndRun_Impl, (nint)replacement);
        }
        catch (InvalidOperationException ex)
        {
            log.Write($"{nameof(RuntimeQuestConsoleCommands)}.{nameof(Install)} failed, so the console does not run commands on runtime quests: {ex.Message}");
        }
    }

    /// <summary>Runs a line that names a runtime quest and returns true, or returns false so that the game runs the line.</summary>
    internal bool TryRun(string line, Func<string, bool> gameResolvesQuest)
    {
        if (line.AsSpan().Trim().ContainsAny('\r', '\n'))
        {
            return false;
        }
        string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2 || !commands.TryGetValue(words[0], out Command command) || words.Length != (command is Command.GetStage or Command.ShowQuestStages ? 2 : 3))
        {
            return false;
        }
        ushort stageIndex = 0;
        if (words.Length == 3 && !ushort.TryParse(words[2], NumberStyles.None, CultureInfo.InvariantCulture, out stageIndex))
        {
            return false;
        }
        string name = words[1];
        IRuntimeQuest[] questsWithMatchingKey = [.. questFactoryQuests.SelectMany(quests => quests).Where(quest => quest.Key.Equals(name, StringComparison.OrdinalIgnoreCase))];
        if (questsWithMatchingKey.Length == 0 || gameResolvesQuest(name))
        {
            return false;
        }
        if (questsWithMatchingKey.Length > 1)
        {
            console.Write($"The name \"{name}\" is the key of {questsWithMatchingKey.Length} runtime quests, so the line did not run: "
                + string.Join(", ", questsWithMatchingKey.Select(quest => $"\"{quest.Name}\" (key \"{quest.Key}\")")) + ".");
            return true;
        }
        Run(command, questsWithMatchingKey[0], stageIndex);
        return true;
    }

    private void Run(Command command, IRuntimeQuest quest, ushort stageIndex)
    {
        QuestStage? stage = quest.Stages.FirstOrDefault(candidate => candidate.Index == stageIndex);
        switch (command)
        {
            case Command.GetStage:
                WriteResult("GetStage", quest.CurrentStage?.Index ?? 0);
                break;
            case Command.GetStageDone:
                WriteResult("GetStageDone", stage?.IsDone == true ? 1 : 0);
                break;
            case Command.SetStage:
                SetStage(quest, stage, stageIndex);
                break;
            case Command.ShowQuestStages:
                console.Write($"Stages of the runtime quest \"{quest.Key}\":");
                foreach (QuestStage declared in quest.Stages)
                {
                    console.Write($"Stage {declared.Index}: {(declared.IsDone ? "done" : "not done")}");
                }
                break;
        }
    }

    // Written as the game writes a command's result.
    private void WriteResult(string commandName, int value) => console.Write(string.Create(CultureInfo.InvariantCulture, $"{commandName} >> {value:0.00}"));

    private void SetStage(IRuntimeQuest quest, QuestStage? stage, ushort stageIndex)
    {
        if (stage == null)
        {
            console.Write($"The runtime quest \"{quest.Key}\" has no stage {stageIndex}.");
            return;
        }
        // The stage is applied before SetAsync returns, so an exception that leaves it unset is already in the task.
        Task<bool> set = stage.SetAsync();
        if (set.IsFaulted)
        {
            console.Write($"Stage {stageIndex} of the runtime quest \"{quest.Key}\" was not set: {set.Exception?.InnerException?.Message}");
            return;
        }
        if (set.IsCompletedSuccessfully && !set.Result)
        {
            console.Write($"Stage {stageIndex} of the runtime quest \"{quest.Key}\" was set already.");
            return;
        }
        // A SetCallback that throws after an await faults the task later.
        set.LogFault(log);
    }

    // Script::CompileAndRun_Impl compiles and runs each line that the console or a plugin submits.
    [UnmanagedCallersOnly]
    private static void OnCompileAndRun(Script script, nint compiler, int compilerName, nint targetReference)
    {
        if (instance?.TryRun(script) != true)
        {
            originalCompileAndRun(script, compiler, compilerName, targetReference);
        }
    }

    // An exception that reached the game would end the process, so it is logged and the game runs the line.
    private bool TryRun(Script script)
    {
        try
        {
            return Environment.CurrentManagedThreadId == gameThreadId && session.IsGameInProgress && script.GetCommand() is { } line && TryRun(line, GameResolvesQuest);
        }
        catch (Exception ex)
        {
            log.Write($"Running a console line on a runtime quest threw, so the game runs the line: {ex}");
            return false;
        }
    }

    // The console resolves a quest's name only through the game's editor-ID map, which LookupByEditorID reads.
    private static bool GameResolvesQuest(string name) => Form.LookupByEditorID(name)?.AsQuest() != null;
}
