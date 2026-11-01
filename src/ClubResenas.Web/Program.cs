using ClubResenas.Application;
using ClubResenas.Application.Common;
using ClubResenas.Infrastructure;
using ClubResenas.Infrastructure.Persistence;
using ClubResenas.Web.Workers;
using Microsoft.AspNetCore.Identity;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// Cultura fija: el punto decimal de la cuota (1.85) se interpreta igual en cualquier servidor
CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("es-MX");
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("es-MX");

builder.Services.AddSingleton(new ZonaHoraria(builder.Configuration["ZonaHoraria"]));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<MantenimientoSuscripcionesWorker>();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("SoloAdministradores", p => p.RequireRole(Roles.Administrador))
    .AddPolicy("SoloAsesores", p => p.RequireRole(Roles.Asesor));

builder.Services.AddRazorPages(opt =>
{
    opt.Conventions.AuthorizeFolder("/Cuenta");
    opt.Conventions.AuthorizeFolder("/Admin", "SoloAdministradores");
    opt.Conventions.AuthorizeFolder("/Asesor", "SoloAsesores");
});

// Los cambios de rol llegan a usuarios con sesión abierta sin pedirles volver a entrar
builder.Services.Configure<SecurityStampValidatorOptions>(opt =>
    opt.ValidationInterval = TimeSpan.FromMinutes(1));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedRolesAsync(scope.ServiceProvider);
    await DbSeeder.SeedAdminAsync(scope.ServiceProvider, app.Configuration);
    await DbSeeder.SeedCategoriasAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

app.Run();