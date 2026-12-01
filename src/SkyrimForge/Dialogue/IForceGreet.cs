using SkyrimForge.Game;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Dialogue;

/// <summary>Makes an actor walk to the player and start a conversation, using the game's force-greet package.</summary>
/// <remarks>
/// The actor is assigned the package again every two seconds while the package is not running.
/// An actor the player cannot talk to plays a greeting instead of opening a conversation, so the package repeats until the task is canceled.
/// Call members on the game's thread.
/// </remarks>
public interface IForceGreet
{
    /// <summary>Makes <paramref name="actor"/> walk to the player and start a conversation.</summary>
    /// <returns>
    /// A task that completes when a conversation with the actor opens.
    /// It is canceled by <paramref name="cancellationToken"/>, or when a save starts loading or a new game begins.
    /// </returns>
    Task StartAsync<TActor>(TActor actor, CancellationToken cancellationToken = default) where TActor : IActor;
}
