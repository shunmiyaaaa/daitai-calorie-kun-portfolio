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
public class ResendConfirmationModel(UserManager<IdentityUser> userManager, IAppEmailSender emailSender) : PageModel
{
    [BindProperty, Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    public bool Sent { get; private set; }
    public async Task OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) return;
        var user = await userManager.FindByEmailAsync(Email.Trim());
        if (user is not null && !user.EmailConfirmed)
        {
            var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var url = Url.Page("./ConfirmEmail", null, new { userId = user.Id, code }, Request.Scheme)!;
            try { await emailSender.SendAsync(user.Email!, "大体カロリー計算くん メール確認", $"<p><a href=\"{HtmlEncoder.Default.Encode(url)}\">メールアドレスを確認する</a></p>", ct); }
            catch { ModelState.AddModelError("", "確認メールを送信できませんでした。しばらくしてからもう一度お試しください。"); return; }
        }
        Sent = true;
    }
}
