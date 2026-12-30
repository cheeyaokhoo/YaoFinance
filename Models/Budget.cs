using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class Budget
{
    public int Id { get; set; }

    [Range(2000, 9999)]
    public int Year { get; set; } = DateTime.Today.Year;

    [Range(1, 12)]
    public int Month { get; set; } = DateTime.Today.Month;

    [Required, StringLength(100)]
    public string Category { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "999999999.99")]
    [MoneyScale] public decimal PlannedAmount { get; set; }
}
