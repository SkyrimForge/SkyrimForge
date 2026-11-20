using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="KinectMenu"/>.</summary>
public static class KinectMenuExtensions
{
    extension(KinectMenu menu)
    {
        /// <summary>Makes <paramref name="root"/> the menu's root. The menu adds its own reference.</summary>
        public void SetRoot(GFxValue root) => NativeSupplements.SF_KinectMenu_SetRoot(menu.Address, root.Address);
    }
}

internal static partial class NativeSupplements
{
    [LibraryImport(library)]
    internal static partial void SF_KinectMenu_SetRoot(nint self, nint root);
}
