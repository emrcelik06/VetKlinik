using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Areas.Admin.Controllers;

// [Area] → URL'ler /Admin/... ile başlar
// [Authorize(Roles = "Admin")] → Admin rolü olmayan herkes Access Denied alır
[Area("Admin")]
[Authorize(Roles = DbSeeder.RolAdmin)]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // GET /Admin
    public async Task<IActionResult> Index()
    {
        ViewBag.HizmetSayisi = await _db.Hizmetler.CountAsync();
        ViewBag.VeterinerSayisi = await _db.Veterinerler.CountAsync();
        ViewBag.HayvanSayisi = await _db.EvcilHayvanlar.CountAsync();
        ViewBag.BekleyenRandevu = await _db.Randevular.CountAsync(r => r.Durum == RandevuDurum.Bekliyor);
        ViewBag.UyeSayisi = (await _userManager.GetUsersInRoleAsync(DbSeeder.RolUye)).Count;
        return View();
    }
}
