using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public class Account
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string Type { get; set; } = "Bank";

    public bool IsActive { get; set; } = true;

    [Range(typeof(decimal), "0", "999999999.99")]
    [MoneyScale] public decimal StartingBalance { get; set; }

    // Signed running adjustment total for corrections that are not income or expenses.
    [Range(typeof(decimal), "-999999999.99", "999999999.99")]
    [MoneyScale] public decimal BalanceAdjustment { get; set; }

    [StringLength(100)]
    public string? Institution { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public ICollection<Expense> Expenses { get; set; } = new List<Expense>();
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public ICollection<Income> IncomeEntries { get; set; } = new List<Income>();
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public ICollection<Transfer> TransfersFrom { get; set; } = new List<Transfer>();
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public ICollection<Transfer> TransfersTo { get; set; } = new List<Transfer>();
}
