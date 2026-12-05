using Android.Runtime;
using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;
using Sepet.Components;

namespace Sepet;

[Android.App.Application]
public sealed class MainApplication(IntPtr handle, JniHandleOwnership ownership)
    : MauiApplication(handle, ownership)
{
    protected override MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<SepetApp>();
        builder.Services.AddMauiBlazorWebView();
        return builder.Build();
    }
}

public sealed class SepetApp : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var webView = new BlazorWebView { HostPage = "wwwroot/index.html" };
        webView.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(ShoppingList),
#if DEBUG
            Parameters = new Dictionary<string, object?>
            {
                [nameof(ShoppingList.ApiAddress)] = "http://127.0.0.1:5187/",
                [nameof(ShoppingList.DurableQueue)] = true
            }
#endif
        });

        return new Window(new ContentPage { Content = webView });
    }
}
