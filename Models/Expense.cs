using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class Expense
{
    public int Id { get; set; }
    [DataType(DataType.Date)] public DateTime Date { get; set; } = DateTime.Today;
    [Range(typeof(decimal), "0.01", "999999999.99")] [MoneyScale] public decimal Amount { get; set; }
    [Required, StringLength(50)] public string Type { get; set; } = "Expense";
    [Required, StringLength(100)] public string Category { get; set; } = string.Empty;
    [StringLength(100)] public string? SubCategory { get; set; }
    [StringLength(200)] public string? Merchant { get; set; }
    [Required] public int AccountId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Account? Account { get; set; }
    [StringLength(1000)] public string? Description { get; set; }
    public string? ReceiptImagePath { get; set; }
    public bool AiProcessed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
