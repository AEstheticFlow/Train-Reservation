using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RailOpt.Application.Interfaces;
using RailOpt.Application.Options;
using RailOpt.Infrastructure.Data;
using RailOpt.Infrastructure.Identity;
using RailOpt.Infrastructure.Seeders;
using RailOpt.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.Configure<RailOptSettings>(builder.Configuration.GetSection(RailOptSettings.SectionName));
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection(SmtpSettings.SectionName));

builder.Services.AddDbContext<RailOptDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.CommandTimeout(120)));

builder.Services.AddScoped<IRailOptDbContext>(sp => sp.GetRequiredService<RailOptDbContext>());
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ITripBulkImportService, TripCsvBulkImportService>();
builder.Services.AddScoped<RailOpt.Application.Services.RailwayAdminService>();
builder.Services.AddScoped<RailOpt.Application.Services.TripSearchService>();
builder.Services.AddScoped<RailOpt.Application.Services.BookingService>();
builder.Services.AddScoped<RailOpt.Analysis.Benchmarking.SortingBenchmarkService>();
builder.Services.AddScoped<RailOpt.Analysis.Selection.QuickSelectAlgorithm>();
builder.Services.AddScoped<RailOpt.Analysis.Optimization.KnapsackSolver>();
builder.Services.AddScoped<RailOpt.Visualization.Services.RailwayVisualizationService>();

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
})
.AddEntityFrameworkStores<RailOptDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

if (app.Environment.IsDevelopment())
{
    await DbSeeder.SeedAsync(app.Services, app.Environment.IsDevelopment());
}

var importFlagIdx = Array.FindIndex(args, a => string.Equals(a, "--import-csv", StringComparison.OrdinalIgnoreCase));
if (importFlagIdx >= 0)
{
    if (importFlagIdx + 1 >= args.Length || string.IsNullOrWhiteSpace(args[importFlagIdx + 1]))
    {
        Console.Error.WriteLine("Usage: --import-csv <path-to-csv>");
        return;
    }

    var csvPath = Path.GetFullPath(args[importFlagIdx + 1]);
    using var scope = app.Services.CreateScope();
    var importer = scope.ServiceProvider.GetRequiredService<ITripBulkImportService>();
    Console.WriteLine($"Importing trips from {csvPath}...");
    var importResult = await importer.ImportTripsFromFileAsync(csvPath);
    Console.WriteLine($"Imported {importResult.TripsImported:N0} trips and {importResult.SchedulesImported:N0} schedules in {importResult.ElapsedSeconds:N2}s (skipped: {importResult.SkippedRows}).");
    return;
}

app.Run();
