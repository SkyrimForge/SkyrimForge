using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SkyrimForge.Game;

/// <remarks>Call members on the game's thread, or call ToReplyResponses with no speaker on the worker thread the game chooses an added line on.</remarks>
internal sealed class PluginVoices
{
    private const string dataDirectory = "Data";
    private const string soundVoiceDirectory = @"Sound\Voice";

    private readonly string directory;
    private readonly IGameFileSystem gameFileSystem;

    // Relative to the game's executable. Each path is checked once, since the game reads only the files present when it starts.
    private readonly ConcurrentDictionary<string, bool> foundVoicePaths = new(StringComparer.OrdinalIgnoreCase);

    // Keyed by speaker, whose voice type selects the voice file.
    private readonly Dictionary<(FormId<TopicInfo> InfoId, FormId<Actor> SpeakerId), ReplyResponse[]> infoReplies = [];

    public PluginVoices(string pluginAssemblyName, IGameFileSystem gameFileSystem, IGameEvents events)
    {
        directory = Path.Combine(TopicResponse.VoiceDirectory, pluginAssemblyName);
        this.gameFileSystem = gameFileSystem;
        // Frames run during a load, and a speaker found then can be a reference the load replaces.
        events.OnNewGameOrSaveLoaded.Subscribe(_ => infoReplies.Clear());
    }

    internal void CheckPluginVoiceFile(TopicResponse response)
    {
        if (response.VoiceRelativePath != null)
        {
            _ = GetPluginVoicePath(response.VoiceRelativePath);
        }
    }

    internal void CheckGameVoiceFile(TopicResponse response)
    {
        if (response.GameVoicePath != null)
        {
            _ = GetGameVoicePath(response.GameVoicePath);
        }
    }

    internal ReplyResponse[] ToReplyResponses(IEnumerable<TopicResponse> responses, Actor? speaker) => [.. responses.SelectMany(response => ToReplyResponses(response, speaker))];

    /// <summary>Returns one response, or every response of the info for a response from TopicResponse.FromInfo with no number.</summary>
    internal IReadOnlyList<ReplyResponse> ToReplyResponses(TopicResponse response, Actor? speaker)
    {
        if (response.InfoId is { } infoId)
        {
            ReplyResponse[] replies = GetInfoReplies(infoId, speaker ?? throw new InvalidOperationException($"The response of the topic info {infoId} was built with no speaker."));
            if (response.ResponseNumber is not { } responseNumber)
            {
                return replies;
            }
            if (responseNumber <= replies.Length)
            {
                return [replies[responseNumber - 1]];
            }
            throw new InvalidOperationException($"The topic info {infoId} has {replies.Length} response(s), so it has no response {responseNumber}.");
        }
        ResponseEmotion emotion = new(response.Emotion, response.EmotionValue, response.UsesEmotionAnimation);
        string? voicePath = response.VoiceRelativePath != null ? GetPluginVoicePath(response.VoiceRelativePath) : response.GameVoicePath != null ? GetGameVoicePath(response.GameVoicePath) : null;
        // Only an unvoiced response has a silence duration.
        return [new ReplyResponse(response.Text, voicePath, emotion, response.SpeakerIdleId, response.ListenerIdleId, response.SilenceDuration)];
    }

    private string GetPluginVoicePath(string voiceRelativePath)
    {
        string voiceDirectoryPath = Path.Combine(directory, voiceRelativePath);
        if (!foundVoicePaths.ContainsKey(voiceDirectoryPath))
        {
            string fullPath = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, voiceDirectoryPath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"The voice file {fullPath} does not exist.", fullPath);
            }
            foundVoicePaths[voiceDirectoryPath] = true;
        }
        return voiceDirectoryPath;
    }

    private string GetGameVoicePath(string gameVoicePath)
    {
        string dataPath = Path.Combine(soundVoiceDirectory, gameVoicePath);
        string voicePath = Path.Combine(dataDirectory, dataPath);
        if (!foundVoicePaths.ContainsKey(voicePath))
        {
            if (!gameFileSystem.Exists(dataPath))
            {
                throw new FileNotFoundException($"The game finds no voice file at {dataPath} in its Data folder, loose or in an archive.", dataPath);
            }
            foundVoicePaths[voicePath] = true;
        }
        return voicePath;
    }

    private ReplyResponse[] GetInfoReplies(FormId<TopicInfo> infoId, Actor speaker)
    {
        var key = (infoId, speaker.FormId);
        if (infoReplies.TryGetValue(key, out ReplyResponse[]? knownReplies))
        {
            return knownReplies;
        }
        TopicInfo info = Form.LookupByID(infoId.Value) != null ? infoId.Form : throw new InvalidOperationException(
            $"No topic info has the ID {infoId} in the loaded game. The game deletes the topic infos of a quest after it stops running, unless the quest's kStartsEnabled flag is set, and reads them from the file again as it starts.");
        DialogueItem item = VoiceSilencer.BuildOriginalDialogueItem(info, speaker);
        ReplyResponse[] replies;
        try
        {
            replies = [.. item.Responses.Get().Select(response => new ReplyResponse(response.Text, HasGameVoiceFile(response.Voice) ? response.Voice : null,
                new ResponseEmotion(response.AnimFaceArchType, response.Percent, response.UseEmotion), response.SpeakerIdle?.FormId, response.ListenIdle?.FormId, SoundId: response.VoiceSound?.FormId))];
        }
        finally
        {
            item.Delete();
        }
        infoReplies[key] = replies;
        return replies;
    }

    // The game names a .wav, relative to the game's executable, and plays a .fuz or an .xwm of the same name in its place.
    private bool HasGameVoiceFile(string voicePath)
    {
        string dataPrefix = dataDirectory + @"\";
        string dataPath = voicePath.StartsWith(dataPrefix, StringComparison.OrdinalIgnoreCase) ? voicePath[dataPrefix.Length..] : voicePath;
        return dataPath.Length > 0 && (gameFileSystem.Exists(Path.ChangeExtension(dataPath, ".fuz")) || gameFileSystem.Exists(Path.ChangeExtension(dataPath, ".xwm")) || gameFileSystem.Exists(dataPath));
    }
}
