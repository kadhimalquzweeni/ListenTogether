using System.IO.Compression;
using ListenTogether.App.Hosting;

namespace ListenTogether.Tests.Hosting;

public sealed class HomeServerPayloadExtractorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ListenTogether.PayloadTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Extract_CreatesExpectedRuntimeLayout_AndReusesIt()
    {
        using var payload = CreatePayload();
        var firstPath = HomeServerPayloadExtractor.Extract(payload, _root);

        Assert.True(File.Exists(Path.Combine(firstPath, "scripts", "home-server", "Start-Server.ps1")));
        Assert.True(File.Exists(Path.Combine(firstPath, "scripts", "home-server", "Stop-Server.ps1")));
        Assert.True(File.Exists(Path.Combine(firstPath, "deploy", "Caddyfile.windows")));
        Assert.True(File.Exists(Path.Combine(firstPath, "artifacts", "server", "ListenTogether.Server.exe")));

        using var secondPayload = CreatePayload();
        var secondPath = HomeServerPayloadExtractor.Extract(secondPayload, _root);
        Assert.Equal(firstPath, secondPath);
    }

    [Fact]
    public void Extract_RejectsEntriesThatEscapeDestination()
    {
        using var payload = new MemoryStream();
        using (var archive = new ZipArchive(payload, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("../../escaped.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("not allowed");
        }
        payload.Position = 0;

        Assert.Throws<InvalidDataException>(() => HomeServerPayloadExtractor.Extract(payload, _root));
        Assert.False(File.Exists(Path.Combine(_root, "escaped.txt")));
    }

    private static MemoryStream CreatePayload()
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(archive, "scripts/home-server/Start-Server.ps1");
            AddEntry(archive, "scripts/home-server/Stop-Server.ps1");
            AddEntry(archive, "deploy/Caddyfile.windows");
            AddEntry(archive, "artifacts/server/ListenTogether.Server.exe");
        }
        stream.Position = 0;
        return stream;
    }

    private static void AddEntry(ZipArchive archive, string path)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open());
        writer.Write("test payload");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
