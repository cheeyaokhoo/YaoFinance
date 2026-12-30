using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using System.Text;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Tests")]

namespace Iris_project.Services;

public static class OwnerCommand
{
    public static async Task<bool> ExecuteAsync(UserManager<IdentityUser> users, string command, string password)
        => (await ApplyAsync(users, command, password)).Succeeded;

    private static async Task<IdentityResult> ApplyAsync(UserManager<IdentityUser> users, string command, string password)
    {
        var owner = await users.Users.SingleOrDefaultAsync();
        if (command == "init")
            return owner == null
                ? await users.CreateAsync(new IdentityUser("owner") { Id = "owner" }, password)
                : IdentityResult.Failed(new IdentityError { Code = "OwnerExists" });

        if (command != "reset-password" || owner?.Id != "owner")
            return IdentityResult.Failed(new IdentityError { Code = "OwnerMissing" });
        var token = await users.GeneratePasswordResetTokenAsync(owner);
        var result = await users.ResetPasswordAsync(owner, token, password);
        if (!result.Succeeded) return result;
        result = await users.ResetAccessFailedCountAsync(owner);
        return result.Succeeded ? await users.SetLockoutEndDateAsync(owner, null) : result;
    }

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        if (args is not ["owner", "init" or "reset-password"] || Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Run owner init or owner reset-password in an interactive terminal.");
            return 1;
        }
        Console.WriteLine($"{app.Environment.EnvironmentName} / {args[1]}");
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var error = await PromptAsync(users, args[1], () => Console.ReadKey(intercept: true), Console.Out);
        if (error == null)
        {
            Console.WriteLine("Owner credentials updated.");
            return 0;
        }
        Console.Error.WriteLine(error);
        return 1;
    }

    internal static async Task<string?> PromptAsync(UserManager<IdentityUser> users, string command,
        Func<ConsoleKeyInfo> next, TextWriter output)
    {
        try
        {
            var exists = await users.Users.AnyAsync();
            if (command == "init" && exists) return "Owner already exists. No credentials changed.";
            if (command == "reset-password" && !exists) return "Owner does not exist. Run owner init first.";

            output.WriteLine($"Use {users.Options.Password.RequiredLength}+ characters including A-Z, a-z, 0-9 and a symbol.");
            output.WriteLine("Input is hidden. Type or use terminal Paste, then press Enter.");
            var password = Read("Password", next, output);
            if (password.Length == 0) return "No password received. Check terminal paste.";
            var confirmation = Read("Confirm", next, output);
            if (password != confirmation) return "Password confirmation does not match.";

            var result = await ApplyAsync(users, command, password);
            if (result.Succeeded) return null;
            return string.Join(" ", result.Errors.Select(error => error.Code switch
            {
                "OwnerExists" or "DuplicateUserName" => "Owner already exists.",
                "OwnerMissing" => "Owner does not exist.",
                "PasswordTooShort" => $"Password requires at least {users.Options.Password.RequiredLength} characters.",
                "PasswordRequiresDigit" => "Password requires a digit (0-9).",
                "PasswordRequiresLower" => "Password requires a lowercase letter (a-z).",
                "PasswordRequiresUpper" => "Password requires an uppercase letter (A-Z).",
                "PasswordRequiresNonAlphanumeric" => "Password requires a non-alphanumeric character.",
                "PasswordRequiresUniqueChars" => "Password needs more distinct characters.",
                _ => "Identity rejected the operation. Check account state and password policy."
            }));
        }
        catch (InvalidDataException) { return "Unsupported control input. Use the terminal Paste action (often Ctrl+Shift+V) and a single-line password."; }
        catch (Exception ex) when (ex is DbException or DbUpdateException)
        {
            return "Database operation failed. Check the runtime database, access and OwnerContext migration. EF defaults to the project database unless explicitly overridden.";
        }
        catch (Exception) { return "Owner operation failed. Check terminal access, database configuration and Identity services."; }
    }

    private static string Read(string label, Func<ConsoleKeyInfo> next, TextWriter output)
    {
        output.Write(label + ": ");
        var value = new StringBuilder();
        bool invalid = false;
        while (true)
        {
            var key = next();
            // Terminal paste may deliver characters without a virtual key code.
            if (key.Key == ConsoleKey.Enter || key.KeyChar is '\r' or '\n')
            {
                output.WriteLine();
                if (invalid) throw new InvalidDataException();
                return value.ToString();
            }
            if (key.Key == ConsoleKey.Backspace || key.KeyChar == '\b')
            {
                if (value.Length > 0)
                {
                    var last = value[value.Length - 1];
                    value.Length--;
                    if (char.IsLowSurrogate(last) && value.Length > 0 && char.IsHighSurrogate(value[value.Length - 1]))
                        value.Length--;
                }
            }
            else if (char.IsControl(key.KeyChar))
            {
                // Raw Ctrl+V is not pasted text. Drain the line without echoing or silently dropping it.
                invalid = true;
            }
            else value.Append(key.KeyChar);
        }
    }
}
