using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QRCoder;

namespace Calory.Areas.Identity.Pages.Account;
[Authorize]
public class TwoFactorModel(UserManager<IdentityUser> userManager, SignInManager<IdentityUser> signInManager, UrlEncoder encoder) : PageModel
{
    [BindProperty, Required, StringLength(20)] public string Code { get; set; } = "";
    public string SharedKey { get; private set; } = "";
    public string AuthenticatorUri { get; private set; } = "";
    public string QrCodeDataUri { get; private set; } = "";
    public bool IsEnabled { get; private set; }
    public string[] RecoveryCodes { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync() { await LoadAsync(); return Page(); }
    public async Task<IActionResult> OnPostAsync()
    {
        var user = await userManager.GetUserAsync(User); if (user is null) return NotFound();
        if (!ModelState.IsValid) { await LoadAsync(); return Page(); }
        var valid = await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, Code.Replace(" ", "").Replace("-", ""));
        if (!valid) { ModelState.AddModelError("", "認証コードが正しくありません。"); await LoadAsync(); return Page(); }
        var enableResult = await userManager.SetTwoFactorEnabledAsync(user, true);
        if (!enableResult.Succeeded)
        {
            ModelState.AddModelError("", "2段階認証を有効にできませんでした。もう一度お試しください。");
            await LoadAsync();
            return Page();
        }
        RecoveryCodes = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))?.ToArray() ?? [];
        await signInManager.RefreshSignInAsync(user);
        IsEnabled = true; await LoadKeyAsync(user); return Page();
    }
    async Task LoadAsync()
    {
        var user = await userManager.GetUserAsync(User); if (user is null) return;
        IsEnabled = await userManager.GetTwoFactorEnabledAsync(user); await LoadKeyAsync(user);
    }
    async Task LoadKeyAsync(IdentityUser user)
    {
        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            var resetResult = await userManager.ResetAuthenticatorKeyAsync(user);
            if (!resetResult.Succeeded)
                throw new InvalidOperationException("認証アプリ用のキーを作成できませんでした。");
            await signInManager.RefreshSignInAsync(user);
            key = await userManager.GetAuthenticatorKeyAsync(user);
        }
        SharedKey = string.Join(" ", key!.ToLowerInvariant().Chunk(4).Select(x => new string(x)));
        AuthenticatorUri = $"otpauth://totp/{encoder.Encode("大体カロリー計算くん")}:{encoder.Encode(user.Email!)}?secret={key}&issuer={encoder.Encode("大体カロリー計算くん")}&digits=6";
        using var qrCodeData = QRCodeGenerator.GenerateQrCode(AuthenticatorUri, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        QrCodeDataUri = $"data:image/png;base64,{Convert.ToBase64String(qrCode.GetGraphic(8))}";
    }
}
