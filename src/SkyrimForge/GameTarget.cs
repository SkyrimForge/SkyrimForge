namespace SkyrimForge;

/// <summary>
/// The game's singletons, such as the player, the data handler, the user interface, and the calendar.
/// Each property throws until the game has built its object.
/// </summary>
public sealed partial class GameTarget
{
    private readonly ISingletonSource singletonSource;

    internal GameTarget(ISingletonSource singletonSource)
    {
        this.singletonSource = singletonSource;
    }

    /// <summary>Creates a GameTarget whose properties all throw <see cref="System.InvalidOperationException"/>, for a test that runs a plugin without the game.</summary>
    public static GameTarget CreateWithoutGame() => new(new EmptySingletonSource());

    internal bool HasPapyrusVirtualMachine => PapyrusVirtualMachineOrNull != null;
}
