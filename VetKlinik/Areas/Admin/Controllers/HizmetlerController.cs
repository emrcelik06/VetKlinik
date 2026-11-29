using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Areas.Admin.Controllers;

// Hizmet CRUD: /Admin/Hizmetler
[Area("Admin")]
[Authorize(Roles = DbSeeder.RolAdmin)]
public class HizmetlerController : Controller
{
    private readonly ApplicationDbContext _db;

    public HizmetlerController(ApplicationDbContext db) => _db = db;

    // ---------------- READ ----------------
    // GET /Admin/Hizmetler
    public async Task<IActionResult> Index()
    {
        var hizmetler = await _db.Hizmetler
            .AsNoTracking()                 // sadece okuma → EF değişiklik takibi yapmasın
            .OrderBy(h => h.Ad)
            .ToListAsync();
        return View(hizmetler);
    }

    // ---------------- CREATE ----------------
    // GET /Admin/Hizmetler/Create
    public IActionResult Create() => View(new Hizmet { SureDakika = 30 });

    // POST /Admin/Hizmetler/Create
    [HttpPost]
    [ValidateAntiForgeryToken]   // CSRF saldırılarına karşı form token kontrolü
    public async Task<IActionResult> Create([Bind("Ad,SureDakika,Ucret,Aciklama")] Hizmet hizmet)
    {
        await AyniIsimKontrolu(hizmet);
        if (!ModelState.IsValid)
            return View(hizmet);      // sunucu tarafı doğrulama başarısız → formu hatalarla geri göster

        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- UPDATE ----------------
    // GET /Admin/Hizmetler/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var hizmet = await _db.Hizmetler.FindAsync(id);
        return hizmet is null ? NotFound() : View(hizmet);
    }

    // POST /Admin/Hizmetler/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Ad,SureDakika,Ucret,Aciklama")] Hizmet hizmet)
    {
        if (id != hizmet.Id) return BadRequest();

        await AyniIsimKontrolu(hizmet);
        if (!ModelState.IsValid)
            return View(hizmet);

        var mevcut = await _db.Hizmetler.FindAsync(id);
        if (mevcut is null) return NotFound();

        // Sadece formdaki alanları güncelle
        mevcut.Ad = hizmet.Ad;
        mevcut.SureDakika = hizmet.SureDakika;
        mevcut.Ucret = hizmet.Ucret;
        mevcut.Aciklama = hizmet.Aciklama;

        await _db.SaveChangesAsync();
        TempData["Basari"] = $"\"{mevcut.Ad}\" hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- DELETE ----------------
    // GET /Admin/Hizmetler/Delete/5  → onay sayfası
    public async Task<IActionResult> Delete(int id)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null) return NotFound();

        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.HizmetId == id);
        return View(hizmet);
    }

    // POST /Admin/Hizmetler/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hizmet = await _db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();

        // İş kuralı: randevularda kullanılmış bir hizmet silinemez
        // (geçmiş randevu kayıtları ve ciro raporu bozulmasın)
        if (await _db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = $"\"{hizmet.Ad}\" hizmetine ait randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        _db.Hizmetler.Remove(hizmet);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }

    // Aynı isimde ikinci bir hizmet eklenmesin (büyük/küçük harf duyarsız)
    private async Task AyniIsimKontrolu(Hizmet hizmet)
    {
        if (string.IsNullOrWhiteSpace(hizmet.Ad)) return;
        var ad = hizmet.Ad.Trim().ToLower();
        var varMi = await _db.Hizmetler.AnyAsync(h => h.Id != hizmet.Id && h.Ad.ToLower() == ad);
        if (varMi)
            ModelState.AddModelError(nameof(Hizmet.Ad), "Bu isimde bir hizmet zaten var.");
    }
}
