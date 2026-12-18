using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Calory.Areas.Identity.Pages.Account;

[EnableRateLimiting("login")]
public class LoginModel(SignInManager<IdentityUser> signInManager) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string? ReturnUrl { get; set; }
    public IReadOnlyList<AuthenticationScheme> ExternalProviders { get; private set; } = [];
    public sealed class InputModel
    {
        [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
        [Required, DataType(DataType.Password), StringLength(128)] public string Password { get; set; } = "";
        [Display(Name = "ログイン状態を保持する")] public bool RememberMe { get; set; } = true;
    }
    public async Task OnGetAsync(string? returnUrl = null, bool externalError = false)
    {
        if (User.Identity?.IsAuthenticated == true) { Response.Redirect(Url.Page("/Index", new { area = "" })!); return; }
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        ReturnUrl = returnUrl;
        if (externalError) ModelState.AddModelError("", "Googleログインを完了できませんでした。もう一度お試しください。");
        await LoadExternalProvidersAsync();
    }
    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Page("/Index", new { area = "" });
        if (!ModelState.IsValid) { ReturnUrl = returnUrl; await LoadExternalProvidersAsync(); return Page(); }
        var result = await signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, true);
        if (result.Succeeded) return LocalRedirect(returnUrl!);
        if (result.RequiresTwoFactor) return RedirectToPage("./LoginWith2fa", new { returnUrl, rememberMe = Input.RememberMe });
        ModelState.AddModelError("", result.IsLockedOut ? "ログインに複数回失敗したため一時的にロックされています。" : "メールアドレスまたはパスワードが正しくないか、メール確認が完了していません。");
        ReturnUrl = returnUrl; await LoadExternalProvidersAsync(); return Page();
    }

    public async Task<IActionResult> OnPostExternalLoginAsync(string provider, string? returnUrl = null)
    {
        var providers = await signInManager.GetExternalAuthenticationSchemesAsync();
        if (!providers.Any(x => string.Equals(x.Name, provider, StringComparison.Ordinal))) return BadRequest();
        returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Page("/Index", new { area = "" });
        var redirectUrl = Url.Page("./ExternalLogin", "Callback", new { returnUrl, rememberMe = Input.RememberMe });
        var properties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(properties, provider);
    }

    private async Task LoadExternalProvidersAsync() =>
        ExternalProviders = (await signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
}
