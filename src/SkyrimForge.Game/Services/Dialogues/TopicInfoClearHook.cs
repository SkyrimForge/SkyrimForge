using SkyrimForge.Hooks;
using System.Runtime.InteropServices;

namespace SkyrimForge.Game;

// After a quest stops running, the game deletes the topic infos of each topic in its dialogue, and it reads them from the file again as the quest starts.
// It cannot reread the infos of a topic created at runtime, which dialogue branches, scene lines, and VoiceSilencer reference by address,
// so the replacement does not delete them.
internal static unsafe class TopicInfoClearHook
{
    // Deletes the topic infos of a topic whose subtype is not SharedInfo.
    // Found by disassembling 1.5.97, 1.6.1170, 1.7.104, and VR 1.4.15, whose address library lacks the identifier.
    internal static GameFunction ClearTopicInfos { get; } = new(24999, 25520, 24999, 0x39E3F0);

    private static delegate* unmanaged<nint, void> originalClearTopicInfos;

    /// <exception cref="System.InvalidOperationException">The detour could not be written.</exception>
    internal static void Install(IFrameworkFunctionHooks functionHooks)
    {
        delegate* unmanaged<nint, void> replacement = &OnClearTopicInfos;
        originalClearTopicInfos = (delegate* unmanaged<nint, void>)functionHooks.DetourFunction(ClearTopicInfos, (nint)replacement);
    }

    // It reads only the topic's form ID and the trampoline's address, assigned before plugins start, so any thread can call it.
    [UnmanagedCallersOnly]
    private static void OnClearTopicInfos(nint topic)
    {
        if (Topic.OrNull(topic)?.IsDynamicForm() != true)
        {
            originalClearTopicInfos(topic);
        }
    }
}
