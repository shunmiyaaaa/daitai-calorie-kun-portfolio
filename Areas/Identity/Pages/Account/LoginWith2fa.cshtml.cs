using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Calory.Areas.Identity.Pages.Account;
[EnableRateLimiting("login")]
public class LoginWith2faModel(SignInManager<IdentityUser> signInManager) : PageModel
{
    [BindProperty, Required, StringLength(20)] public string Code { get; set; } = "";
    public bool RememberMe { get; private set; }
    public async Task<IActionResult> OnGetAsync(bool rememberMe, string? returnUrl = null)
    {
        if (await signInManager.GetTwoFactorAuthenticationUserAsync() is null) return RedirectToPage("./Login");
        RememberMe = rememberMe; return Page();
    }
    public async Task<IActionResult> OnPostAsync(bool rememberMe, string? returnUrl = null)
    {
        returnUrl ??= Url.Page("/Index", new { area = "" });
        if (!ModelState.IsValid) { RememberMe = rememberMe; return Page(); }
        var code = Code.Replace(" ", "").Replace("-", "");
        var result = await signInManager.TwoFactorAuthenticatorSignInAsync(code, rememberMe, false);
        if (result.Succeeded) return LocalRedirect(returnUrl!);
        ModelState.AddModelError("", result.IsLockedOut ? "アカウントは一時的にロックされています。" : "認証コードが正しくありません。");
        RememberMe = rememberMe; return Page();
    }
}
