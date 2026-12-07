namespace SkyrimForge.Game;

internal static class CreatedTopicInfos
{
    // Skyrim.esm's "Take a look." vendor line. A created info shares its single response, which VoiceSilencer replaces with the line's own.
    internal static FormId<TopicInfo> SharedResponsesInfoId { get; } = new(0x0007F6BC);

    /// <summary>Creates a topic of <paramref name="quest"/> with one info, which shares the responses of <see cref="SharedResponsesInfoId"/>, and returns the info.</summary>
    /// <remarks>Call on the game's thread.</remarks>
    internal static TopicInfo Create(Quest quest, DIALOGUE_TYPES.DIALOGUE_TYPE type, DIALOGUE_DATA.Subtype subtype)
    {
        Topic topic = RuntimeForms.Create(FormType.Dialogue).AsTopic()!.Value;
        RuntimeForms.SetTemporary(topic, true);
        DIALOGUE_DATA data = topic.Data;
        data.Type = type;
        data.SetSubtype(subtype);
        topic.OwnerQuest = quest;
        TopicInfo info = RuntimeForms.Create(FormType.Info).AsTopicInfo()!.Value;
        RuntimeForms.SetTemporary(info, true);
        info.ParentTopic = topic;
        info.DataInfo = SharedResponsesInfoId.Form;
        topic.TopicInfos.Replace([info]);
        return info;
    }
}
