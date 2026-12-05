using Sepet.Components;

namespace Sepet.Preview;

internal static class ShoppingApi
{
    public static void MapShoppingApi(this WebApplication app)
    {
        var api = app.MapGroup("/api/lists");
        api.MapPost("/", (CreateBoard body, ShoppingDatabase db) =>
        {
            var name = body.Name?.Trim();
            return name is { Length: > 0 and <= 40 }
                ? Results.Json(db.Create(name), statusCode: 201)
                : Results.BadRequest();
        });
        api.MapGet("/current", (HttpContext http, ShoppingDatabase db) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return db.Read(Code(http)) is { } list ? Results.Ok(list) : Results.NotFound();
        });
        api.MapPut("/current/items/{id:guid}", (HttpContext http, Guid id, AddProduct body, ShoppingDatabase db) =>
        {
            var name = body.Name?.Trim();
            ProductDetails? details = null;
            if (body.Details is { } requested && !requested.TryNormalize(out details))
            {
                return Results.BadRequest();
            }
            return id != Guid.Empty && name is { Length: > 0 and <= 80 }
                ? Results.StatusCode(db.Add(Code(http), id, new AddProduct(name, details)))
                : Results.BadRequest();
        });
        api.MapPatch("/current/items/{id:guid}", (HttpContext http, Guid id, SetPurchase body, ShoppingDatabase db) =>
            db.SetPurchased(Code(http), id, body.IsPurchased) ? Results.NoContent() : Results.NotFound());
        api.MapPatch("/current/items/{id:guid}/removed", (HttpContext http, Guid id, SetRemoval body, ShoppingDatabase db) =>
            db.SetRemoved(Code(http), id, body.IsRemoved) ? Results.NoContent() : Results.NotFound());
    }

    private static string Code(HttpContext http)
    {
        var value = http.Request.Headers.Authorization.ToString();
        return value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? value[7..] : "";
    }
}
