using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class Liability
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Type { get; set; } = "Other";

    [Range(typeof(decimal), "0", "999999999.99")]
    [MoneyScale] public decimal CurrentBalance { get; set; }

    [StringLength(100)]
    public string? Institution { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
