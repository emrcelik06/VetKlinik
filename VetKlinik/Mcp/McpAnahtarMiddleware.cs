using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Mcp;

// MCP ucunun yetkilendirmesi.
// Yapay zekâ asistanı tarayıcı gibi cookie ile giriş yapamaz; bu yüzden her istekte
//     Authorization: Bearer <kişisel MCP anahtarı>
// başlığını gönderir. Bu middleware anahtardan kullanıcıyı bulur ve isteği o kullanıcı
// olarak işaretler. Araçlar da "giriş yapan kullanıcı"nın verisiyle çalışır.
public class McpAnahtarMiddleware
{
    private readonly RequestDelegate _next;

    public McpAnahtarMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context,
                                  UserManager<ApplicationUser> userManager,
                                  SignInManager<ApplicationUser> signInManager)
    {
        // Sadece /mcp adresine gelen istekleri kontrol et, diğerlerine dokunma
        if (!context.Request.Path.StartsWithSegments("/mcp"))
        {
            await _next(context);
            return;
        }

        // 1) Başlıktan anahtarı oku: "Bearer abc123..."
        var baslik = context.Request.Headers.Authorization.ToString();
        var anahtar = baslik.StartsWith("Bearer ") ? baslik.Substring(7).Trim() : "";

        // 2) Anahtara sahip kullanıcıyı bul
        ApplicationUser? kullanici = null;
        if (anahtar != "")
            kullanici = await userManager.Users.FirstOrDefaultAsync(u => u.McpAnahtari == anahtar);

        if (kullanici is null)
        {
            context.Response.StatusCode = 401;   // Unauthorized
            context.Response.ContentType = "text/plain; charset=utf-8";   // Türkçe karakterler bozulmasın
            await context.Response.WriteAsync("Geçerli bir MCP anahtarı gerekli (Authorization: Bearer ...).");
            return;
        }

        // 3) Araçlar hayvan sahibine yönelik olduğu için sadece "Uye" rolü
        if (!await userManager.IsInRoleAsync(kullanici, DbSeeder.RolUye))
        {
            context.Response.StatusCode = 403;   // Forbidden
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync("MCP araçları sadece üye (hayvan sahibi) hesapları içindir.");
            return;
        }

        // 4) İsteği bu kullanıcı adına işaretle (User.Identity, roller vb.)
        context.User = await signInManager.CreateUserPrincipalAsync(kullanici);

        await _next(context);
    }
}
