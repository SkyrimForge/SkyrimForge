using System;
using System.Text.RegularExpressions;

namespace SkyrimForge.Game;

// Replaces the tokens <Alias=Name> and <Alias.SubTag=Name> in a quest's text as the game does.
// It compares the token's kind and the alias name without regard to case, and leaves a token of another kind as written.
internal static partial class AliasTokens
{
    [GeneratedRegex("<Alias(?:\\.([^<>=]*))?=([^<>]*)>", RegexOptions.IgnoreCase)]
    private static partial Regex Token { get; }

    // getText returns null where the game has no text, which makes the token invalidText.
    internal static string Replace(string text, Func<string, string?, string?> getText, string invalidText) => Token.Replace(text, match =>
    {
        string? subTag = match.Groups[1].Success ? match.Groups[1].Value : null;
        // The game cuts the sub-tag at Cap and capitalizes the text with the C library's toupper, which changes only ASCII letters.
        int capIndex = subTag?.IndexOf("Cap", StringComparison.Ordinal) ?? -1;
        if (capIndex >= 0)
        {
            subTag = subTag![..capIndex];
        }
        string tokenText = getText(match.Groups[2].Value, subTag) ?? invalidText;
        return capIndex >= 0 && tokenText.Length > 0 && char.IsAsciiLetterLower(tokenText[0]) ? char.ToUpperInvariant(tokenText[0]) + tokenText[1..] : tokenText;
    });

    // The game takes an actor's text from the actor base whose base data it uses: the base, or for a leveled actor its original base or that base's template,
    // and then, while that base uses its template's base data, the template. A template that is not an actor base gives no text.
    internal static string? GetReferenceText(ObjectReference reference, string subTag)
    {
        if (reference.GetBaseObject() is not { } baseObject)
        {
            return null;
        }
        if (baseObject.AsActorBase() is not { } actorBase)
        {
            return baseObject.GetTextForParsedSubTag(subTag);
        }
        TESActorBase? textBase = actorBase.AsTESActorBase();
        if (reference.IsLeveledCreature() && reference.ExtraList.GetByType(ExtraDataType.kLeveledCreature)?.AsExtraLeveledCreature() is { } leveledCreature)
        {
            textBase = leveledCreature.OriginalBase is { } originalBase && UsesTemplateBaseData(originalBase) ? leveledCreature.TemplateBase : leveledCreature.OriginalBase;
        }
        while (textBase is { } templatedBase && UsesTemplateBaseData(templatedBase))
        {
            textBase = templatedBase.AsTESActorBaseData().BaseTemplateForm?.AsActorBase()?.AsTESActorBase();
        }
        return textBase?.GetTextForParsedSubTag(subTag);
    }

    private static bool UsesTemplateBaseData(TESActorBase actorBase) => actorBase.AsTESActorBaseData().ActorData.TemplateUseFlags.HasFlag(ACTOR_BASE_DATA.TEMPLATE_USE_FLAG.kBaseData);
}
