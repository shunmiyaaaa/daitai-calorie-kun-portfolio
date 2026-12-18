using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Calory.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace Calory.Areas.Identity.Pages.Account;

[EnableRateLimiting("registration")]
public class RegisterModel(IUserRegistrationService registration, UserManager<IdentityUser> userManager, IAppEmailSender emailSender) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public RegistrationAvailability Availability { get; private set; } = new(20, 0);
    public sealed class InputModel
    {
        [Required(ErrorMessage = "メールアドレスを入力してください。"), EmailAddress, StringLength(254)] public string Email { get; set; } = "";
        [Required(ErrorMessage = "パスワードを入力してください。"), DataType(DataType.Password), StringLength(128, MinimumLength = 8, ErrorMessage = "パスワードは8文字以上128文字以内で入力してください。")]
        public string Password { get; set; } = "";
        [Required, DataType(DataType.Password), StringLength(128), Compare(nameof(Password), ErrorMessage = "パスワードが一致しません。")] public string ConfirmPassword { get; set; } = "";
    }
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToPage("/Index", new { area = "" });
        Availability = await registration.GetAvailabilityAsync(ct); return Page();
    }
    public async Task<IActionResult> OnPostAsync(string? returnUrl = null, CancellationToken ct = default)
    {
        returnUrl ??= Url.Page("/Index", new { area = "" });
        if (!ModelState.IsValid) { Availability = await registration.GetAvailabilityAsync(ct); return Page(); }
        var result = await registration.RegisterAsync(Input.Email, Input.Password, false, ct);
        if (result.LimitReached) ModelState.AddModelError("", "新規ユーザー登録数が上限に達しています。");
        else if (!result.Succeeded) foreach (var error in result.Errors) ModelState.AddModelError("", error);
        else
        {
            var token = await userManager.GenerateEmailConfirmationTokenAsync(result.User!);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var url = Url.Page("./ConfirmEmail", null, new { userId = result.User!.Id, code = encodedToken }, Request.Scheme)!;
            try
            {
                await emailSender.SendAsync(result.User.Email!, "大体カロリー計算くん メール確認", $"<p>次のリンクからメールアドレスを確認してください。</p><p><a href=\"{HtmlEncoder.Default.Encode(url)}\">メールアドレスを確認する</a></p>", ct);
            }
            catch
            {
                await userManager.DeleteAsync(result.User);
                ModelState.AddModelError("", "確認メールを送信できませんでした。しばらくしてからもう一度お試しください。");
                Availability = await registration.GetAvailabilityAsync(ct); return Page();
            }
            TempData["Message"] = "確認メールを送信しました。メール内のリンクを開いて登録を完了してください。";
            return RedirectToPage("./Login", new { returnUrl });
        }
        Availability = await registration.GetAvailabilityAsync(ct); return Page();
    }
}
