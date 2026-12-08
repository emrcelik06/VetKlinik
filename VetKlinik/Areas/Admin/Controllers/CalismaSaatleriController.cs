using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Areas.Admin.Controllers;

// Kliniğin haftalık çalışma saatleri: /Admin/CalismaSaatleri
// 7 gün tek formda listelenir; admin açılış/kapanış saatini veya "kapalı" bilgisini değiştirir.
[Area("Admin")]
[Authorize(Roles = DbSeeder.RolAdmin)]
public class CalismaSaatleriController : Controller
{
    private readonly ApplicationDbContext _db;

    public CalismaSaatleriController(ApplicationDbContext db) => _db = db;

    // GET /Admin/CalismaSaatleri
    public async Task<IActionResult> Index()
    {
        var saatler = await _db.CalismaSaatleri.AsNoTracking().ToListAsync();
        return View(PazartesidenBaslat(saatler));
    }

    // POST /Admin/CalismaSaatleri
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(List<CalismaSaati> saatler)
    {
        // Sunucu tarafı doğrulama: açık olan günde açılış kapanıştan önce olmalı
        for (int i = 0; i < saatler.Count; i++)
        {
            var s = saatler[i];
            if (!s.KapaliMi && s.Acilis >= s.Kapanis)
                ModelState.AddModelError($"[{i}].Kapanis", "Kapanış saati açılış saatinden sonra olmalı.");
        }
        if (!ModelState.IsValid)
            return View(PazartesidenBaslat(saatler));

        // Veritabanındaki kayıtları formdan gelen değerlerle güncelle
        var kayitlar = await _db.CalismaSaatleri.ToListAsync();
        foreach (var kayit in kayitlar)
        {
            var gelen = saatler.FirstOrDefault(s => s.Id == kayit.Id);
            if (gelen is null) continue;

            kayit.KapaliMi = gelen.KapaliMi;
            kayit.Acilis = gelen.KapaliMi ? default : gelen.Acilis;     // kapalı günün saati 00:00 tutulur
            kayit.Kapanis = gelen.KapaliMi ? default : gelen.Kapanis;
        }
        await _db.SaveChangesAsync();

        TempData["Basari"] = "Çalışma saatleri kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    // DayOfWeek'te Pazar = 0 olduğu için listeyi Pazartesi'den başlatıyoruz
    private static List<CalismaSaati> PazartesidenBaslat(List<CalismaSaati> saatler) =>
        saatler.OrderBy(s => ((int)s.Gun + 6) % 7).ToList();
}
