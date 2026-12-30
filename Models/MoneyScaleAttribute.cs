using System.ComponentModel.DataAnnotations;

namespace Iris_project.Models;

public sealed class MoneyScaleAttribute() : ValidationAttribute("Use no more than two decimal places.")
{
    public override bool IsValid(object? value) => value is not decimal amount || decimal.Round(amount, 2) == amount;
}
