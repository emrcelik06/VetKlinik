using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Areas.Admin.Controllers;

// Veteriner CRUD: /Admin/Veterinerler
// Uzmanlık ve hizmet seçimi (çoka-çok), haftalık müsaitlik ve isteğe bağlı giriş hesabı
[Area("Admin")]
[Authorize(Roles = DbSeeder.RolAdmin)]
public class VeterinerlerController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinerlerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // ---------------- READ ----------------
    public async Task<IActionResult> Index()
    {
        var liste = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .Include(v => v.Kullanici)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();
        return View(liste);
    }

    // ---------------- CREATE ----------------
    public async Task<IActionResult> Create()
    {
        var vm = new VeterinerFormVM();
        var klinik = await KlinikSaatleri();
        // Varsayılan: klinik açık olan günlerde, klinik saatleriyle müsait
        foreach (var gun in VeterinerFormVM.GunSirasi)
        {
            var k = klinik[gun];
            vm.Gunler.Add(new GunMusaitlikVM
            {
                Gun = gun,
                Aktif = !k.KapaliMi && gun != DayOfWeek.Saturday,
                Baslangic = k.KapaliMi ? new(9, 0) : k.Acilis,
                Bitis = k.KapaliMi ? new(17, 0) : k.Kapanis
            });
        }
        await ListeleriDoldur(vm);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinerFormVM vm)
    {
        await Dogrula(vm, yeniKayit: true);
        if (!ModelState.IsValid)
        {
            await ListeleriDoldur(vm);
            return View(vm);
        }

        var vet = new Veteriner { AdSoyad = vm.AdSoyad.Trim(), Unvan = vm.Unvan?.Trim() };
        await IliskileriUygula(vet, vm);

        // E-posta girildiyse veterinere "Veteriner" rolünde bir giriş hesabı aç
        if (!string.IsNullOrWhiteSpace(vm.Email))
        {
            var hesap = await HesapOlustur(vm);
            if (hesap is null)
            {
                await ListeleriDoldur(vm);
                return View(vm);
            }
            vet.KullaniciId = hesap.Id;
        }

        _db.Veterinerler.Add(vet);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{vet.AdSoyad} eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- UPDATE ----------------
    public async Task<IActionResult> Edit(int id)
    {
        var vet = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        var vm = new VeterinerFormVM
        {
            Id = vet.Id,
            AdSoyad = vet.AdSoyad,
            Unvan = vet.Unvan,
            MevcutEmail = vet.Kullanici?.Email,
            SeciliUzmanlikIdleri = vet.Uzmanliklar.Select(u => u.Id).ToList(),
            SeciliHizmetIdleri = vet.Hizmetler.Select(h => h.Id).ToList()
        };
        foreach (var gun in VeterinerFormVM.GunSirasi)
        {
            var m = vet.Musaitlikler.Where(x => x.Gun == gun).OrderBy(x => x.Baslangic).FirstOrDefault();
            vm.Gunler.Add(m is null
                ? new GunMusaitlikVM { Gun = gun, Aktif = false }
                : new GunMusaitlikVM { Gun = gun, Aktif = true, Baslangic = m.Baslangic, Bitis = m.Bitis });
        }
        await ListeleriDoldur(vm);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinerFormVM vm)
    {
        if (id != vm.Id) return BadRequest();

        var vet = await _db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        vm.MevcutEmail = vet.Kullanici?.Email;
        await Dogrula(vm, yeniKayit: vet.KullaniciId is null);
        if (!ModelState.IsValid)
        {
            await ListeleriDoldur(vm);
            return View(vm);
        }

        vet.AdSoyad = vm.AdSoyad.Trim();
        vet.Unvan = vm.Unvan?.Trim();
        await IliskileriUygula(vet, vm);

        // Hesabı olmayan veterinere sonradan hesap açılabilir
        if (vet.KullaniciId is null && !string.IsNullOrWhiteSpace(vm.Email))
        {
            var hesap = await HesapOlustur(vm);
            if (hesap is null)
            {
                await ListeleriDoldur(vm);
                return View(vm);
            }
            vet.KullaniciId = hesap.Id;
        }
        // Hesabı olan veterinerin ad soyadı hesaba da yansısın
        else if (vet.Kullanici is not null)
        {
            vet.Kullanici.AdSoyad = vet.AdSoyad;
        }

        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{vet.AdSoyad} güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- DELETE ----------------
    public async Task<IActionResult> Delete(int id)
    {
        var vet = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(vet);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var vet = await _db.Veterinerler.FindAsync(id);
        if (vet is null) return NotFound();

        // İş kuralı: randevusu olan hekim silinemez (geçmiş kayıtlar korunur)
        if (await _db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = $"{vet.AdSoyad} adına randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        var kullaniciId = vet.KullaniciId;
        _db.Veterinerler.Remove(vet);   // müsaitlik ve uzmanlık/hizmet bağlantıları da silinir (cascade)
        await _db.SaveChangesAsync();

        // Bağlı giriş hesabını da kaldır
        if (kullaniciId is not null)
        {
            var hesap = await _userManager.FindByIdAsync(kullaniciId);
            if (hesap is not null) await _userManager.DeleteAsync(hesap);
        }

        TempData["Basari"] = $"{vet.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // =================================================================
    // Yardımcı metotlar
    // =================================================================

    private async Task<Dictionary<DayOfWeek, CalismaSaati>> KlinikSaatleri() =>
        await _db.CalismaSaatleri.AsNoTracking().ToDictionaryAsync(c => c.Gun);

    private async Task ListeleriDoldur(VeterinerFormVM vm)
    {
        vm.TumUzmanliklar = await _db.Uzmanliklar.AsNoTracking().OrderBy(u => u.Ad).ToListAsync();
        vm.TumHizmetler = await _db.Hizmetler.AsNoTracking().OrderBy(h => h.Ad).ToListAsync();
    }

    // Sunucu tarafı iş kuralları (DataAnnotations'ın yakalayamadıkları)
    private async Task Dogrula(VeterinerFormVM vm, bool yeniKayit)
    {
        if (vm.SeciliHizmetIdleri.Count == 0)
            ModelState.AddModelError(nameof(vm.SeciliHizmetIdleri), "En az bir hizmet seçiniz.");

        // Hesap bilgileri
        if (yeniKayit && !string.IsNullOrWhiteSpace(vm.Email))
        {
            if (string.IsNullOrWhiteSpace(vm.Sifre))
                ModelState.AddModelError(nameof(vm.Sifre), "Hesap açmak için şifre giriniz.");
            if (await _userManager.FindByEmailAsync(vm.Email) is not null)
                ModelState.AddModelError(nameof(vm.Email), "Bu e-posta ile kayıtlı bir kullanıcı zaten var.");
        }

        // Müsaitlik: bitiş > başlangıç ve klinik çalışma saatleri içinde
        var klinik = await KlinikSaatleri();
        if (!vm.Gunler.Any(g => g.Aktif))
            ModelState.AddModelError(nameof(vm.Gunler), "En az bir gün müsaitlik tanımlayınız.");

        for (int i = 0; i < vm.Gunler.Count; i++)
        {
            var g = vm.Gunler[i];
            if (!g.Aktif) continue;

            var alan = $"Gunler[{i}].Bitis";
            var gunAdi = VeterinerFormVM.GunAdi(g.Gun);
            var k = klinik[g.Gun];

            if (g.Bitis <= g.Baslangic)
                ModelState.AddModelError(alan, $"{gunAdi}: bitiş saati başlangıçtan sonra olmalı.");
            else if (k.KapaliMi)
                ModelState.AddModelError(alan, $"{gunAdi}: klinik bu gün kapalı.");
            else if (g.Baslangic < k.Acilis || g.Bitis > k.Kapanis)
                ModelState.AddModelError(alan,
                    $"{gunAdi}: klinik çalışma saatleri ({k.Acilis:HH\\:mm}–{k.Kapanis:HH\\:mm}) dışında.");
        }
    }

    // Formdaki seçimleri entity'ye uygular (Create ve Edit ortak)
    private async Task IliskileriUygula(Veteriner vet, VeterinerFormVM vm)
    {
        var uzmanliklar = await _db.Uzmanliklar.Where(u => vm.SeciliUzmanlikIdleri.Contains(u.Id)).ToListAsync();
        var hizmetler = await _db.Hizmetler.Where(h => vm.SeciliHizmetIdleri.Contains(h.Id)).ToListAsync();

        vet.Uzmanliklar.Clear();
        foreach (var u in uzmanliklar) vet.Uzmanliklar.Add(u);

        vet.Hizmetler.Clear();
        foreach (var h in hizmetler) vet.Hizmetler.Add(h);

        // Müsaitlikleri baştan yaz
        _db.VeterinerMusaitlikleri.RemoveRange(vet.Musaitlikler);
        vet.Musaitlikler.Clear();
        foreach (var g in vm.Gunler.Where(g => g.Aktif))
            vet.Musaitlikler.Add(new VeterinerMusaitlik { Gun = g.Gun, Baslangic = g.Baslangic, Bitis = g.Bitis });
    }

    // "Veteriner" rolünde giriş hesabı oluşturur; hata olursa ModelState'e yazar ve null döner
    private async Task<ApplicationUser?> HesapOlustur(VeterinerFormVM vm)
    {
        var hesap = new ApplicationUser
        {
            UserName = vm.Email!.Trim(),
            Email = vm.Email.Trim(),
            EmailConfirmed = true,
            AdSoyad = vm.AdSoyad.Trim()
        };
        var sonuc = await _userManager.CreateAsync(hesap, vm.Sifre!);
        if (!sonuc.Succeeded)
        {
            foreach (var e in sonuc.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return null;
        }
        await _userManager.AddToRoleAsync(hesap, DbSeeder.RolVeteriner);
        return hesap;
    }
}
