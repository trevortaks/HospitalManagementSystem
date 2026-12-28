using HospitalMS.Common.Storage;
using Microsoft.Extensions.Configuration;

namespace HospitalMS.Business.Services;

public sealed class LocalFileStorageService(IConfiguration configuration) : IFileStorageService
{
    private string BasePath => configuration["FileStorage:BasePath"]
        ?? Path.Combine(Path.GetTempPath(), "hospitalms-files");

    public async Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(BasePath);

        var ext = Path.GetExtension(fileName);
        var storageName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Locate(storageName);

        try
        {
            await using var file = File.Create(fullPath);
            await content.CopyToAsync(file, cancellationToken);
        }
        catch
        {
            File.Delete(fullPath); // half a file is of no use to anyone
            throw;
        }
        return storageName;
    }

    public Task<Stream> DownloadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = Locate(storagePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Stored file not found.", storagePath);

        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = Locate(storagePath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }

    /// <summary>Files lie directly in the folder, so a name that leads anywhere else is wrong.</summary>
    private string Locate(string storageName) =>
        storageName.Length > 0 && storageName is not ("." or "..") && storageName.IndexOfAny(['/', '\\', '\0']) < 0
            ? Path.Combine(BasePath, storageName)
            : throw new ArgumentException("This is not the name of a stored file.", nameof(storageName));
}
