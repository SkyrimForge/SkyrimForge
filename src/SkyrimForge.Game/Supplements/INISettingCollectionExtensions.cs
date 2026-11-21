using System;
using System.Collections.Generic;

namespace SkyrimForge.Game;

/// <summary>Provides extension members for <see cref="INISettingCollection"/> and <see cref="INIPrefSettingCollection"/>, which derives from it.</summary>
public static class INISettingCollectionExtensions
{
    extension<T>(T settings) where T : INISettingCollection_
    {
        /// <summary>Returns the value of the bool INI setting named <paramref name="name"/>, which includes its section, such as bShowCompass:Interface.</summary>
        /// <remarks>Call on the game's thread.</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
        /// <exception cref="KeyNotFoundException">The collection has no setting named <paramref name="name"/>.</exception>
        /// <exception cref="ArgumentException">The setting named <paramref name="name"/> is not of this type.</exception>
        public bool GetBool(string name) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kBool).GetBool();

        /// <summary>Returns the value of the float INI setting named <paramref name="name"/>, which includes its section, such as fMouseHeadingSensitivity:Controls.</summary>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public float GetFloat(string name) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kFloat).GetFloat();

        /// <summary>Returns the value of the integer INI setting named <paramref name="name"/>, which includes its section, such as iSize W:Display.</summary>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public int GetInteger(string name) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kInteger).GetInteger();

        /// <summary>Returns the value of the unsigned integer INI setting named <paramref name="name"/>, which includes its section, such as uGridsToLoad:General.</summary>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public uint GetUnsignedInteger(string name) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kUnsignedInteger).GetUnsignedInteger();

        /// <summary>Returns the value of the string INI setting named <paramref name="name"/>, which includes its section, such as sLanguage:General.</summary>
        /// <returns>The text, or <c>null</c> if the setting stores none.</returns>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public string? GetString(string name) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kString).GetString();

        /// <summary>Sets the bool INI setting named <paramref name="name"/>, which includes its section, such as bShowCompass:Interface, to <paramref name="value"/>.</summary>
        /// <remarks>
        /// The change is in memory, and <see cref="INIPrefSettingCollectionExtensions.Save(INIPrefSettingCollection)"/> writes the prefs to their file. Call on the game's thread.
        /// </remarks>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public void SetBool(string name, bool value) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kBool).SetBool(value);

        /// <summary>
        /// Sets the float INI setting named <paramref name="name"/>, which includes its section, such as fMouseHeadingSensitivity:Controls, to <paramref name="value"/>.
        /// </summary>
        /// <inheritdoc cref="SetBool{T}(T, string, bool)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public void SetFloat(string name, float value) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kFloat).SetFloat(value);

        /// <summary>Sets the integer INI setting named <paramref name="name"/>, which includes its section, such as iSize W:Display, to <paramref name="value"/>.</summary>
        /// <inheritdoc cref="SetBool{T}(T, string, bool)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public void SetInteger(string name, int value) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kInteger).SetInteger(value);

        /// <summary>
        /// Sets the unsigned integer INI setting named <paramref name="name"/>, which includes its section, such as uGridsToLoad:General, to <paramref name="value"/>.
        /// </summary>
        /// <inheritdoc cref="SetBool{T}(T, string, bool)" path="/remarks"/>
        /// <inheritdoc cref="GetBool{T}(T, string)" path="/exception"/>
        public void SetUnsignedInteger(string name, uint value) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kUnsignedInteger).SetUnsignedInteger(value);

        /// <summary>Sets the string INI setting named <paramref name="name"/>, which includes its section, such as sLanguage:General, to <paramref name="value"/>.</summary>
        /// <remarks>
        /// The previous text is not freed.
        /// The change is in memory, and <see cref="INIPrefSettingCollectionExtensions.Save(INIPrefSettingCollection)"/> writes the prefs to their file. Call on the game's thread.
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="value"/> is <c>null</c>.</exception>
        /// <exception cref="KeyNotFoundException">The collection has no setting named <paramref name="name"/>.</exception>
        /// <exception cref="ArgumentException">The setting named <paramref name="name"/> is not of this type.</exception>
        public void SetString(string name, string value) => TypedSettings.RequireType(settings.GetSetting(name), name, Setting.Type.kString).SetString(value);
    }
}
