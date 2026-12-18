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

[EnableRateLimiting("password-reset")]
public class ForgotPasswordModel(
    UserManager<IdentityUser> userManager,
    IAppEmailSender emailSender,
    ILogger<ForgotPasswordModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required(ErrorMessage = "メールアドレスを入力してください。")]
        [EmailAddress(ErrorMessage = "正しいメールアドレスを入力してください。")]
        [StringLength(254)]
        public string Email { get; set; } = "";
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) return Page();

        var user = await userManager.FindByEmailAsync(Input.Email.Trim());
        if (user is not null && user.EmailConfirmed)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var url = Url.Page(
                "./ResetPassword",
                pageHandler: null,
                values: new { email = user.Email, code },
                protocol: Request.Scheme)!;

            try
            {
                await emailSender.SendAsync(
                    user.Email!,
                    "大体カロリー計算くん｜パスワード再設定",
                    $"<p>パスワードを再設定するには、次のリンクを開いてください。</p><p><a href=\"{HtmlEncoder.Default.Encode(url)}\">パスワードを再設定する</a></p><p>この操作に心当たりがない場合は、このメールを破棄してください。</p>",
                    ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // アカウントの存在を画面から推測できないよう、利用者への応答は常に同じにする。
                logger.LogError(ex, "パスワード再設定メールの送信に失敗しました。");
            }
        }

        return RedirectToPage("./ForgotPasswordConfirmation");
    }
}
