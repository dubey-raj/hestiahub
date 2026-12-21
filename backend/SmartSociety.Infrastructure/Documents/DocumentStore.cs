using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Documents;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Documents;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Documents;

public sealed class DocumentStore(
    IConfiguration configuration, SocietyDbContext db, IAuditWriter audit, TimeProvider timeProvider)
    : IDocumentStore
{
    public const long MaximumSize = 5 * 1024 * 1024;

    private static readonly Dictionary<string, (string MediaType, string Extension)> AllowedFiles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ("application/pdf", ".pdf"),
            [".jpg"] = ("image/jpeg", ".jpg"),
            [".jpeg"] = ("image/jpeg", ".jpeg"),
            [".png"] = ("image/png", ".png"),
            [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", ".docx"),
            [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ".xlsx")
        };

    public async Task<StoredDocument> StoreAsync(
        string actorId, string traceId, Guid societyId, string ownerType, Guid ownerId,
        string fileName, string mediaType, long size, Stream content,
        CancellationToken cancellationToken)
    {
        if (size is <= 0 or > MaximumSize)
            throw new InvalidOperationException("The file size must be between 1 byte and 5 MB.");
        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedFiles.TryGetValue(extension, out var allowed) ||
            !string.Equals(mediaType, allowed.MediaType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The file type is not allowed.");
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidOperationException("The file name is invalid.");
        if (ownerType != "Resident" || !await db.Residents.AnyAsync(item =>
                item.Id == ownerId && item.SocietyId == societyId, cancellationToken))
            throw new InvalidOperationException("The document owner does not belong to this society.");
        if (content is null || !content.CanRead || content.CanSeek && content.Length != size)
            throw new InvalidOperationException("The uploaded file stream is invalid.");
        await ValidateSignature(content, extension, cancellationToken);

        var root = GetRoot();
        var societyDirectory = Path.GetFullPath(Path.Combine(root, societyId.ToString("D")));
        EnsureWithin(root, societyDirectory);
        Directory.CreateDirectory(societyDirectory);
        var storageName = Guid.NewGuid().ToString("N") + allowed.Extension;
        var finalPath = Path.GetFullPath(Path.Combine(societyDirectory, storageName));
        EnsureWithin(root, finalPath);
        var temporaryPath = finalPath + ".upload";
        long written = 0;
        try
        {
            content.Position = 0;
            await using (var output = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                var buffer = new byte[65536];
                while (true)
                {
                    var read = await content.ReadAsync(buffer, cancellationToken);
                    if (read == 0)
                        break;
                    written += read;
                    if (written > MaximumSize)
                        throw new InvalidOperationException("The uploaded file exceeds 5 MB.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                if (written != size)
                    throw new InvalidOperationException("The uploaded file length changed.");
                await output.FlushAsync(cancellationToken);
            }
            File.Move(temporaryPath, finalPath);
            var document = new Document
            {
                Id = Guid.NewGuid(), SocietyId = societyId, OwnerType = ownerType,
                OwnerId = ownerId, FileName = Path.GetFileName(fileName), MediaType = allowed.MediaType,
                Size = size, StorageName = storageName, UploadedBy = actorId,
                UploadedAt = timeProvider.GetUtcNow()
            };
            db.Documents.Add(document);
            audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(), ActorId = actorId, SocietyId = societyId,
                Action = "Upload", ResourceType = "Document", ResourceId = document.Id,
                OccurredAt = timeProvider.GetUtcNow(), Outcome = AuditOutcome.Succeeded, TraceId = traceId
            });
            await db.SaveChangesAsync(cancellationToken);
            return new StoredDocument(
                document.Id, document.FileName, document.MediaType, document.Size,
                document.OwnerType, document.OwnerId);
        }
        catch
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
            if (File.Exists(finalPath))
                File.Delete(finalPath);
            throw;
        }
    }

    public async Task<DocumentDownload?> OpenAsync(
        Guid societyId, Guid documentId, CancellationToken cancellationToken)
    {
        var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(
            item => item.Id == documentId && item.SocietyId == societyId, cancellationToken);
        if (document is null)
            return null;
        var root = GetRoot();
        var path = Path.GetFullPath(Path.Combine(root, societyId.ToString("D"), document.StorageName));
        EnsureWithin(root, path);
        var content = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (content.Length != document.Size)
        {
            await content.DisposeAsync();
            throw new InvalidOperationException("The stored document size is inconsistent.");
        }
        return new DocumentDownload(document.FileName, document.MediaType, content, document.Size);
    }

    public static void ValidateConfiguration(IConfiguration configuration) => _ = GetRoot(configuration);

    private string GetRoot() => GetRoot(configuration);

    private static string GetRoot(IConfiguration configuration)
    {
        var configured = configuration["Documents:RootDirectory"];
        if (string.IsNullOrWhiteSpace(configured) || !Path.IsPathFullyQualified(configured) ||
            !Directory.Exists(configured))
            throw new InvalidOperationException(
                "A fully qualified existing Documents:RootDirectory is required before uploads or downloads.");
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(configured));
        var configuredContentRoot = configuration["Application:ContentRoot"];
        if (string.IsNullOrWhiteSpace(configuredContentRoot))
            throw new InvalidOperationException("The application content root is not configured.");
        var contentRoot = Path.GetFullPath(configuredContentRoot);
        if (IsWithin(contentRoot, root) || string.Equals(contentRoot, root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The document root must be outside the application directory.");
        return root;
    }

    private static async Task ValidateSignature(
        Stream stream, string extension, CancellationToken cancellationToken)
    {
        stream.Position = 0;
        var prefix = new byte[8];
        var read = await stream.ReadAsync(prefix, cancellationToken);
        var valid = extension.ToLowerInvariant() switch
        {
            ".pdf" => read >= 5 && prefix[0] == 0x25 && prefix[1] == 0x50 &&
                prefix[2] == 0x44 && prefix[3] == 0x46 && prefix[4] == 0x2D,
            ".jpg" or ".jpeg" => read >= 3 &&
                prefix[0] == 0xFF && prefix[1] == 0xD8 && prefix[2] == 0xFF,
            ".png" => read >= 8 && prefix[0] == 0x89 && prefix[1] == 0x50 &&
                prefix[2] == 0x4E && prefix[3] == 0x47 && prefix[4] == 0x0D &&
                prefix[5] == 0x0A && prefix[6] == 0x1A && prefix[7] == 0x0A,
            ".docx" or ".xlsx" => read >= 4 && prefix[0] == 0x50 && prefix[1] == 0x4B &&
                prefix[2] == 0x03 && prefix[3] == 0x04,
            _ => false
        };
        stream.Position = 0;
        if (!valid)
            throw new InvalidOperationException("The file content does not match its declared type.");
    }

    private static void EnsureWithin(string root, string path)
    {
        if (!IsWithin(root, path))
            throw new InvalidOperationException("The document path is outside the configured storage root.");
    }

    private static bool IsWithin(string root, string path) =>
        Path.GetFullPath(path).StartsWith(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
}
