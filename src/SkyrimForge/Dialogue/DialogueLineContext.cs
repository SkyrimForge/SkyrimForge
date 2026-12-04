using SkyrimForge.Game;
using System.Threading;

namespace SkyrimForge.Dialogue;

/// <summary>
/// Arguments for <see cref="DialogueLine.BeginCallback"/> and <see cref="DialogueLine.EndCallback"/>.
/// <see cref="NewGameOrSaveLoading"/> is the <see cref="IGameSession.NewGameOrSaveLoading"/> of the game the line was said in.
/// </summary>
public readonly record struct DialogueLineContext(Actor Speaker, CancellationToken NewGameOrSaveLoading);
