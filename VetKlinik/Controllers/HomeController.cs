using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _db;

        public HomeController(ApplicationDbContext db) => _db = db;

        // Ana sayfa: hizmetler, hekimler ve çalışma saatleri veritabanından gelir
        public async Task<IActionResult> Index()
        {
            ViewBag.Hizmetler = await _db.Hizmetler.AsNoTracking().OrderBy(h => h.Ad).ToListAsync();

            ViewBag.Hekimler = await _db.Veterinerler.AsNoTracking()
                .Include(v => v.Uzmanliklar)
                .OrderBy(v => v.AdSoyad)
                .ToListAsync();

            var saatler = await _db.CalismaSaatleri.AsNoTracking().ToListAsync();
            ViewBag.Saatler = saatler.OrderBy(s => ((int)s.Gun + 6) % 7).ToList();   // Pazartesi'den başlat

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // Hata kodlu sayfalar buraya yönlendirilir: /Home/Durum/404
        public IActionResult Durum(int id)
        {
            ViewBag.Kod = id;
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
