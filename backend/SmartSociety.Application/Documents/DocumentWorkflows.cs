namespace SmartSociety.Application.Documents;

public sealed record AllowedDocumentType(
    string Extension, string MediaType);

public sealed class DocumentWorkflows
{
    public const long MaximumSize = 5 * 1024 * 1024;

    private static readonly Dictionary<string, AllowedDocumentType> AllowedFiles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = new(".pdf", "application/pdf"),
            [".jpg"] = new(".jpg", "image/jpeg"),
            [".jpeg"] = new(".jpeg", "image/jpeg"),
            [".png"] = new(".png", "image/png"),
            [".docx"] = new(
                ".docx",
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            [".xlsx"] = new(
                ".xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
        };

    public async Task<AllowedDocumentType> ValidateAsync(
        string fileName,
        string mediaType,
        long size,
        Stream content,
        CancellationToken cancellationToken)
    {
        var allowed = ValidateMetadata(fileName, mediaType, size);
        await ValidateContentAsync(content, size, allowed.Extension, cancellationToken);
        return allowed;
    }

    public AllowedDocumentType ValidateMetadata(
        string fileName, string mediaType, long size)
    {
        if (size is <= 0 or > MaximumSize)
        {
            throw new InvalidOperationException(
                "The file size must be between 1 byte and 5 MB.");
        }
        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension) ||
            !AllowedFiles.TryGetValue(extension, out var allowed) ||
            !string.Equals(
                mediaType, allowed.MediaType, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The file type is not allowed.");
        }
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidOperationException("The file name is invalid.");
        }
        return allowed;
    }

    public async Task ValidateContentAsync(
        Stream content,
        long size,
        string extension,
        CancellationToken cancellationToken)
    {
        if (content is null || !content.CanRead ||
            content.CanSeek && content.Length != size)
        {
            throw new InvalidOperationException(
                "The uploaded file stream is invalid.");
        }

        await ValidateSignatureAsync(content, extension, cancellationToken);
    }

    public void ValidateOwnerType(string ownerType)
    {
        if (ownerType != "Resident")
        {
            throw new InvalidOperationException(
                "The document owner does not belong to this society.");
        }
    }

    public void ValidateWrittenLength(long written, long expected)
    {
        ValidateMaximumWrittenLength(written);
        if (written != expected)
        {
            throw new InvalidOperationException(
                "The uploaded file length changed.");
        }
    }

    public void ValidateMaximumWrittenLength(long written)
    {
        if (written > MaximumSize)
        {
            throw new InvalidOperationException(
                "The uploaded file exceeds 5 MB.");
        }
    }

    public bool ShouldRemove(bool exists) => exists;

    private static async Task ValidateSignatureAsync(
        Stream stream, string extension, CancellationToken cancellationToken)
    {
        stream.Position = 0;
        var prefix = new byte[8];
        var read = await stream.ReadAsync(
            prefix, 0, prefix.Length, cancellationToken);
        var valid = extension.ToLowerInvariant() switch
        {
            ".pdf" => read >= 5 &&
                prefix[0] == 0x25 &&
                prefix[1] == 0x50 &&
                prefix[2] == 0x44 &&
                prefix[3] == 0x46 &&
                prefix[4] == 0x2D,
            ".jpg" or ".jpeg" => read >= 3 &&
                prefix[0] == 0xFF &&
                prefix[1] == 0xD8 &&
                prefix[2] == 0xFF,
            ".png" => read >= 8 &&
                prefix[0] == 0x89 &&
                prefix[1] == 0x50 &&
                prefix[2] == 0x4E &&
                prefix[3] == 0x47 &&
                prefix[4] == 0x0D &&
                prefix[5] == 0x0A &&
                prefix[6] == 0x1A &&
                prefix[7] == 0x0A,
            ".docx" or ".xlsx" => read >= 4 &&
                prefix[0] == 0x50 &&
                prefix[1] == 0x4B &&
                prefix[2] == 0x03 &&
                prefix[3] == 0x04,
            _ => false
        };
        stream.Position = 0;
        if (!valid)
        {
            throw new InvalidOperationException(
                "The file content does not match its declared type.");
        }
    }
}
