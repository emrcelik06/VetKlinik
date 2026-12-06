using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Controllers;

// Üyenin kişisel MCP anahtarını oluşturduğu sayfa: /McpAnahtar
[Authorize(Roles = DbSeeder.RolUye)]
public class McpAnahtarController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public McpAnahtarController(UserManager<ApplicationUser> userManager) => _userManager = userManager;

    // GET /McpAnahtar
    public async Task<IActionResult> Index()
    {
        var kullanici = await _userManager.GetUserAsync(User);
        ViewBag.Anahtar = kullanici?.McpAnahtari;
        ViewBag.McpAdresi = $"{Request.Scheme}://{Request.Host}/mcp";
        return View();
    }

    // POST /McpAnahtar/Olustur  → yeni anahtar üretir (eskisi geçersiz olur)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Olustur()
    {
        var kullanici = await _userManager.GetUserAsync(User);
        if (kullanici is null) return NotFound();

        // Tahmin edilemez, rastgele 32 baytlık anahtar (64 karakter hex)
        kullanici.McpAnahtari = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLower();
        await _userManager.UpdateAsync(kullanici);

        TempData["Basari"] = "Yeni MCP anahtarı oluşturuldu. Eski anahtar artık çalışmaz.";
        return RedirectToAction(nameof(Index));
    }

    // POST /McpAnahtar/Sil  → anahtarı iptal eder
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil()
    {
        var kullanici = await _userManager.GetUserAsync(User);
        if (kullanici is null) return NotFound();

        kullanici.McpAnahtari = null;
        await _userManager.UpdateAsync(kullanici);

        TempData["Basari"] = "MCP anahtarı iptal edildi.";
        return RedirectToAction(nameof(Index));
    }
}
