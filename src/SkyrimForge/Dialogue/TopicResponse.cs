using SkyrimForge.Game;
using SkyrimForge.Quests;
using System;
using System.IO;
using System.Linq;

namespace SkyrimForge.Dialogue;

/// <summary>One response a speaker says, shown as a subtitle, in reply to a <see cref="DialogueTopic"/> the player chooses or in a <see cref="SceneLine"/>.</summary>
public sealed record TopicResponse
{
    /// <summary>
    /// The directory, relative to the game's executable, of SkyrimForge's silent voices, with each plugin's voices in a subdirectory named for its assembly.
    /// </summary>
    public const string VoiceDirectory = @"Data\Sound\Voice\SkyrimForge";

    /// <summary>The shortest duration <see cref="Silence"/> and <see cref="Idle"/> accept.</summary>
    public static TimeSpan MinimumSilence { get; } = TimeSpan.FromSeconds(1);

    internal static TimeSpan LongestSilentVoice { get; } = TimeSpan.FromSeconds(12);

    internal static int GetSilentResponseCount(TimeSpan silenceDuration) => (int)Math.Ceiling(silenceDuration / LongestSilentVoice);

    /// <summary>Creates a response.</summary>
    /// <param name="text">The subtitle.</param>
    /// <param name="voiceRelativePath">
    /// The .fuz voice file, relative to the plugin's subdirectory of <see cref="VoiceDirectory"/>. <see cref="FromVoicePath"/> names a file elsewhere.
    /// Null creates an unvoiced response, shown for about 0.045 seconds per character, from about 3 to 13 total seconds.
    /// A missing file throws <see cref="System.IO.FileNotFoundException"/> from the methods of <see cref="IDialogueBranchFactory"/> for a topic's fixed responses,
    /// from <see cref="IRuntimeQuestFactory.Create"/> for a scene line's fixed responses, and when the menu shows the topic for a topic's computed ones.
    /// A scene line's computed response that specifies a missing file is logged, and the line says nothing.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="voiceRelativePath"/> does not end in .fuz, is rooted, or contains a ".." segment.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <c>null</c>.</exception>
    public TopicResponse(string text, string? voiceRelativePath = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (voiceRelativePath != null)
        {
            CheckVoicePath(voiceRelativePath, $"A voice file outside the plugin's subdirectory of {VoiceDirectory} is named through TopicResponse.FromVoicePath.", nameof(voiceRelativePath));
        }
        Text = text;
        VoiceRelativePath = voiceRelativePath;
    }

    /// <summary>Creates a response voiced by a .fuz file anywhere under the game's Data\Sound\Voice folder, loose or packed in a .bsa archive.</summary>
    /// <param name="text">The subtitle.</param>
    /// <param name="voicePath">The .fuz voice file, relative to Data\Sound\Voice, as in <c>Skyrim.esm\MaleNord\dialoguege_offerservicesto_0007f6bc_1.fuz</c>.</param>
    /// <remarks>
    /// The file of a fixed response, given to the methods of <see cref="IDialogueBranchFactory"/>, to <see cref="IDialogueLineReplacer.Add"/>,
    /// or in a scene line to <see cref="IRuntimeQuestFactory.Create"/>, is looked up by that method if the game's data has loaded,
    /// and a missing file throws <see cref="FileNotFoundException"/> from it. Otherwise the file is looked up as the data loads,
    /// and SkyrimForge logs a missing file as a failure of the plugin and names it in the message the main menu shows.
    /// Every file is also looked up when a reply with the response is first built. A missing file throws <see cref="FileNotFoundException"/> from IDialogueBranch.Show.
    /// Found by the branch's update on each frame, it is logged and stops that update for the rest of the session.
    /// Found as the player chooses a topic, it is logged, and the branch no longer handles a choice of that topic.
    /// In a scene line, it is logged as the line's phase begins and leaves the line silent.
    /// In a line added through <see cref="IDialogueLineReplacer.Add"/>, it is logged as the game chooses the line, and the lines added with the key are removed.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="voicePath"/> does not end in .fuz, is rooted, or contains a ".." segment.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="voicePath"/> is <c>null</c>.</exception>
    public static TopicResponse FromVoicePath(string text, string voicePath)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(voicePath);
        CheckVoicePath(voicePath, @"The path is relative to Data\Sound\Voice.", nameof(voicePath));
        return new TopicResponse(text) { GameVoicePath = voicePath };
    }

    /// <summary>Creates a response that reuses every response of an existing topic info, as the Creation Kit's Shared Info does.</summary>
    /// <param name="infoId">The topic info.</param>
    /// <remarks>
    /// When a reply with the response is built for a speaker, the response is replaced by the info's responses, in the order the game says them,
    /// each resolved as <see cref="FromInfo(FormId{TopicInfo}, int)"/> describes.
    /// A missing info throws <see cref="InvalidOperationException"/> where <see cref="FromVoicePath"/> throws for a missing file.
    /// </remarks>
    public static TopicResponse FromInfo(FormId<TopicInfo> infoId) => new("") { InfoId = infoId };

    /// <summary>Creates a response that reuses one response of an existing topic info.</summary>
    /// <param name="infoId">The topic info.</param>
    /// <param name="responseNumber">
    /// The response's position among the info's responses, counted from 1, in the order the game says them, which is their order in the file.
    /// </param>
    /// <remarks>
    /// When a reply with the response is built for a speaker, the response takes the info's text, emotion, and idles,
    /// and the voice file or sound the game uses for that response and the speaker's voice type. Without either, the text is unvoiced.
    /// <see cref="Text"/> is empty, and the properties that set an emotion or an idle are not used.
    /// A missing info or response throws <see cref="InvalidOperationException"/> where <see cref="FromVoicePath"/> throws for a missing file.
    /// The game deletes a stopped quest's topic infos, other than those of shared info topics, unless its <see cref="QuestFlag.kStartsEnabled"/> flag is set,
    /// and reads them again as the quest starts. An info of a quest that is not running may therefore not exist.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="responseNumber"/> is less than 1.</exception>
    public static TopicResponse FromInfo(FormId<TopicInfo> infoId, int responseNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(responseNumber, 1);
        return new TopicResponse("") { InfoId = infoId, ResponseNumber = responseNumber };
    }

    private static void CheckVoicePath(string path, string pathRule, string parameterName)
    {
        if (!path.EndsWith(".fuz", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The voice file \"{path}\" does not end in .fuz. The game ends a voice on the player's click only where it reads a .fuz.", parameterName);
        }
        if (Path.IsPathRooted(path) || path.Split('\\', '/').Contains(".."))
        {
            throw new ArgumentException($"The voice file \"{path}\" is rooted or contains a \"..\" segment. {pathRule}", parameterName);
        }
    }

    /// <summary>Creates a response with no subtitle and a silent voice lasting about <paramref name="duration"/>, during which the speaker's mouth does not move.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is less than <see cref="MinimumSilence"/>.</exception>
    public static TopicResponse Silence(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, MinimumSilence);
        return new TopicResponse("") { SilenceDuration = duration };
    }

    /// <summary>Creates a silent response lasting about <paramref name="duration"/>, during which the speaker plays <paramref name="idleId"/>.</summary>
    /// <remarks>In a line that also has an unvoiced response with text, the speaker's mouth does not move while that text is shown.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is less than <see cref="MinimumSilence"/>.</exception>
    public static TopicResponse Idle(FormId<Idle> idleId, TimeSpan duration) => Silence(duration) with { SpeakerIdleId = idleId };

    /// <summary>The subtitle, empty for a response from either FromInfo method.</summary>
    public string Text { get; }

    internal TimeSpan? SilenceDuration { get; private init; }

    /// <summary>The .fuz voice file in the plugin's subdirectory of <see cref="VoiceDirectory"/>, or null for a response that names no file there.</summary>
    public string? VoiceRelativePath { get; }

    // Relative to Data\Sound\Voice.
    internal string? GameVoicePath { get; private init; }

    internal FormId<TopicInfo>? InfoId { get; private init; }

    // Null selects every response of the info.
    internal int? ResponseNumber { get; private init; }

    // Resolved when a reply is built, since the game's data may not have loaded when the response is created.
    internal bool IsFromGameData => GameVoicePath != null || InfoId != null;

    /// <summary>The emotion the speaker's face shows during the response, neutral by default.</summary>
    public EmotionType Emotion { get; init; }

    /// <summary>The strength of <see cref="Emotion"/>, from 0 to 100, 50 by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is greater than 100.</exception>
    public uint EmotionValue
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100u);
            field = value;
        }
    } = 50;

    /// <summary>The response's Use Emotion Animation flag, as the Creation Kit labels it.</summary>
    public bool UsesEmotionAnimation { get; init; }

    /// <summary>The idle the speaker plays as the response begins.</summary>
    public FormId<Idle>? SpeakerIdleId { get; init; }

    /// <summary>The response's Listener Idle Animation, as the Creation Kit labels it.</summary>
    public FormId<Idle>? ListenerIdleId { get; init; }

    /// <summary>Converts <paramref name="text"/> to an unvoiced response.</summary>
    public static implicit operator TopicResponse(string text) => new(text);
}
