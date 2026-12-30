using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class Income
{
    public int Id { get; set; }

    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [Required, StringLength(150)]
    public string Source { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "999999999.99")]
    [MoneyScale] public decimal Amount { get; set; }

    [Required] public int AccountId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Account? Account { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
