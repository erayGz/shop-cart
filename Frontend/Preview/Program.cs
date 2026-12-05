using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Sepet.Preview;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddSingleton(new ShoppingDatabase(
    builder.Configuration["Sepet:Database"] ?? Path.Combine(builder.Environment.ContentRootPath, ".data", "sepet.db")));

var app = builder.Build();
app.Services.GetRequiredService<ShoppingDatabase>().Initialize();
app.UseAntiforgery();
app.MapShoppingApi();
app.MapStaticAssets();
app.MapRazorComponents<PreviewApp>().AddInteractiveServerRenderMode();
app.Run();
