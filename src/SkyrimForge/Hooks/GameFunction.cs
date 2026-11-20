namespace SkyrimForge.Hooks;

/// <summary>A game function, by its Address Library ID on each runtime or by its offset on Skyrim VR. An ID the address library lacks resolves to no address.</summary>
/// <param name="SpecialEdition">The Address Library ID on Skyrim Special Edition.</param>
/// <param name="AnniversaryEdition">The Address Library ID on Skyrim Anniversary Edition.</param>
/// <param name="VR">The Address Library ID on Skyrim VR.</param>
/// <param name="VROffset">The function's offset from the executable's base address on Skyrim VR, which applies in place of <paramref name="VR"/> if it is not 0.</param>
public readonly partial record struct GameFunction(ulong SpecialEdition, ulong AnniversaryEdition, ulong VR, ulong VROffset = 0)
{
    /// <summary>Creates a function whose Special Edition ID also applies to VR.</summary>
    public GameFunction(ulong specialEditionAndVR, ulong anniversaryEdition) : this(specialEditionAndVR, anniversaryEdition, specialEditionAndVR) { }

    /// <summary>The game's main loop, which calls <see cref="Main__Update"/> once a frame.</summary>
    public static GameFunction MainLoop { get; } = new(35551, 36544);

    /// <summary>The game's own work for one frame, called from <see cref="MainLoop"/>.</summary>
    public static GameFunction Main__Update { get; } = new(35565, 36564);
}
