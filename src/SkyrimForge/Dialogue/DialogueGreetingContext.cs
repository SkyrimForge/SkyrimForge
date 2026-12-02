using SkyrimForge.Game;
using System.Threading;

namespace SkyrimForge.Dialogue;

/// <summary>
/// Arguments for the greeting callback of <see cref="IDialogueBranchFactory"/>'s Create methods.
/// <see cref="NewGameOrSaveLoading"/> is the <see cref="IGameSession.NewGameOrSaveLoading"/> of the game the greeting was said in.
/// </summary>
public readonly record struct DialogueGreetingContext(Actor Speaker, CancellationToken NewGameOrSaveLoading);
