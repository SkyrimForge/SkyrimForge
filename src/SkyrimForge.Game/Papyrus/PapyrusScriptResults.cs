using System;
using System.Linq;
using System.Threading.Tasks;

namespace SkyrimForge.Papyrus;

/// <summary>
/// Converts what a Papyrus call returns for a script's class, which C# reads as the object to which the instance is bound, into the class generated for that script.
/// The classes generated from a plugin's scripts call these for functions and full properties of a script's type.
/// </summary>
/// <remarks>The conversion runs on the game's thread, where the call's task completes.</remarks>
public static class PapyrusScriptResults
{
    /// <summary>Awaits <paramref name="call"/> and returns what <paramref name="getIfBound"/> returns for the object, or <c>null</c> for None.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> or <paramref name="getIfBound"/> is <c>null</c>.</exception>
    public static Task<TScript?> GetIfBoundAsync<TView, TScript>(Task<TView?> call, Func<TView, TScript?> getIfBound) where TView : struct where TScript : class
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(getIfBound);
        return Core();

        async Task<TScript?> Core() => await call is { } receiver ? getIfBound(receiver) : null;
    }

    /// <summary>Awaits <paramref name="call"/> and returns what <paramref name="getBound"/> returns for each object.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="call"/> or <paramref name="getBound"/> is <c>null</c>.</exception>
    public static Task<TScript[]> GetBoundAsync<TView, TScript>(Task<TView[]> call, Func<TView, TScript> getBound)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(getBound);
        return Core();

        async Task<TScript[]> Core() => [.. (await call).Select(getBound)];
    }
}
