namespace SkyrimForge;

/// <summary>The files under the game's Data folder, whether loose or packed in a .bsa archive.</summary>
/// <remarks>
/// A path is relative to the Data folder, as in <c>Interface\Controls\PC\keyboard_english.txt</c>, and is not case-sensitive.
/// Either separator is accepted.
/// Members throw until <see cref="Events.IGameEvents.OnDataLoaded"/> is raised, and can then be called on any thread until the game starts to exit.
/// Each call takes a lock that the game also takes to look up its own files, so calls made continuously on multiple threads can delay the game's frames.
/// </remarks>
public interface IGameFileSystem
{
    /// <summary>Whether the game finds a file at the path.</summary>
    /// <exception cref="System.ArgumentNullException"><paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="System.InvalidOperationException"><see cref="Events.IGameEvents.OnDataLoaded"/> has not been raised.</exception>
    bool Exists(string path);

    /// <summary>Reads the entire file at the path.</summary>
    /// <exception cref="System.IO.FileNotFoundException">The game finds no file at the path.</exception>
    /// <exception cref="System.IO.IOException">The game found the file and reported an error reading it.</exception>
    /// <exception cref="System.ArgumentNullException"><paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="System.InvalidOperationException"><see cref="Events.IGameEvents.OnDataLoaded"/> has not been raised.</exception>
    byte[] ReadAllBytes(string path);
}
