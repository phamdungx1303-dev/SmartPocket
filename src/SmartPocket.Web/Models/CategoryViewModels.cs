using System.ComponentModel.DataAnnotations;

namespace SmartPocket.Web.Models;

public sealed class CreateCategoryViewModel
{
    [Display(Name = "Tên danh mục")]
    [Required(ErrorMessage = "Vui lòng nhập tên danh mục.")]
    [StringLength(CategoryPresets.NameMaxLength, ErrorMessage = "Tên danh mục tối đa 60 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Loại danh mục")]
    [Required(ErrorMessage = "Vui lòng chọn loại danh mục.")]
    public TransactionType Type { get; set; } = TransactionType.Expense;

    [Display(Name = "Biểu tượng")]
    [Required(ErrorMessage = "Vui lòng chọn biểu tượng.")]
    public string Icon { get; set; } = CategoryPresets.DefaultIcon;

    [Display(Name = "Màu sắc")]
    [Required(ErrorMessage = "Vui lòng chọn màu sắc.")]
    public string Color { get; set; } = CategoryPresets.DefaultColor;
}

public sealed class CategoriesIndexViewModel
{
    public CreateCategoryViewModel Form { get; init; } = new();
    public IReadOnlyList<Category> ExpenseCategories { get; init; } = [];
    public IReadOnlyList<Category> IncomeCategories { get; init; } = [];
    public string? SuccessMessage { get; init; }
}
