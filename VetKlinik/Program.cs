using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Mcp;
using VetKlinik.Models;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------
// Veritabanı: bağlantı dizesi User Secrets'tan gelir (repo'ya girmez)
// ---------------------------------------------------------------
var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "DefaultConnection bulunamadı. Projeye sağ tık → Manage User Secrets ile ekleyin.");

builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseNpgsql(connStr));

// ---------------------------------------------------------------
// Kimlik (Identity) + roller
// ---------------------------------------------------------------
builder.Services
    .AddDefaultIdentity<ApplicationUser>(o =>
    {
        o.SignIn.RequireConfirmedAccount = false;
        // Ödev gereği admin şifresi "sau" (3 karakter) → şifre kuralları gevşetildi
        o.Password.RequiredLength = 3;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<TurkceIdentityHatalari>(); // Identity hata mesajları Türkçe

builder.Services.AddControllersWithViews(o =>
{
    // Model binding'in İngilizce varsayılan hata mesajlarını Türkçeleştir
    var m = o.ModelBindingMessageProvider;
    m.SetValueMustBeANumberAccessor(alan => $"{alan} alanına geçerli bir sayı giriniz.");
    m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}', {alan} için geçerli bir değer değil.");
    m.SetValueMustNotBeNullAccessor(alan => $"{alan} alanı zorunludur.");
    m.SetMissingBindRequiredValueAccessor(alan => $"{alan} alanı zorunludur.");
})
// API cevaplarında Türkçe karakterler (ı, ş, ğ...) kaçış kodu olmadan okunur görünsün
.AddJsonOptions(o => o.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All));
builder.Services.AddRazorPages(); // Identity'nin Login/Register sayfaları Razor Pages'tir

// API isteklerinde giriş yapılmamışsa login sayfasına yönlendirmek yerine 401/403 dönülsün
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = 401;   // Unauthorized
        else ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) ctx.Response.StatusCode = 403;   // Forbidden
        else ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// ---------------------------------------------------------------
// Servis katmanı: iş kuralları burada tek yerde yazılır.
// MVC controller'ları, REST API ve MCP araçları aynı servisleri kullanır.
// ---------------------------------------------------------------
builder.Services.AddScoped<EvcilHayvanServisi>();
builder.Services.AddScoped<RandevuServisi>();

// ---------------------------------------------------------------
// MCP sunucusu: yapay zekâ asistanları /mcp adresinden araçlarımızı çağırabilir
//   Stateless = true → her istek bağımsızdır, giriş yapan kullanıcı her istekte anahtardan bulunur
// ---------------------------------------------------------------
builder.Services.AddHttpContextAccessor();
builder.Services
    .AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<VetKlinikMcpAraclari>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// ---------------------------------------------------------------
// Kültür: uygulama her bilgisayarda Türkçe çalışsın
// (ondalık ayırıcı virgül: 750,50 ; tarih: 29.11.2026)
// ---------------------------------------------------------------
// Hata kodlu sayfalar (404, 403...) için sitenin kendi Türkçe sayfası gösterilsin.
// API ve MCP istekleri hariç: onlar JSON/düz metin cevabını olduğu gibi döner.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/mcp"),
    dal => dal.UseStatusCodePagesWithReExecute("/Home/Durum/{0}"));

var tr = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(tr),
    SupportedCultures = new[] { tr },
    SupportedUICultures = new[] { tr }
});

// http → https yönlendirmesi. /mcp hariç: yerel MCP istemcileri (Node.js tabanlı Inspector)
// geliştirme sertifikasına güvenmediği için testte http://localhost:5102/mcp kullanılır.
app.UseWhen(ctx => !ctx.Request.Path.StartsWithSegments("/mcp"), dal => dal.UseHttpsRedirection());
// Çalışma anında yüklenen dosyalar (hayvan fotoğrafları, wwwroot/uploads) için.
// MapStaticAssets sadece derleme anında var olan dosyaları sunar.
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication(); // önce "kimsin?"
app.UseAuthorization();  // sonra "buna yetkin var mı?"
app.UseMiddleware<McpAnahtarMiddleware>(); // /mcp istekleri için kişisel anahtar kontrolü

app.MapStaticAssets();

// Admin paneli için area rotası (ileride: Areas/Admin)
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages().WithStaticAssets();

// MCP ucu: /mcp adresindeki istekler VetKlinikMcpAraclari'ndaki araçlara gider
app.MapMcp("/mcp");

// Roller ve admin hesabı yoksa oluştur
await DbSeeder.SeedAsync(app.Services);

app.Run();
