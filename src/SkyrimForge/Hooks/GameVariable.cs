namespace SkyrimForge.Hooks;

/// <summary>A game variable, by its Address Library ID on each runtime or by its offset on Skyrim VR.</summary>
/// <param name="SpecialEdition">The Address Library ID on Skyrim Special Edition.</param>
/// <param name="AnniversaryEdition">The Address Library ID on Skyrim Anniversary Edition.</param>
/// <param name="VR">The Address Library ID on Skyrim VR.</param>
/// <param name="VROffset">The variable's offset from the executable's base address on Skyrim VR, which applies in place of <paramref name="VR"/> if it is not 0.</param>
public readonly record struct GameVariable(ulong SpecialEdition, ulong AnniversaryEdition, ulong VR, ulong VROffset = 0)
{
    /// <summary>Creates a variable whose Special Edition ID also applies to VR.</summary>
    public GameVariable(ulong specialEditionAndVR, ulong anniversaryEdition) : this(specialEditionAndVR, anniversaryEdition, specialEditionAndVR) { }
}
