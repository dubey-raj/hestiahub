using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartSociety.Application.Auditing;
using SmartSociety.Application.Documents;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Documents;
using SmartSociety.Infrastructure.Persistence;

namespace SmartSociety.Infrastructure.Documents;

public sealed class DocumentStore(
    IConfiguration configuration, SocietyDbContext db, SmartSociety.Application.Auditing.IAuditWriter audit,
    IClock clock, DocumentWorkflows workflows)
    : IDocumentStore
{
    public const long MaximumSize = DocumentWorkflows.MaximumSize;

    public async Task<StoredDocument> StoreAsync(
        string actorId, string traceId, Guid societyId, string ownerType, Guid ownerId,
        string fileName, string mediaType, long size, Stream content,
        CancellationToken cancellationToken)
    {
        var allowed = workflows.ValidateMetadata(fileName, mediaType, size);
        workflows.ValidateOwnerType(ownerType);
        if (!await db.Residents.AnyAsync(item =>
                item.Id == ownerId && item.SocietyId == societyId, cancellationToken))
            throw new InvalidOperationException("The document owner does not belong to this society.");
        await workflows.ValidateContentAsync(
            content, size, allowed.Extension, cancellationToken);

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
                    workflows.ValidateMaximumWrittenLength(written);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                workflows.ValidateWrittenLength(written, size);
                await output.FlushAsync(cancellationToken);
            }
            File.Move(temporaryPath, finalPath);
            var document = new Document
            {
                Id = Guid.NewGuid(), SocietyId = societyId, OwnerType = ownerType,
                OwnerId = ownerId, FileName = Path.GetFileName(fileName), MediaType = allowed.MediaType,
                Size = size, StorageName = storageName, UploadedBy = actorId,
                UploadedAt = clock.UtcNow
            };
            db.Documents.Add(document);
            audit.Stage(new AuditEvent
            {
                Id = Guid.NewGuid(), ActorId = actorId, SocietyId = societyId,
                Action = "Upload", ResourceType = "Document", ResourceId = document.Id,
                OccurredAt = clock.UtcNow, Outcome = AuditOutcome.Succeeded, TraceId = traceId
            });
            await db.SaveChangesAsync(cancellationToken);
            return new StoredDocument(
                document.Id, document.FileName, document.MediaType, document.Size,
                document.OwnerType, document.OwnerId);
        }
        catch
        {
            if (workflows.ShouldRemove(File.Exists(temporaryPath)))
                File.Delete(temporaryPath);
            if (workflows.ShouldRemove(File.Exists(finalPath)))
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

