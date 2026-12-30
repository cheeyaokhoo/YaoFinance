using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Iris_project.Pages;

[AllowAnonymous]
public class LoginModel(SignInManager<IdentityUser> signIn) : PageModel
{
    [BindProperty] public bool RememberMe { get; set; }

    public async Task<IActionResult> OnPostAsync(string password, string? returnUrl)
    {
        var user = await signIn.UserManager.FindByIdAsync("owner");
        if (user != null && !string.IsNullOrEmpty(password) &&
            (await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded)
        {
            await signIn.SignInAsync(user, new Microsoft.AspNetCore.Authentication.AuthenticationProperties
            {
                IsPersistent = RememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(RememberMe ? 336 : 8)
            });
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        }
        ModelState.Clear();
        ModelState.AddModelError("", "Sign-in failed. Please try again later.");
        return Page();
    }
}
