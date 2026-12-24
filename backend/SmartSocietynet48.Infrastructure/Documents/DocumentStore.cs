using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SmartSociety.Application.Documents;
using SmartSociety.Application.Infrastructure;
using SmartSociety.Application.Stores;
using SmartSociety.Domain.Auditing;
using SmartSociety.Domain.Documents;
using SmartSocietynet48.Infrastructure.Persistence;

namespace SmartSocietynet48.Infrastructure.Documents
{
    public sealed class DocumentStore : IDocumentStorePort, IDocumentStore
    {
        public const long MaximumSize = DocumentWorkflows.MaximumSize;
        private readonly DatabaseScope _database;
        private readonly SmartSociety.Application.Auditing.IAuditWriter _audit;
        private readonly IClock _clock;
        private readonly DocumentWorkflows _workflows;
        private readonly string _root;

        public DocumentStore(
            DatabaseScope database,
            SmartSociety.Application.Auditing.IAuditWriter audit,
            IClock clock,
            DocumentWorkflows workflows,
            string root)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _workflows = workflows ?? throw new ArgumentNullException(nameof(workflows));
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root) ||
                !Directory.Exists(root))
                throw new InvalidOperationException(
                    "A fully qualified existing document root is required.");
            _root = Path.GetFullPath(root).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        public Task ValidateAsync(
            string fileName, string mediaType, long length, Stream content,
            CancellationToken cancellationToken)
        {
            return _workflows.ValidateAsync(
                fileName, mediaType, length, content, cancellationToken);
        }

        public async Task<Document> StageAsync(
            Document metadata, Stream content, CancellationToken cancellationToken)
        {
            if (metadata == null)
                throw new ArgumentNullException(nameof(metadata));
            var allowed = _workflows.ValidateMetadata(
                metadata.FileName, metadata.MediaType, metadata.Size);
            await _workflows.ValidateContentAsync(
                content, metadata.Size, allowed.Extension, cancellationToken);
            var finalPath = StorePath(metadata);
            var temporaryPath = finalPath + ".upload";
            EnsureWithinRoot(finalPath);
            Directory.CreateDirectory(Path.GetDirectoryName(finalPath));
            long written = 0;
            try
            {
                content.Position = 0;
                using (var output = new FileStream(
                    temporaryPath, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    var buffer = new byte[65536];
                    while (true)
                    {
                        var read = await content.ReadAsync(
                            buffer, 0, buffer.Length, cancellationToken);
                        if (read == 0)
                            break;
                        written += read;
                        _workflows.ValidateMaximumWrittenLength(written);
                        await output.WriteAsync(
                            buffer, 0, read, cancellationToken);
                    }
                    _workflows.ValidateWrittenLength(written, metadata.Size);
                    await output.FlushAsync(cancellationToken);
                }
                File.Move(temporaryPath, finalPath);
                return metadata;
            }
            catch
            {
                if (_workflows.ShouldRemove(File.Exists(temporaryPath)))
                    File.Delete(temporaryPath);
                if (_workflows.ShouldRemove(File.Exists(finalPath)))
                    File.Delete(finalPath);
                throw;
            }
        }

        public async Task<DocumentContent> OpenAsync(
            Guid societyId, Guid documentId, CancellationToken cancellationToken)
        {
            var row = await LoadAsync(societyId, documentId, cancellationToken);
            if (row == null)
                return null;
            var path = StorePath(row.SocietyId, row.StorageName);
            EnsureWithinRoot(path);
            var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length != row.Size)
            {
                stream.Dispose();
                throw new InvalidOperationException(
                    "The stored document size is inconsistent.");
            }
            return new DocumentContent(
                row.FileName, row.MediaType, row.Size, stream);
        }

        public async Task RemoveAsync(
            string storageName, CancellationToken cancellationToken)
        {
            var row = await _database.QuerySingleOrDefaultAsync<DocumentRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FileName"", ""MediaType"",
                         ""Size"", ""StorageName""
                  FROM ""Documents"" WHERE ""StorageName"" = @StorageName
                    AND DATALENGTH(""StorageName"") = DATALENGTH(@StorageName)",
                new { StorageName = storageName }, cancellationToken);
            if (row == null)
                return;
            await RemoveAsync(row.SocietyId, row.StorageName, cancellationToken);
        }

        public async Task<StoredDocument> StoreAsync(
            string actorId, string traceId, Guid societyId, string ownerType,
            Guid ownerId, string fileName, string mediaType, long size,
            Stream content, CancellationToken cancellationToken)
        {
            _workflows.ValidateOwnerType(ownerType);
            if (await _database.ExecuteScalarAsync<int>(
                    @"SELECT COUNT(*) FROM ""Residents""
                      WHERE ""Id"" = @OwnerId AND ""SocietyId"" = @SocietyId",
                    new { OwnerId = ownerId, SocietyId = societyId },
                    cancellationToken) == 0)
                throw new InvalidOperationException(
                    "The document owner does not belong to this society.");
            var allowed = _workflows.ValidateMetadata(fileName, mediaType, size);
            var document = new Document
            {
                Id = Guid.NewGuid(),
                SocietyId = societyId,
                OwnerType = ownerType,
                OwnerId = ownerId,
                FileName = Path.GetFileName(fileName),
                MediaType = allowed.MediaType,
                Size = size,
                StorageName = Guid.NewGuid().ToString("N") + allowed.Extension,
                UploadedBy = actorId,
                UploadedAt = _clock.UtcNow
            };
            await StageAsync(document, content, cancellationToken);
            try
            {
                await _database.BeginAsync(cancellationToken);
                await _database.ExecuteAsync(
                    @"INSERT INTO ""Documents""
                      (""Id"", ""SocietyId"", ""OwnerType"", ""OwnerId"", ""FileName"",
                       ""MediaType"", ""Size"", ""StorageName"", ""UploadedBy"", ""UploadedAt"")
                      VALUES (@Id, @SocietyId, @OwnerType, @OwnerId, @FileName,
                              @MediaType, @Size, @StorageName, @UploadedBy, @UploadedAt)",
                    new
                    {
                        document.Id,
                        document.SocietyId,
                        document.OwnerType,
                        document.OwnerId,
                        document.FileName,
                        document.MediaType,
                        document.Size,
                        document.StorageName,
                        UploadedBy = Guid.Parse(document.UploadedBy),
                        document.UploadedAt
                    }, cancellationToken);
                _audit.Stage(new AuditEvent
                {
                    Id = Guid.NewGuid(),
                    SocietyId = societyId,
                    ActorId = actorId,
                    Action = "Upload",
                    ResourceType = "Document",
                    ResourceId = document.Id,
                    OccurredAt = _clock.UtcNow,
                    Outcome = AuditOutcome.Succeeded,
                    TraceId = traceId
                });
                await _database.CommitAsync(cancellationToken);
                return new StoredDocument(
                    document.Id, document.FileName, document.MediaType,
                    document.Size, document.OwnerType, document.OwnerId);
            }
            catch
            {
                await _database.RollbackAsync(CancellationToken.None);
                await RemoveAsync(societyId, document.StorageName, cancellationToken);
                throw;
            }
        }

        async Task<DocumentDownload> IDocumentStore.OpenAsync(
            Guid societyId, Guid documentId, CancellationToken cancellationToken)
        {
            var row = await LoadAsync(societyId, documentId, cancellationToken);
            if (row == null)
                return null;
            var path = StorePath(row.SocietyId, row.StorageName);
            EnsureWithinRoot(path);
            var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length != row.Size)
            {
                stream.Dispose();
                throw new InvalidOperationException(
                    "The stored document size is inconsistent.");
            }
            return new DocumentDownload(
                row.FileName, row.MediaType, stream, row.Size);
        }

        private Task RemoveAsync(
            Guid societyId, string storageName, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = StorePath(societyId, storageName);
            EnsureWithinRoot(path);
            if (_workflows.ShouldRemove(File.Exists(path)))
                File.Delete(path);
            return Task.CompletedTask;
        }

        private Task<DocumentRow> LoadAsync(
            Guid societyId, Guid documentId, CancellationToken cancellationToken)
        {
            return _database.QuerySingleOrDefaultAsync<DocumentRow>(
                @"SELECT ""Id"", ""SocietyId"", ""FileName"", ""MediaType"", ""Size"", ""StorageName""
                  FROM ""Documents""
                  WHERE ""SocietyId"" = @SocietyId AND ""Id"" = @DocumentId",
                new { SocietyId = societyId, DocumentId = documentId },
                cancellationToken);
        }

        private string StorePath(Document document)
        {
            return StorePath(document.SocietyId, document.StorageName);
        }

        private string StorePath(Guid societyId, string storageName)
        {
            var path = Path.GetFullPath(Path.Combine(
                _root, societyId.ToString("D"), storageName));
            EnsureWithinRoot(path);
            return path;
        }

        private void EnsureWithinRoot(string path)
        {
            var prefix = _root + Path.DirectorySeparatorChar;
            if (!Path.GetFullPath(path).StartsWith(
                    prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "The document path is outside the configured storage root.");
        }

        private sealed class DocumentRow
        {
            public Guid Id { get; set; }
            public Guid SocietyId { get; set; }
            public string FileName { get; set; }
            public string MediaType { get; set; }
            public long Size { get; set; }
            public string StorageName { get; set; }
        }
    }
}
