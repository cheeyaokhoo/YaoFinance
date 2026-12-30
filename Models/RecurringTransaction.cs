using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class RecurringTransaction
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, RegularExpression("^(Expense|Transfer)$")]
    public string Type { get; set; } = "Expense";

    [Range(typeof(decimal), "0.01", "999999999.99")]
    [MoneyScale] public decimal Amount { get; set; }

    [Required, StringLength(20), RegularExpression("^Monthly$")]
    public string Frequency { get; set; } = "Monthly";

    [Range(1, 31)]
    public int ScheduledDay { get; set; } = DateTime.Today.Day;

    [DataType(DataType.Date)]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }

    public bool IsActive { get; set; } = true;

    [Required]
    public int AccountId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Account? Account { get; set; }

    public int? DestinationAccountId { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Account? DestinationAccount { get; set; }

    [StringLength(100)]
    public string? Category { get; set; }

    [StringLength(1000)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public ICollection<RecurringTransactionOccurrence> Occurrences { get; set; } = new List<RecurringTransactionOccurrence>();
}
