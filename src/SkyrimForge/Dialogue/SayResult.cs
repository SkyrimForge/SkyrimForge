using SkyrimForge.Game;
using System.Collections.Generic;

namespace SkyrimForge.Dialogue;

/// <summary>
/// The result of <see cref="IObjectReferenceSpeech.TrySayAsync{TActor}(ObjectReference, TActor, IEnumerable{TopicResponse})"/>.
/// <see cref="ResponsesSaid"/> is the number of responses the game said before the call ended, each counting once it begins.
/// </summary>
public readonly record struct SayResult(SayOutcome Outcome, int ResponsesSaid);
