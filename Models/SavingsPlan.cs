using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class SavingsPlan
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string PlanType { get; set; } = "Investment";

    [Range(typeof(decimal), "0.01", "999999999.99")]
    public decimal MonthlyAmount { get; set; }

    [Range(1, 31)]
    public int? DayOfMonth { get; set; }

    [StringLength(100)]
    public string? Institution { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
}
