using System.IO.Abstractions;
using System.Runtime.InteropServices;

namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Process-wide registry that coordinates <see cref="SharedFileWriter"/> instances by
/// file system and normalized full path so multiple exporters targeting the same file
/// share a single lock and stream.
/// </summary>
internal static class SharedFileWriterRegistry
{
    private static readonly object RegistryLock = new();
    private static readonly StringComparer PathComparer = RuntimeInformation.IsOSPlatform(
        OSPlatform.Windows
    )
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private static readonly Dictionary<WriterKey, SharedFileWriter> Writers = new();

    /// <summary>
    /// Acquires a reference-counted <see cref="SharedFileWriter"/> for the specified path.
    /// </summary>
    public static SharedFileWriter Acquire(
        IFileSystem fileSystem,
        string path,
        bool append,
        bool createDirectory
    )
    {
        if (fileSystem == null)
            throw new ArgumentNullException(nameof(fileSystem));
        if (string.IsNullOrEmpty(path))
            throw new ArgumentException("File path must not be null or empty.", nameof(path));

        var fullPath = fileSystem.Path.GetFullPath(path);
        var key = new WriterKey(fileSystem, fullPath);

        lock (RegistryLock)
        {
            if (Writers.TryGetValue(key, out var existing))
            {
                existing.RefCount++;
                return existing;
            }

            var writer = new SharedFileWriter(fileSystem, fullPath, append, createDirectory)
            {
                RefCount = 1,
            };
            Writers[key] = writer;
            return writer;
        }
    }

    /// <summary>
    /// Releases a reference to a <see cref="SharedFileWriter"/>, disposing its stream when
    /// the final reference is released.
    /// </summary>
    public static void Release(SharedFileWriter writer)
    {
        if (writer == null)
        {
            return;
        }

        var key = new WriterKey(writer.FileSystem, writer.FullPath);
        var shouldDispose = false;

        lock (RegistryLock)
        {
            if (Writers.TryGetValue(key, out var existing) && ReferenceEquals(existing, writer))
            {
                existing.RefCount--;
                if (existing.RefCount <= 0)
                {
                    Writers.Remove(key);
                    shouldDispose = true;
                }
            }
        }

        if (shouldDispose)
        {
            writer.DisposeStream();
        }
    }

    private readonly struct WriterKey : IEquatable<WriterKey>
    {
        private readonly IFileSystem fileSystem;
        private readonly string fullPath;

        public WriterKey(IFileSystem fileSystem, string fullPath)
        {
            this.fileSystem = fileSystem;
            this.fullPath = fullPath;
        }

        public bool Equals(WriterKey other)
        {
            return ReferenceEquals(this.fileSystem, other.fileSystem)
                && PathComparer.Equals(this.fullPath, other.fullPath);
        }

        public override bool Equals(object? obj)
        {
            return obj is WriterKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + this.fileSystem.GetHashCode();
                hash = (hash * 31) + PathComparer.GetHashCode(this.fullPath);
                return hash;
            }
        }
    }
}
