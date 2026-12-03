using SkyrimForge.Game;
using System.Threading;

namespace SkyrimForge.Dialogue;

/// <summary>
/// Arguments for the begin callback of <see cref="IDialogueLineReplacer"/>'s Replace method.
/// <see cref="NewGameOrSaveLoading"/> is the <see cref="IGameSession.NewGameOrSaveLoading"/> of the game the line was said in.
/// </summary>
public readonly record struct ReplacedLineContext(Actor Speaker, DIALOGUE_DATA.Subtype Subtype, CancellationToken NewGameOrSaveLoading);
