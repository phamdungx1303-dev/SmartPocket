using Microsoft.EntityFrameworkCore;
using SmartPocket.Web.Data;
using SmartPocket.Web.Models;

namespace SmartPocket.Web.Services;

public sealed record CreateCategoryInput(
    string? Name,
    TransactionType Type,
    string? Icon,
    string? Color);

public sealed record CategoryOptionDto(
    int Id,
    string Name,
    TransactionType Type,
    string Icon,
    string Color);

public sealed record CategoryCreateResult(
    bool Succeeded,
    Category? Category,
    IReadOnlyList<(string Field, string Message)> Errors)
{
    public static CategoryCreateResult Success(Category category) =>
        new(true, category, []);

    public static CategoryCreateResult Failure(params (string Field, string Message)[] errors) =>
        new(false, null, errors);
}

public interface ICategoryService
{
    Task<IReadOnlyList<Category>> GetUserCategoriesAsync(
        string userId,
        TransactionType? type = null,
        CancellationToken cancellationToken = default);

    Task<Category?> GetOwnedCategoryAsync(
        string userId,
        int categoryId,
        TransactionType? expectedType = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoryOptionDto>> GetDropdownOptionsAsync(
        string userId,
        TransactionType type,
        CancellationToken cancellationToken = default);

    Task<CategoryCreateResult> CreateAsync(
        string userId,
        CreateCategoryInput input,
        CancellationToken cancellationToken = default);
}

public sealed class CategoryService(ApplicationDbContext dbContext) : ICategoryService
{
    public async Task<IReadOnlyList<Category>> GetUserCategoriesAsync(
        string userId,
        TransactionType? type = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return [];
        }

        var query = dbContext.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId);

        if (type.HasValue)
        {
            query = query.Where(c => c.Type == type.Value);
        }

        return await query
            .OrderBy(c => c.Type)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Category?> GetOwnedCategoryAsync(
        string userId,
        int categoryId,
        TransactionType? expectedType = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || categoryId <= 0)
        {
            return null;
        }

        var query = dbContext.Categories
            .AsNoTracking()
            .Where(c => c.Id == categoryId && c.UserId == userId);

        if (expectedType.HasValue)
        {
            query = query.Where(c => c.Type == expectedType.Value);
        }

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CategoryOptionDto>> GetDropdownOptionsAsync(
        string userId,
        TransactionType type,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || !Enum.IsDefined(type))
        {
            return [];
        }

        return await dbContext.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.Type == type)
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOptionDto(c.Id, c.Name, c.Type, c.Icon, c.Color))
            .ToListAsync(cancellationToken);
    }

    public async Task<CategoryCreateResult> CreateAsync(
        string userId,
        CreateCategoryInput input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return CategoryCreateResult.Failure((string.Empty, "Không xác định được tài khoản người dùng."));
        }

        var errors = new List<(string Field, string Message)>();
        var trimmedName = input.Name?.Trim() ?? string.Empty;

        if (trimmedName.Length == 0)
        {
            errors.Add((nameof(CreateCategoryViewModel.Name), "Vui lòng nhập tên danh mục."));
        }
        else if (trimmedName.Length > CategoryPresets.NameMaxLength)
        {
            errors.Add((nameof(CreateCategoryViewModel.Name), $"Tên danh mục tối đa {CategoryPresets.NameMaxLength} ký tự."));
        }

        if (!Enum.IsDefined(input.Type))
        {
            errors.Add((nameof(CreateCategoryViewModel.Type), "Loại danh mục không hợp lệ."));
        }

        if (!CategoryPresets.TryNormalizeIcon(input.Icon, out var canonicalIcon))
        {
            errors.Add((nameof(CreateCategoryViewModel.Icon), "Biểu tượng không thuộc danh sách cho phép."));
        }

        if (!CategoryPresets.TryNormalizeColor(input.Color, out var canonicalColor))
        {
            errors.Add((nameof(CreateCategoryViewModel.Color), "Màu sắc không thuộc danh sách cho phép."));
        }

        if (errors.Count > 0)
        {
            return CategoryCreateResult.Failure([.. errors]);
        }

        var normalizedName = CategoryPresets.NormalizeName(trimmedName);

        var exists = await dbContext.Categories
            .AsNoTracking()
            .AnyAsync(
                c => c.UserId == userId &&
                     c.Type == input.Type &&
                     c.NormalizedName == normalizedName,
                cancellationToken);

        if (exists)
        {
            return CategoryCreateResult.Failure(
                (nameof(CreateCategoryViewModel.Name), "Danh mục này đã tồn tại cho loại giao dịch đã chọn."));
        }

        var category = new Category
        {
            UserId = userId,
            Name = trimmedName,
            NormalizedName = normalizedName,
            Type = input.Type,
            Icon = canonicalIcon,
            Color = canonicalColor
        };

        dbContext.Categories.Add(category);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return CategoryCreateResult.Success(category);
        }
        catch (DbUpdateException)
        {
            return CategoryCreateResult.Failure(
                (nameof(CreateCategoryViewModel.Name), "Danh mục này đã tồn tại cho loại giao dịch đã chọn."));
        }
    }
}
