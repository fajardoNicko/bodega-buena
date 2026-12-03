using BodegaBuena.Data;
using BodegaBuena.Infrastructure;
using BodegaBuena.Services;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

var options = builder.Configuration.GetSection("Shop").Get<ShopOptions>() ?? new ShopOptions();
var dbPath = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Database:Path"] ?? "App_Data/bodega_buena.db");

var db = new BodegaDb(dbPath);
db.EnsureCreated(
    builder.Configuration["Admin:Username"] ?? "admin",
    builder.Configuration["Admin:DefaultPassword"] ?? "Handaan@2026");

builder.Services.AddSingleton(options);
builder.Services.AddSingleton(db);
builder.Services.AddSingleton(sp => new ShopService(db, options.PaymentMethods));
builder.Services.AddSingleton<AdminAuth>();
builder.Services.AddScoped<CartSession>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = ".BodegaBuena.Admin";
        o.LoginPath = "/admin/login";
        o.LogoutPath = "/admin/logout";
        o.AccessDeniedPath = "/admin/login";
        o.SlidingExpiration = true;
        o.ExpireTimeSpan = TimeSpan.FromHours(4);
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o =>
{
    o.Cookie.Name = ".BodegaBuena.Cart";
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;
    o.IdleTimeout = TimeSpan.FromHours(8);
});
builder.Services.AddControllersWithViews(o => o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Logger.LogInformation("Bodega Buena database: {Path}", db.DatabasePath);
app.Run();

public partial class Program { }
