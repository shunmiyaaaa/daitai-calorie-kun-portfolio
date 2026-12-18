using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Calory.Pages.Admin.Users;

[Authorize(Policy = "MasterOnly")]
public class CreateModel(IUserRegistrationService registration, IAdminAuditService audit) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required(ErrorMessage = "メールアドレスを入力してください。"), EmailAddress(ErrorMessage = "メールアドレスの形式を確認してください。"), StringLength(254)]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "初期パスワードを入力してください。"), DataType(DataType.Password), StringLength(128, MinimumLength = 8, ErrorMessage = "パスワードは8文字以上128文字以内で入力してください。")]
        public string Password { get; set; } = "";
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var result = await registration.RegisterAsync(Input.Email, Input.Password, emailConfirmed: true);
        if (result.LimitReached)
        {
            ModelState.AddModelError("", "新規ユーザー登録数が上限に達しています。先に登録上限を変更してください。");
            return Page();
        }
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error);
            return Page();
        }

        await audit.WriteAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, "UserCreated", result.User!.Id);
        TempData["Message"] = "ユーザーを作成しました。";
        return RedirectToPage("./Index");
    }
}
