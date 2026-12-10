using SkyrimForge.Dialogue;
using System.Threading;
using System.Threading.Tasks;

namespace SkyrimForge.Game;

internal sealed class ForceGreet(GameTarget gameTarget, ITimekeeper timekeeper, IGameSession session) : IForceGreet
{
    // WIDeadBody01GuardForcegreetPlayer: targets the player, has no conditions, and opens the conversation at 300 units.
    internal static readonly FormId<Package> PackageId = new(0x0003877D);

    public async Task StartAsync<TActor>(TActor actor, CancellationToken cancellationToken = default) where TActor : IActor
    {
        const float secondsBetweenChecks = 0.25f;
        // Two seconds, so an actor whose greeting opens no conversation is not assigned the package four times a second.
        const int checksBetweenAssignments = 8;
        Package package = PackageId.Form;
        FormId<Actor> actorId = actor.GetFormId<Actor>();
        // Looked up by its handle after each wait, during which the game can free the actor.
        ReferenceHandle<Actor> actorHandle = new(actor.GetHandle());
        using (CancellationTokenSource stopSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, session.NewGameOrSaveLoading))
        {
            stopSource.Token.ThrowIfCancellationRequested();
            int checksSinceAssigned = checksBetweenAssignments;
            while (!gameTarget.MenuTopicManager.IsConversationOpenWith(actorId))
            {
                // An actor's own greeting to the player replaces the package with the game's dialogue package, so it is assigned again.
                if (checksSinceAssigned >= checksBetweenAssignments && actorHandle.ReferenceOrNull is { } currentActor && currentActor.Is3DLoaded() && currentActor.GetCurrentPackage()?.FormId != PackageId)
                {
                    currentActor.PutCreatedPackage(package, true, false, true);
                    checksSinceAssigned = 0;
                }
                checksSinceAssigned++;
                await timekeeper.WaitSecondsAsync(secondsBetweenChecks, cancellationToken: stopSource.Token);
            }
        }
    }
}
