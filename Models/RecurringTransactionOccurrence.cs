using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class RecurringTransactionOccurrence
{
    public int Id { get; set; }

    [Required]
    public int RecurringTransactionId { get; set; }
    public RecurringTransaction? RecurringTransaction { get; set; }

    [DataType(DataType.Date)]
    public DateTime OccurrenceDate { get; set; }

    public DateTime PostedAt { get; set; } = DateTime.UtcNow;
}
