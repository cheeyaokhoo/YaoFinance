using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class Transfer
{
    public int Id { get; set; }

    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;

    [Range(typeof(decimal), "0.01", "999999999.99")]
    [MoneyScale] public decimal Amount { get; set; }

    [Required]
    public int FromAccountId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Account? FromAccount { get; set; }

    [Required]
    public int ToAccountId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Account? ToAccount { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
