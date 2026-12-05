using System.Text.Json;
using Microsoft.JSInterop;

namespace Sepet.Components;

public partial class ShoppingList
{
    private const string QueueKey = "sepet.pending.v1";
    private enum ChangeKind { Add, Purchased, Removed }
    private sealed record PendingChange(string Code, Guid Id, ChangeKind Kind, bool Value = false, AddProduct? Product = null)
    {
        public Task SendAsync(ShoppingApiClient api) => Kind switch
        {
            ChangeKind.Add => api.AddAsync(Code, Id, Product!),
            ChangeKind.Purchased => api.SetPurchasedAsync(Code, Id, Value),
            ChangeKind.Removed => api.SetRemovedAsync(Code, Id, Value),
            _ => throw new InvalidOperationException()
        };
    }

    private readonly List<PendingChange> _pendingChanges = [];
    private bool _queueStorageAvailable = true;
    private bool _changesSynced;
    private int _rejectedChanges;
    private string QueueStorage => DurableQueue ? "localStorage" : "sessionStorage";

    private bool PendingValue(ShoppingItem item, ChangeKind kind, bool currentValue) =>
        _pendingChanges.FindLast(change => change.Code == CurrentList.Code &&
            change.Id == item.Id && change.Kind == kind)?.Value ?? currentValue;

    private bool IsPurchased(ShoppingItem item) => PendingValue(item, ChangeKind.Purchased, item.IsPurchased);
    private bool IsRemoved(ShoppingItem item) => PendingValue(item, ChangeKind.Removed, false);

    private async Task LoadQueueAsync()
    {
        try
        {
            var json = await Browser.InvokeAsync<string?>($"{QueueStorage}.getItem", QueueKey);
            if (json is not null && JsonSerializer.Deserialize<List<PendingChange>>(json) is { } stored)
            {
                _pendingChanges.AddRange(stored);
            }
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or JsonException)
        {
            _queueStorageAvailable = false;
        }
    }

    private async Task SaveQueueAsync()
    {
        try
        {
            await Browser.InvokeVoidAsync($"{QueueStorage}.setItem", QueueKey, JsonSerializer.Serialize(_pendingChanges));
            _queueStorageAvailable = true;
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException)
        {
            _queueStorageAvailable = false;
        }
    }

    private async Task<bool> QueueChangeAsync(PendingChange change)
    {
        var accepted = false;
        await RunRemoteAsync(async api =>
        {
            _pendingChanges.Add(change);
            accepted = true;
            _changesSynced = false;
            await SaveQueueAsync();
            await SyncAndRefreshAsync(api, rejected =>
            {
                if (rejected == change)
                {
                    accepted = false;
                }
            });
        });
        return accepted;
    }

    private Task SyncAndRefreshAsync(ShoppingApiClient api) => SyncAndRefreshAsync(api, null);

    private async Task SyncAndRefreshAsync(ShoppingApiClient api, Action<PendingChange>? onRejected)
    {
        var hadChanges = _pendingChanges.Count > 0;
        var previousRejections = _rejectedChanges;
        while (_pendingChanges.Count > 0)
        {
            var change = _pendingChanges[0];
            try
            {
                await change.SendAsync(api);
            }
            catch (HttpRequestException ex) when ((int?)ex.StatusCode is 400 or 404 or 409)
            {
                _rejectedChanges++;
                onRejected?.Invoke(change);
            }
            _pendingChanges.RemoveAt(0);
            await SaveQueueAsync();
        }

        if (hadChanges)
        {
            _changesSynced = previousRejections == _rejectedChanges;
        }
        await RefreshAsync(api);
        if (hadChanges)
        {
            await SaveAsync();
        }
    }
}
