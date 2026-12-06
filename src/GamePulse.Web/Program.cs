using GamePulse.Core;
using GamePulse.Web.Services;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;
using Microsoft.Identity.Web.UI;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(o =>
    {
        builder.Configuration.Bind("AzureAd", o);
        o.ResponseType = OpenIdConnectResponseType.Code;
        o.MapInboundClaims = false;
        o.TokenValidationParameters.RoleClaimType = "roles";
        o.TokenValidationParameters.NameClaimType = "preferred_username";
    });

builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    o.AddPolicy("Admin", p => p.RequireRole("Admin"));
});

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AllowAnonymousToPage("/Index");
    o.Conventions.AllowAnonymousToPage("/Game");
    o.Conventions.AllowAnonymousToPage("/Error");
    o.Conventions.AuthorizePage("/Admin", "Admin");
}).AddMicrosoftIdentityUI();

builder.Services.AddDbContext<AppDb>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Db")));
builder.Services.AddHttpClient<SteamClient>(c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddScoped<AlertChecker>();
builder.Services.AddSingleton(GamesConfig.CreateBlobClient(builder.Configuration));
builder.Services.AddSingleton<GamesConfig>();
builder.Services.AddSingleton<CollectorJob>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<CollectorJob>());

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    if (app.Environment.IsDevelopment()) await db.Database.MigrateAsync();
    try
    {
        var n = await scope.ServiceProvider.GetRequiredService<GamesConfig>().ImportIfEmpty(db);
        if (n > 0) app.Logger.LogInformation("Imported {Count} games from games.json", n);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not import games.json");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages().WithStaticAssets();
app.MapControllers();

app.Run();
