using System;
using System.Collections.Generic;

namespace SkyrimForge.Game;

internal static class TypedSettings
{
    internal static Setting RequireType(Setting? setting, string name, Setting.Type type)
    {
        Setting found = setting ?? throw new KeyNotFoundException($"The collection has no setting named {name}.");
        Setting.Type settingType = found.GetSettingType();
        if (settingType != type)
        {
            throw new ArgumentException($"{name} is a {settingType} setting, not a {type} setting.", nameof(name));
        }
        return found;
    }
}
