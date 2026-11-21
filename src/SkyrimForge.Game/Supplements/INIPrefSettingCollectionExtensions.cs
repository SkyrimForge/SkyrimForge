namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="INIPrefSettingCollection"/>.</summary>
public static class INIPrefSettingCollectionExtensions
{
    extension(INIPrefSettingCollection settings)
    {
        /// <summary>Writes every setting to SkyrimPrefs.ini.</summary>
        /// <remarks>Call on the game's thread.</remarks>
        public void Save()
        {
            settings.OpenHandle(true);
            settings.WriteAllSettings();
            settings.CloseHandle();
        }
    }
}
