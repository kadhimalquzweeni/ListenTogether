using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace ListenTogether.App.Hosting;

/// <summary>Extracts the home-server files embedded in the single-file desktop release.</summary>
public static class HomeServerPayloadExtractor
{
    private static readonly string[] RequiredFiles =
    [
        Path.Combine("scripts", "home-server", "Start-Server.ps1"),
        Path.Combine("scripts", "home-server", "Stop-Server.ps1"),
        Path.Combine("deploy", "Caddyfile.windows"),
        Path.Combine("artifacts", "server", "ListenTogether.Server.exe")
    ];

    public static string Extract(Stream payloadStream, string destinationRoot)
    {
        ArgumentNullException.ThrowIfNull(payloadStream);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationRoot);

        using var payload = new MemoryStream();
        payloadStream.CopyTo(payload);
        var bytes = payload.ToArray();
        var fingerprint = Convert.ToHexString(SHA256.HashData(bytes));
        var parentDirectory = Path.Combine(destinationRoot, "HomeServerRuntime");
        var targetDirectory = Path.Combine(parentDirectory, fingerprint);
        if (HasRequiredFiles(targetDirectory))
            return targetDirectory;

        Directory.CreateDirectory(parentDirectory);
        var temporaryDirectory = Path.Combine(parentDirectory, $"{fingerprint}.tmp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);

        try
        {
            using var archiveStream = new MemoryStream(bytes, writable: false);
            using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read);
            var rootWithSeparator = Path.GetFullPath(temporaryDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            foreach (var entry in archive.Entries)
            {
                var relativePath = entry.FullName.Replace('/', Path.DirectorySeparatorChar).Replace('\\\\', Path.DirectorySeparatorChar);
                if (string.IsNullOrWhiteSpace(relativePath))
                    continue;

                var outputPath = Path.GetFullPath(Path.Combine(temporaryDirectory, relativePath));
                if (!outputPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The embedded home-server package contains an invalid file path.");

                if (entry.FullName.EndsWith("/", StringComparison.Ordinal) ||
                    entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                {
                    Directory.CreateDirectory(outputPath);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
                using var input = entry.Open();
                using var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
                input.CopyTo(output);
            }

            if (!HasPayloadFiles(temporaryDirectory))
                throw new InvalidDataException("The embedded home-server package is incomplete.");

            File.WriteAllText(Path.Combine(temporaryDirectory, ".payload-ready"), fingerprint);
            if (Directory.Exists(targetDirectory))
                Directory.Delete(targetDirectory, recursive: true);
            Directory.Move(temporaryDirectory, targetDirectory);
            return targetDirectory;
        }
        catch
        {
            if (Directory.Exists(temporaryDirectory))
                Directory.Delete(temporaryDirectory, recursive: true);
            throw;
        }
    }

    private static bool HasRequiredFiles(string root) =>
        HasPayloadFiles(root) && File.Exists(Path.Combine(root, ".payload-ready"));

    private static bool HasPayloadFiles(string root) =>
        RequiredFiles.All(relativePath => File.Exists(Path.Combine(root, relativePath)));
}
