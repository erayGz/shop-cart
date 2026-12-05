using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Sepet.Components;

internal sealed record CreateBoard(string Name);
internal sealed record AddProduct(string Name, ProductDetails? Details = null);
internal sealed record SetPurchase(bool IsPurchased);
internal sealed record SetRemoval(bool IsRemoved);

internal sealed class ShoppingApiClient : IDisposable
{
    private readonly HttpClient _http;

    public ShoppingApiClient(string baseAddress)
    {
        _http = new HttpClient { BaseAddress = new Uri(baseAddress), Timeout = TimeSpan.FromSeconds(7) };
    }

    public async Task<ShoppingBoard> CreateAsync(string name)
    {
        using var response = await _http.PostAsJsonAsync("api/lists/", new CreateBoard(name));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ShoppingBoard>())!;
    }

    public async Task<ShoppingBoard?> ReadAsync(string code)
    {
        using var response = await SendAsync(HttpMethod.Get, "api/lists/current", code);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ShoppingBoard>())!;
    }

    public async Task AddAsync(string code, Guid id, AddProduct product)
    {
        using var response = await SendAsync(HttpMethod.Put, $"api/lists/current/items/{id}", code, JsonContent.Create(product));
        response.EnsureSuccessStatusCode();
    }

    public async Task SetPurchasedAsync(string code, Guid id, bool isPurchased)
    {
        using var response = await SendAsync(HttpMethod.Patch, $"api/lists/current/items/{id}", code, JsonContent.Create(new SetPurchase(isPurchased)));
        response.EnsureSuccessStatusCode();
    }

    public async Task SetRemovedAsync(string code, Guid id, bool isRemoved)
    {
        using var response = await SendAsync(HttpMethod.Patch, $"api/lists/current/items/{id}/removed", code,
            JsonContent.Create(new SetRemoval(isRemoved)));
        response.EnsureSuccessStatusCode();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string uri, string code, HttpContent? body = null)
    {
        using var request = new HttpRequestMessage(method, uri) { Content = body };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", code);
        return await _http.SendAsync(request);
    }

    public void Dispose() => _http.Dispose();
}
