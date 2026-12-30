using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Iris_project.Models;

public class SavingsPlan
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string PlanType { get; set; } = "Investment";

    [Column("MonthlyAmount")]
    [Range(typeof(decimal), "0.01", "999999999.99")]
    [MoneyScale] public decimal PlannedAmount { get; set; }

    [Required, StringLength(20), RegularExpression("^Monthly$")]
    public string Frequency { get; set; } = "Monthly";

    [Range(1, 31)]
    public int? DayOfMonth { get; set; }

    [DataType(DataType.Date)]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }

    public int? InvestmentId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Investment? Investment { get; set; }

    [StringLength(100)]
    public string? Institution { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
}
