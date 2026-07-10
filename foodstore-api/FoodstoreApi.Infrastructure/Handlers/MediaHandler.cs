using System.Text.RegularExpressions;
using FoodstoreApi.Usecase.DTOs.Media;
using FoodstoreApi.Usecase.Interfaces;
using FoodstoreApi.Core.Entities;
using FoodstoreApi.Infrastructure.Data;
using FoodstoreApi.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace FoodstoreApi.Infrastructure.Handlers;

internal sealed class MediaHandler : IMediaService
{
    private readonly IMediaRepository _repo;
    private readonly IObjectStorage _storage;
    private readonly StoreDbContext _context;

    public MediaHandler(IMediaRepository repo, IObjectStorage storage, StoreDbContext context)
    {
        _repo = repo;
        _storage = storage;
        _context = context;
    }

    public async Task<MediaDto> UploadFileAsync(Stream fileStream, string fileName, string contentType, long fileSize, Guid? uploadedBy, string folder = "misc")
    {
        if (fileStream == null || fileStream.Length == 0)
            throw new ArgumentException("File is empty");

        var ext = Path.GetExtension(fileName);
        var objectName = $"{folder}/{Guid.NewGuid()}{ext}";

        await _storage.UploadAsync(fileStream, objectName, contentType);

        var fileUrl = $"{_storage.PublicUrl}/{objectName}";

        var media = new Media
        {
            FileName = fileName,
            Folder = folder,
            FileUrl = fileUrl,
            FileType = contentType,
            FileSize = fileSize,
            UploadedByEmployee = uploadedBy,
            CreatedAt = DateTime.UtcNow
        };

        var created = await _repo.AddAsync(media);

        return new MediaDto
        {
            Id = created.Id,
            FileName = created.FileName,
            Folder = created.Folder,
            FileUrl = created.FileUrl,
            FileType = created.FileType,
            FileSize = created.FileSize,
            CreatedAt = created.CreatedAt,
            UpdatedAt = created.UpdatedAt,
            CreatedBy = created.CreatedBy,
            UpdatedBy = created.UpdatedBy
        };
    }

    public async Task<MediaDto> UploadFileForCustomerAsync(Stream fileStream, string fileName, string contentType, long fileSize, Guid? uploadedByCustomer, string folder = "misc")
    {
        if (fileStream == null || fileStream.Length == 0)
            throw new ArgumentException("File is empty");

        var ext = Path.GetExtension(fileName);
        var objectName = $"{folder}/{Guid.NewGuid()}{ext}";

        await _storage.UploadAsync(fileStream, objectName, contentType);

        var fileUrl = $"{_storage.PublicUrl}/{objectName}";

        var media = new Media
        {
            FileName = fileName,
            Folder = folder,
            FileUrl = fileUrl,
            FileType = contentType,
            FileSize = fileSize,
            UploadedByCustomer = uploadedByCustomer,
            CreatedAt = DateTime.UtcNow
        };

        var created = await _repo.AddAsync(media);

        return new MediaDto
        {
            Id = created.Id,
            FileName = created.FileName,
            Folder = created.Folder,
            FileUrl = created.FileUrl,
            FileType = created.FileType,
            FileSize = created.FileSize,
            CreatedAt = created.CreatedAt,
            UpdatedAt = created.UpdatedAt,
            CreatedBy = created.CreatedBy,
            UpdatedBy = created.UpdatedBy
        };
    }

    public async Task<bool> DeleteMediaAsync(Guid id)
    {
        var media = await _repo.GetByIdAsync(id);
        if (media == null) return false;

        try
        {
            var objectName = GetObjectName(media.FileUrl);
            await _storage.DeleteAsync(objectName);
        }
        catch { }

        await _repo.DeleteAsync(media);
        return true;
    }

    public async Task<List<MediaDto>> GetAllMediaAsync()
    {
        var mediaList = await _repo.GetAllAsync();
        return mediaList.Select(m => new MediaDto
        {
            Id = m.Id,
            FileName = m.FileName,
            Folder = m.Folder,
            FileUrl = m.FileUrl,
            FileType = m.FileType,
            FileSize = m.FileSize,
            EntityType = m.EntityType,
            EntityId = m.EntityId,
            CreatedAt = m.CreatedAt,
            UpdatedAt = m.UpdatedAt,
            CreatedBy = m.CreatedBy,
            UpdatedBy = m.UpdatedBy
        }).ToList();
    }

    public async Task LinkMediaToEntityAsync(string fileUrl, string entityType, Guid entityId)
    {
        if (string.IsNullOrEmpty(fileUrl)) return;

        var media = await _repo.GetByUrlAsync(fileUrl);
        if (media != null)
        {
            media.EntityType = entityType;
            media.EntityId = entityId;
            await _repo.UpdateAsync(media);
        }
    }

    public async Task DeleteMediaByEntityAsync(string entityType, Guid entityId)
    {
        var mediaList = await _repo.GetByEntityAsync(entityType, entityId);
        foreach (var media in mediaList)
        {
            await DeleteMediaAsync(media.Id);
        }
    }

    public async Task LinkMediaFromContentAsync(string? content, string entityType, Guid entityId)
    {
        if (string.IsNullOrWhiteSpace(content)) return;

        var matches = Regex.Matches(content, @"src\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);
        foreach (Match match in matches)
        {
            if (match.Groups.Count > 1)
            {
                var url = match.Groups[1].Value;
                if (url.Contains(_storage.PublicUrl) || !url.StartsWith("http"))
                {
                     await LinkMediaToEntityAsync(url, entityType, entityId);
                }
            }
        }
    }

    public async Task<ImageUsageResult> CheckImageUsageAsync(string url)
    {
        var usages = new List<ImageUsageDetail>();

        var blogMatch = await _context.BlogPosts.FirstOrDefaultAsync(p =>
            (p.ThumbnailUrl != null && p.ThumbnailUrl.Contains(url)) ||
            (p.OgImageUrl != null && p.OgImageUrl.Contains(url)) ||
            (p.Content != null && p.Content.Contains(url)));
        if (blogMatch != null)
            usages.Add(new ImageUsageDetail("Blog", blogMatch.Title));

        var menuMatch = await _context.MenuItems.FirstOrDefaultAsync(m =>
            m.ImageUrl != null && m.ImageUrl.Contains(url));
        if (menuMatch != null)
            usages.Add(new ImageUsageDetail("Món ăn", menuMatch.Name));

        var catMatch = await _context.Categories.FirstOrDefaultAsync(c =>
            c.ImageUrl != null && c.ImageUrl.Contains(url));
        if (catMatch != null)
            usages.Add(new ImageUsageDetail("Danh mục", catMatch.Name));

        var comboMatch = await _context.Combos.FirstOrDefaultAsync(c =>
            c.ImageUrl != null && c.ImageUrl.Contains(url));
        if (comboMatch != null)
            usages.Add(new ImageUsageDetail("Combo", comboMatch.Name));

        return new ImageUsageResult(url, usages.Count > 0, usages);
    }

    public async Task<HashSet<string>> GetAllUsedImageUrlsAsync()
    {
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var blogUrls = await _context.BlogPosts
            .Where(p => p.ThumbnailUrl != null || p.OgImageUrl != null)
            .Select(p => new { p.ThumbnailUrl, p.OgImageUrl, p.Content })
            .ToListAsync();

        foreach (var blog in blogUrls)
        {
            if (!string.IsNullOrEmpty(blog.ThumbnailUrl)) urls.Add(blog.ThumbnailUrl);
            if (!string.IsNullOrEmpty(blog.OgImageUrl)) urls.Add(blog.OgImageUrl);
            if (!string.IsNullOrEmpty(blog.Content))
            {
                var imgMatches = Regex.Matches(blog.Content, @"src\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                foreach (Match match in imgMatches)
                    if (match.Groups.Count > 1) urls.Add(match.Groups[1].Value);
            }
        }

        var menuUrls = await _context.MenuItems
            .Where(m => m.ImageUrl != null).Select(m => m.ImageUrl!).ToListAsync();
        foreach (var url in menuUrls) urls.Add(url);

        var catUrls = await _context.Categories
            .Where(c => c.ImageUrl != null).Select(c => c.ImageUrl!).ToListAsync();
        foreach (var url in catUrls) urls.Add(url);

        var comboUrls = await _context.Combos
            .Where(c => c.ImageUrl != null).Select(c => c.ImageUrl!).ToListAsync();
        foreach (var url in comboUrls) urls.Add(url);

        return urls;
    }

    private string GetObjectName(string fileUrl)
    {
        var publicUrlPrefix = $"{_storage.PublicUrl}/";
        if (fileUrl.StartsWith(publicUrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return Uri.UnescapeDataString(fileUrl[publicUrlPrefix.Length..]);
        }

        return Uri.UnescapeDataString(new Uri(fileUrl).AbsolutePath.TrimStart('/'));
    }
}
