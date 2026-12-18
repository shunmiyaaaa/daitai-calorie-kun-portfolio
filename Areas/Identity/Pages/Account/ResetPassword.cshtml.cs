using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace Calory.Areas.Identity.Pages.Account;

[EnableRateLimiting("password-reset")]
public class ResetPasswordModel(UserManager<IdentityUser> userManager) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required]
        [EmailAddress]
        [StringLength(254)]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "新しいパスワードを入力してください。")]
        [StringLength(128, MinimumLength = 8, ErrorMessage = "パスワードは8文字以上128文字以内で入力してください。")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [Required(ErrorMessage = "確認用のパスワードを入力してください。")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "パスワードが一致しません。")]
        public string ConfirmPassword { get; set; } = "";

        [Required]
        public string Code { get; set; } = "";
    }

    public IActionResult OnGet(string? code, string? email)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(email))
            return BadRequest("パスワード再設定用リンクが正しくありません。");

        try
        {
            Input = new InputModel
            {
                Email = email,
                Code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code))
            };
            return Page();
        }
        catch (FormatException)
        {
            return BadRequest("パスワード再設定用リンクが正しくありません。");
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var user = await userManager.FindByEmailAsync(Input.Email.Trim());
        if (user is null) return RedirectToPage("./ResetPasswordConfirmation");

        var result = await userManager.ResetPasswordAsync(user, Input.Code, Input.Password);
        if (result.Succeeded) return RedirectToPage("./ResetPasswordConfirmation");

        foreach (var error in result.Errors)
        {
            var message = error.Code == "InvalidToken"
                ? "再設定用リンクが無効か、期限切れです。もう一度メールを送信してください。"
                : error.Description;
            ModelState.AddModelError(string.Empty, message);
        }

        return Page();
    }
}
