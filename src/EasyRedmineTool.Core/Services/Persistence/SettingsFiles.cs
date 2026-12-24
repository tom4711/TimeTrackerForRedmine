namespace EasyRedmineTool.Core.Services.Persistence;

using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

/// <summary>Locking and atomic replacement shared by the settings file and the ticket files next to it.</summary>
internal static class SettingsFiles
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Failures of the disk or of its content; everything else is a bug and must not be swallowed.</summary>
    public static bool IsStorageFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException;

    public static async Task<FileStream> LockAsync(string settingsFilePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settingsFilePath))!);
        var waiting = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                // FileShare.None is enforced across processes. Keep the lock file after releasing it:
                // deleting it would allow another writer to lock a different inode at the same path.
                return new FileStream(settingsFilePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (waiting.Elapsed < LockTimeout)
            {
                await Task.Delay(20).ConfigureAwait(false);
            }
        }
    }

    public static async Task WriteAtomicallyAsync<T>(string path, T value, JsonTypeInfo<T> typeInfo, bool overwrite = true)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
                await JsonSerializer.SerializeAsync(stream, value, typeInfo).ConfigureAwait(false);
            File.Move(temporary, path, overwrite);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
