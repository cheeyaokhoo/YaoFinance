using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages;

public class ChangePasswordModel(SignInManager<IdentityUser> signIn) : PageModel
{
    public async Task<IActionResult> OnPostAsync(string current, string password, string confirm)
    {
        var user = await signIn.UserManager.GetUserAsync(User);
        if (ModelState.IsValid && user != null && password == confirm &&
            (await signIn.UserManager.ChangePasswordAsync(user, current, password)).Succeeded)
            return await OnPostLogoutAsync();

        ModelState.AddModelError("", "Password change failed. Check your passwords and try again.");
        return Page();
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await signIn.SignOutAsync();
        return RedirectToPage("/Login");
    }
}
