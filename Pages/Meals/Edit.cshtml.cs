using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Calory.Data;
using Calory.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Calory.Pages.Meals;

[Authorize]
public class EditModel(ApplicationDbContext db) : PageModel
{
    [BindProperty] public MealEditInput Input { get; set; } = new();
    public string OriginalText { get; private set; } = "";
    string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var entry = await FindOwnedEntryAsync(id);
        if (entry is null) return NotFound();
        MapToInput(entry);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Input.Items.Count == 0) ModelState.AddModelError("", "食品が1件以上必要です。");
        if (Input.Items.Count > 20) ModelState.AddModelError("", "食品は20件までです。");
        if (!Enum.IsDefined(Input.MealType)) ModelState.AddModelError("Input.MealType", "食事区分が不正です。");
        if (Input.MealDate < new DateOnly(1900, 1, 1) || Input.MealDate > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2))
            ModelState.AddModelError("Input.MealDate", "日付が範囲外です。");
        var entry = await FindOwnedEntryAsync(Input.Id);
        if (entry is null) return NotFound();
        OriginalText = entry.DisplayText;

        var postedIds = Input.Items.Select(x => x.Id).ToList();
        var existingIds = entry.Items.Select(x => x.Id).Order().ToList();
        if (postedIds.Count != postedIds.Distinct().Count() || !postedIds.Order().SequenceEqual(existingIds))
            ModelState.AddModelError("", "食品明細が変更されています。画面を再読み込みしてください。");
        if (!ModelState.IsValid) return Page();

        entry.MealDate = Input.MealDate;
        entry.MealType = Input.MealType;
        foreach (var item in entry.Items)
        {
            var posted = Input.Items.Single(x => x.Id == item.Id);
            item.FoodName = posted.FoodName.Trim();
            item.Amount = posted.Amount.Trim();
            item.Calories = posted.Calories;
            item.Protein = posted.Protein;
            item.Fat = posted.Fat;
            item.Carbohydrates = posted.Carbohydrates;
        }
        entry.RecalculateTotals();
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["Message"] = "食事の内容を更新しました。";
        return RedirectToPage("/Day", new { date = entry.MealDate.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> OnPostDeleteItemAsync(int id, int itemId)
    {
        var entry = await FindOwnedEntryAsync(id);
        if (entry is null) return NotFound();
        var item = entry.Items.SingleOrDefault(x => x.Id == itemId);
        if (item is null) return NotFound();
        var date = entry.MealDate;

        var deletesWholeEntry = entry.Items.Count == 1;
        if (deletesWholeEntry)
        {
            db.MealEntries.Remove(entry);
            TempData["Message"] = "最後の食品を削除したため、食事記録も削除しました。";
        }
        else
        {
            entry.Items.Remove(item);
            db.MealItems.Remove(item);
            entry.RecalculateTotals();
            entry.UpdatedAtUtc = DateTime.UtcNow;
            TempData["Message"] = $"「{item.FoodName}」を削除しました。";
        }
        await db.SaveChangesAsync();
        return deletesWholeEntry
            ? RedirectToPage("/Day", new { date = date.ToString("yyyy-MM-dd") })
            : RedirectToPage("/Meals/Edit", new { id = entry.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var entry = await db.MealEntries.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);
        if (entry is null) return NotFound();
        var date = entry.MealDate;
        db.MealEntries.Remove(entry);
        await db.SaveChangesAsync();
        TempData["Message"] = "食事記録を削除しました。";
        return RedirectToPage("/Day", new { date = date.ToString("yyyy-MM-dd") });
    }

    Task<MealEntry?> FindOwnedEntryAsync(int id) => db.MealEntries.Include(x => x.Items)
        .SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId);

    void MapToInput(MealEntry entry)
    {
        OriginalText = entry.DisplayText;
        Input = new MealEditInput
        {
            Id = entry.Id, MealDate = entry.MealDate, MealType = entry.MealType,
            Items = entry.Items.OrderBy(x => x.Id).Select(x => new MealItemInput
            {
                Id = x.Id, FoodName = x.FoodName, Amount = x.Amount, Calories = x.Calories,
                Protein = x.Protein, Fat = x.Fat, Carbohydrates = x.Carbohydrates
            }).ToList()
        };
    }

    public sealed class MealEditInput
    {
        public int Id { get; set; }
        public DateOnly MealDate { get; set; }
        public MealType MealType { get; set; }
        public List<MealItemInput> Items { get; set; } = [];
    }

    public sealed class MealItemInput
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "食品名を入力してください。"), StringLength(200)] public string FoodName { get; set; } = "";
        [Required(ErrorMessage = "量を入力してください。"), StringLength(100)] public string Amount { get; set; } = "";
        [Range(0, 10000, ErrorMessage = "カロリーは0〜10000で入力してください。")] public int Calories { get; set; }
        [Range(typeof(decimal), "0", "1000", ErrorMessage = "Pは0〜1000で入力してください。")] public decimal Protein { get; set; }
        [Range(typeof(decimal), "0", "1000", ErrorMessage = "Fは0〜1000で入力してください。")] public decimal Fat { get; set; }
        [Range(typeof(decimal), "0", "2000", ErrorMessage = "Cは0〜2000で入力してください。")] public decimal Carbohydrates { get; set; }
    }
}
