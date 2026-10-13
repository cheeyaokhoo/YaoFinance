using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class ExcelImportBatch
{
    public int Id { get; set; }

    [Required, StringLength(64)]
    public string Fingerprint { get; set; } = string.Empty;

    [StringLength(200)]
    public string FileName { get; set; } = string.Empty;

    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;

    public int ImportedRows { get; set; }
}
