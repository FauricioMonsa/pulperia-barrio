using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Hubs;
using PulperiaBarrio.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var culture = new CultureInfo("es-CR");
    options.DefaultRequestCulture = new RequestCulture(culture);
    options.SupportedCultures = [culture];
    options.SupportedUICultures = [culture];
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' was not found.");
builder.Services.AddDbContext<PulperiaBarrioContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddSingleton<EstadoCancelacion>();
builder.Services.AddHostedService<CancelacionReservasService>();
builder.Services.Configure<CircuitoOptions>(builder.Configuration.GetSection("Circuito"));
builder.Services.AddSingleton<CircuitosSucursalesService>();
builder.Services.AddHostedService<MonitorSucursalesService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();
app.MapHub<SucursalesHub>("/hubs/sucursales");


app.Run();
