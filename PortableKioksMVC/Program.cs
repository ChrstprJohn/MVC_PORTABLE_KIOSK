using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using PortableKiosk.Core.Data;
using PortableKiosk.Core.Data.Repositories;
using PortableKiosk.Core.Services;
using PortableKiosk.Web;

bool createAdmin = args is ["--create-admin"];
var builder = WebApplication.CreateBuilder(createAdmin ? [] : args);

builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".PortableKiosk.Mvc.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromHours(2);
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".PortableKiosk.Mvc.Staff";
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Denied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.EventsType = typeof(StaffCookieEvents);
    });
builder.Services.AddScoped<StaffCookieEvents>();
builder.Services.AddSingleton<DatabaseConnection>();
builder.Services.AddScoped<AnalyticsRepository>();
builder.Services.AddScoped<CategoryRepository>();
builder.Services.AddScoped<KioskSettingsRepository>();
builder.Services.AddScoped<OrderItemRepository>();
builder.Services.AddScoped<OrderRepository>();
builder.Services.AddScoped<PaymentRepository>();
builder.Services.AddScoped<PosRepository>();
builder.Services.AddScoped<ProductRepository>();
builder.Services.AddScoped<ProductVariantRepository>();
builder.Services.AddScoped<SizeRepository>();
builder.Services.AddScoped<StaffAccountRepository>();
builder.Services.AddScoped<WebsiteQrCodeRepository>();
builder.Services.AddScoped<AnalyticsDetailService>();
builder.Services.AddScoped<AnalyticsExcelExportService>();
builder.Services.AddScoped<AnalyticsService>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<KioskSettingsService>();
builder.Services.AddScoped<KitchenBoardService>();
builder.Services.AddScoped<OrderItemService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<PosService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<ProductVariantService>();
builder.Services.AddScoped<SizeService>();
builder.Services.AddScoped<StaffAccountService>();
builder.Services.AddScoped<WebsiteQrCodeService>();
builder.Services.AddScoped<PortableKioksMVC.Services.ProductImageStore>();
builder.Services.AddScoped<PortableKioksMVC.Services.OrderHistoryService>();

var app = builder.Build();

if (createAdmin)
{
    await using var scope = app.Services.CreateAsyncScope();
    return AdminBootstrap.Run(scope.ServiceProvider.GetRequiredService<StaffAccountService>(), app.Configuration);
}

app.UseExceptionHandler("/Account/Error");
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapLegacyLinks();
app.MapControllerRoute("default", "{controller=Kiosk}/{action=Index}/{id?}");
app.Run();
return 0;
