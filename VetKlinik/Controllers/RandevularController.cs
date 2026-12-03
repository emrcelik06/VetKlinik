using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Hayvan sahibinin randevuları: /Randevular  ve  /Randevular/Al
[Authorize(Roles = DbSeeder.RolUye)]
public class RandevularController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly EvcilHayvanServisi _hayvan;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public RandevularController(RandevuServisi randevu, EvcilHayvanServisi hayvan,
                                ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _randevu = randevu;
        _hayvan = hayvan;
        _db = db;
        _userManager = userManager;
    }

    private string KullaniciId => _userManager.GetUserId(User)!;

    // GET /Randevular
    public async Task<IActionResult> Index() =>
        View(await _randevu.SahibinRandevulari(KullaniciId));

    // GET /Randevular/Al?hayvanId=1&hizmetId=2&tarih=2026-12-05
    // Form GET ile gönderilir; seçimler tamsa uygun saatler hesaplanır.
    public async Task<IActionResult> Al(int? hayvanId, int? hizmetId, DateOnly? tarih)
    {
        var vm = new RandevuAlVM
        {
            HayvanId = hayvanId,
            HizmetId = hizmetId,
            Tarih = tarih ?? DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
            Hayvanlar = await _hayvan.SahibinHayvanlari(KullaniciId),
            Hizmetler = await _db.Hizmetler.AsNoTracking().OrderBy(h => h.Ad).ToListAsync()
        };

        if (vm.SecimTamam && tarih is not null)
        {
            if (vm.Tarih < DateOnly.FromDateTime(DateTime.Today))
            {
                TempData["Hata"] = "Geçmiş bir tarih seçilemez.";
            }
            else
            {
                vm.SecilenHizmet = vm.Hizmetler.FirstOrDefault(h => h.Id == hizmetId);
                vm.Uygunluklar = await _randevu.UygunSaatler(hizmetId!.Value, vm.Tarih!.Value);
            }
        }
        return View(vm);
    }

    // POST /Randevular/Olustur  (uygun saat düğmesinden ya da elle girilen saatten)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Olustur(int hayvanId, int hizmetId, int veterinerId, DateOnly tarih, TimeOnly? saat)
    {
        if (saat is null)
        {
            TempData["Hata"] = "Lütfen bir saat seçiniz.";
            return RedirectToAction(nameof(Al), new { hayvanId, hizmetId, tarih = tarih.ToString("yyyy-MM-dd") });
        }

        var sonuc = await _randevu.Olustur(KullaniciId, hayvanId, hizmetId, veterinerId, tarih.ToDateTime(saat.Value));

        if (!sonuc.Basarili)
        {
            // Uygun değilse kullanıcı uyarılır ve aynı seçimlerle sayfaya geri döner
            TempData["Hata"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Al), new { hayvanId, hizmetId, tarih = tarih.ToString("yyyy-MM-dd") });
        }

        TempData["Basari"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index));
    }

    // POST /Randevular/Iptal/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        var sonuc = await _randevu.IptalEt(id, KullaniciId);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index));
    }
}
