using System.Text;
using Calory.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace Calory.Areas.Identity.Pages.Account;

public class ConfirmEmailModel(UserManager<IdentityUser> userManager, IUserRegistrationService registration) : PageModel
{
    public string Message { get; private set; } = "メールアドレスを確認できませんでした。";

    public async Task OnGetAsync(string? userId, string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code)) return;

        var user = await userManager.FindByIdAsync(userId);
        if (user is null) return;

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return;
        }

        var result = await registration.ConfirmEmailAsync(user, token, ct);
        Message = result.LimitReached
            ? "登録上限に達したため登録を完了できませんでした。"
            : result.Succeeded
                ? "メールアドレスを確認しました。ログインしてください。"
                : "確認リンクが無効か期限切れです。";
    }
}
