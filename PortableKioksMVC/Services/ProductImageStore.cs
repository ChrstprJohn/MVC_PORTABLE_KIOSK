namespace PortableKioksMVC.Services;

public sealed class ProductImageStore(IWebHostEnvironment environment, ILogger<ProductImageStore> logger)
{
    private const string VirtualFolder = "~/Content/images/product-variants/uploads/";
    private const int MaximumSize = 3 * 1024 * 1024;
    private string PhysicalFolder => Path.Combine(environment.WebRootPath, "Content", "images", "product-variants", "uploads");

    public async Task<string?> SaveAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
            return null;
        if (file.Length > MaximumSize)
            throw new ArgumentException("The variant image cannot exceed 3 MB.");

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            throw new ArgumentException("Only JPG, PNG, and WebP images are allowed.");

        if (file.Length < 12)
            throw new ArgumentException("The uploaded file is not a supported image.");

        await using var source = file.OpenReadStream();
        var header = new byte[12];
        await source.ReadExactlyAsync(header, cancellationToken);
        if (!IsMatchingImage(extension, file.ContentType, header))
            throw new ArgumentException("The uploaded file is not a supported image.");

        var fileName = Guid.NewGuid().ToString("N") + extension;
        var virtualPath = VirtualFolder + fileName;
        bool created = false;
        try
        {
            Directory.CreateDirectory(PhysicalFolder);
            await using var destination = new FileStream(Path.Combine(PhysicalFolder, fileName),
                FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 81920, useAsync: true);
            created = true;
            await destination.WriteAsync(header, cancellationToken);
            await source.CopyToAsync(destination, cancellationToken);
            return virtualPath;
        }
        catch
        {
            if (created)
                Delete(virtualPath);
            throw;
        }
    }

    public void Delete(string? virtualPath)
    {
        if (virtualPath is null || !virtualPath.StartsWith(VirtualFolder, StringComparison.OrdinalIgnoreCase))
            return;

        var fileName = virtualPath[VirtualFolder.Length..];
        if (fileName.Length == 0 || fileName.IndexOfAny(['/', '\\', ':']) >= 0 || fileName is "." or "..")
            return;

        try
        {
            File.Delete(Path.Combine(PhysicalFolder, fileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Could not clean up product variant image {FileName}.", fileName);
        }
    }

    private static bool IsMatchingImage(string extension, string contentType, ReadOnlySpan<byte> header) =>
        extension switch
        {
            ".jpg" or ".jpeg" => string.Equals(contentType, "image/jpeg", StringComparison.OrdinalIgnoreCase)
                && header[..3].SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF }),
            ".png" => string.Equals(contentType, "image/png", StringComparison.OrdinalIgnoreCase)
                && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".webp" => string.Equals(contentType, "image/webp", StringComparison.OrdinalIgnoreCase)
                && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8),
            _ => false
        };
}
