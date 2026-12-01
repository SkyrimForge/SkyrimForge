using SkyrimForge.Dialogue;
using SkyrimForge.Events;
using System;
using System.Collections.Generic;
using System.IO;

namespace SkyrimForge.Game;

/// <remarks>Call members on the game's thread.</remarks>
internal sealed class PluginVoices
{
    private const string dataDirectory = "Data";
    private const string soundVoiceDirectory = @"Sound\Voice";

    private readonly string directory;
    private readonly IGameFileSystem gameFileSystem;

    // Relative to the game's executable. Each path is checked once, since the game reads only the files present when it starts.
    private readonly HashSet<string> foundVoicePaths = new(StringComparer.OrdinalIgnoreCase);

    // Keyed by speaker, whose voice type selects the voice file.
    private readonly Dictionary<(FormId<TopicInfo> InfoId, int ResponseNumber, FormId<Actor> SpeakerId), ReplyResponse> infoReplies = [];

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

    /// <summary>
    /// Resolves <paramref name="response"/> to the text and voice file the game is given. A response from <see cref="TopicResponse.FromInfo"/> requires <paramref name="speaker"/>.
    /// </summary>
    internal ReplyResponse ToReplyResponse(TopicResponse response, Actor? speaker)
    {
        if (response.InfoId is { } infoId)
        {
            return GetInfoReply(infoId, response.ResponseNumber, speaker ?? throw new InvalidOperationException($"The response of the topic info {infoId} was built with no speaker."));
        }
        ResponseEmotion emotion = new(response.Emotion, response.EmotionValue, response.UsesEmotionAnimation);
        string? voicePath = response.VoiceRelativePath != null ? GetPluginVoicePath(response.VoiceRelativePath) : response.GameVoicePath != null ? GetGameVoicePath(response.GameVoicePath) : null;
        // Only an unvoiced response has a silence duration.
        return new ReplyResponse(response.Text, voicePath, emotion, response.SpeakerIdleId, response.ListenerIdleId, response.SilenceDuration);
    }

    private string GetPluginVoicePath(string voiceRelativePath)
    {
        string voiceDirectoryPath = Path.Combine(directory, voiceRelativePath);
        if (!foundVoicePaths.Contains(voiceDirectoryPath))
        {
            string fullPath = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, voiceDirectoryPath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"The voice file {fullPath} does not exist.", fullPath);
            }
            foundVoicePaths.Add(voiceDirectoryPath);
        }
        return voiceDirectoryPath;
    }

    private string GetGameVoicePath(string gameVoicePath)
    {
        string dataPath = Path.Combine(soundVoiceDirectory, gameVoicePath);
        string voicePath = Path.Combine(dataDirectory, dataPath);
        if (!foundVoicePaths.Contains(voicePath))
        {
            if (!gameFileSystem.Exists(dataPath))
            {
                throw new FileNotFoundException($"The game finds no voice file at {dataPath} in its Data folder, loose or in an archive.", dataPath);
            }
            foundVoicePaths.Add(voicePath);
        }
        return voicePath;
    }

    private ReplyResponse GetInfoReply(FormId<TopicInfo> infoId, int responseNumber, Actor speaker)
    {
        var key = (infoId, responseNumber, speaker.FormId);
        if (infoReplies.TryGetValue(key, out ReplyResponse knownReply))
        {
            return knownReply;
        }
        DialogueItem item = VoiceSilencer.BuildOriginalDialogueItem(infoId.Form, speaker);
        ReplyResponse reply;
        try
        {
            IReadOnlyList<DialogueResponse> responses = item.Responses.Get();
            if (responseNumber > responses.Count)
            {
                throw new InvalidOperationException($"The topic info {infoId} has {responses.Count} response(s), so it has no response {responseNumber}.");
            }
            DialogueResponse response = responses[responseNumber - 1];
            ResponseEmotion emotion = new(response.AnimFaceArchType, response.Percent, response.UseEmotion);
            string? voicePath = HasGameVoiceFile(response.Voice) ? response.Voice : null;
            reply = new ReplyResponse(response.Text, voicePath, emotion, response.SpeakerIdle?.FormId, response.ListenIdle?.FormId);
        }
        finally
        {
            item.Delete();
        }
        infoReplies[key] = reply;
        return reply;
    }

    // The game names a .wav, relative to the game's executable, and plays a .fuz or an .xwm of the same name in its place.
    private bool HasGameVoiceFile(string voicePath)
    {
        string dataPrefix = dataDirectory + @"\";
        string dataPath = voicePath.StartsWith(dataPrefix, StringComparison.OrdinalIgnoreCase) ? voicePath[dataPrefix.Length..] : voicePath;
        return dataPath.Length > 0 && (gameFileSystem.Exists(Path.ChangeExtension(dataPath, ".fuz")) || gameFileSystem.Exists(Path.ChangeExtension(dataPath, ".xwm")) || gameFileSystem.Exists(dataPath));
    }
}
