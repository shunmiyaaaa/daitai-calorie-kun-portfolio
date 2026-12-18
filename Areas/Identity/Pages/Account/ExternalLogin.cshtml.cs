using System.ComponentModel.DataAnnotations;
using Calory.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Calory.Areas.Identity.Pages.Account;

[EnableRateLimiting("login")]
public class ExternalLoginModel(
    SignInManager<IdentityUser> signInManager,
    UserManager<IdentityUser> userManager,
    IUserRegistrationService registration) : PageModel
{
    [BindProperty, DataType(DataType.Password), StringLength(128)]
    public string Password { get; set; } = "";

    [BindProperty] public string? ReturnUrl { get; set; }
    [BindProperty] public bool RememberMe { get; set; }
    public string Email { get; private set; } = "";
    public bool RequiresPassword { get; private set; }

    public IActionResult OnGet() => RedirectToPage("./Login");

    public async Task<IActionResult> OnGetCallbackAsync(string? returnUrl = null, bool rememberMe = false, string? remoteError = null, CancellationToken ct = default)
    {
        ReturnUrl = LocalReturnUrl(returnUrl);
        RememberMe = rememberMe;
        if (!string.IsNullOrWhiteSpace(remoteError))
            return ErrorPage("Googleログインを完了できませんでした。もう一度お試しください。");

        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null)
            return ErrorPage("Googleログイン情報を確認できませんでした。もう一度お試しください。");

        var signInResult = await signInManager.ExternalLoginSignInAsync(
            info.LoginProvider, info.ProviderKey, isPersistent: RememberMe, bypassTwoFactor: false);
        if (signInResult.Succeeded) return LocalRedirect(ReturnUrl);
        if (signInResult.RequiresTwoFactor)
            return RedirectToPage("./LoginWith2fa", new { returnUrl = ReturnUrl, rememberMe = RememberMe });
        if (signInResult.IsLockedOut)
            return ErrorPage("アカウントは一時的にロックされています。時間をおいてもう一度お試しください。");

        if (!GoogleIdentityClaims.TryGetVerifiedEmail(info.Principal, out var email))
            return ErrorPage("Googleで確認済みのメールアドレスを取得できませんでした。");

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            Email = existingUser.Email ?? email;
            RequiresPassword = true;
            return Page();
        }

        var registrationResult = await registration.RegisterExternalAsync(email, info, ct);
        if (registrationResult.LimitReached)
            return ErrorPage("新規ユーザー登録数が上限に達しているため、Googleアカウントで登録できません。");
        if (!registrationResult.Succeeded)
            return ErrorPage("Googleアカウントでユーザーを登録できませんでした。もう一度お試しください。");

        signInResult = await signInManager.ExternalLoginSignInAsync(
            info.LoginProvider, info.ProviderKey, isPersistent: RememberMe, bypassTwoFactor: false);
        if (signInResult.Succeeded) return LocalRedirect(ReturnUrl);
        if (signInResult.RequiresTwoFactor)
            return RedirectToPage("./LoginWith2fa", new { returnUrl = ReturnUrl, rememberMe = RememberMe });
        return ErrorPage("Googleログインを完了できませんでした。もう一度お試しください。");
    }

    public async Task<IActionResult> OnPostLinkAsync(CancellationToken ct)
    {
        ReturnUrl = LocalReturnUrl(ReturnUrl);
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null || !GoogleIdentityClaims.TryGetVerifiedEmail(info.Principal, out var email))
            return ErrorPage("Googleログイン情報の有効期限が切れました。もう一度お試しください。");

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
            return ErrorPage("連携するアカウントを確認できませんでした。");

        Email = user.Email ?? email;
        RequiresPassword = true;
        if (string.IsNullOrEmpty(Password))
        {
            ModelState.AddModelError(nameof(Password), "現在のパスワードを入力してください。");
            return Page();
        }

        var passwordResult = await signInManager.CheckPasswordSignInAsync(user, Password, lockoutOnFailure: true);
        if (passwordResult.IsLockedOut)
        {
            ModelState.AddModelError("", "ログインに複数回失敗したため一時的にロックされています。");
            return Page();
        }
        if (!passwordResult.Succeeded)
        {
            ModelState.AddModelError("", "パスワードが正しくありません。");
            return Page();
        }

        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded) return ErrorPage("アカウント情報を更新できませんでした。");
        }

        var linkResult = await userManager.AddLoginAsync(user, info);
        if (!linkResult.Succeeded)
        {
            ModelState.AddModelError("", "Googleアカウントを連携できませんでした。既に別のアカウントへ連携されていないか確認してください。");
            return Page();
        }

        var signInResult = await signInManager.ExternalLoginSignInAsync(
            info.LoginProvider, info.ProviderKey, isPersistent: RememberMe, bypassTwoFactor: false);
        if (signInResult.Succeeded) return LocalRedirect(ReturnUrl);
        if (signInResult.RequiresTwoFactor)
            return RedirectToPage("./LoginWith2fa", new { returnUrl = ReturnUrl, rememberMe = RememberMe });
        return ErrorPage("Googleアカウントの連携後にログインを完了できませんでした。ログイン画面からもう一度お試しください。");
    }

    private string LocalReturnUrl(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Page("/Index", new { area = "" })!;

    private PageResult ErrorPage(string message)
    {
        RequiresPassword = false;
        ModelState.AddModelError("", message);
        return Page();
    }
}
