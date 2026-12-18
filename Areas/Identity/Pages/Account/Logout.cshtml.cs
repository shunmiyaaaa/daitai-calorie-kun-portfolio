using Microsoft.AspNetCore.Identity; using Microsoft.AspNetCore.Mvc; using Microsoft.AspNetCore.Mvc.RazorPages;
namespace Calory.Areas.Identity.Pages.Account;
public class LogoutModel(SignInManager<IdentityUser> signInManager):PageModel { public async Task<IActionResult> OnPostAsync(string? returnUrl=null){await signInManager.SignOutAsync();return LocalRedirect(returnUrl??Url.Page("/Index",new{area=""})!);} }
