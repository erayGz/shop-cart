using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Sepet.Components;

public partial class ShoppingList : IDisposable
{
    private const string StorageKey = "sepet.frontend.v1";
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly (string Id, string Title, bool IsPurchased)[] Groups =
        [("to-buy", "To buy", false), ("purchased", "Purchased", true)];

    private ListCollection _lists = ListCollection.WithSample();
    private string _productName = "";
    private string _productAmount = "";
    private string _productUnit = "g";
    private string _productBrand = "";
    private string _productNote = "";
    private bool _showProductDetails;
    private bool _amountError;
    private bool _adding;
    private string _newListName = "";
    private string _joinCode = "";
    private string _announcement = "";
    private bool _ready;
    private bool _storageAvailable = true;
    private bool _showLists;
    private bool _joinError;
    private bool _copied;
    private bool _networkError;
    private readonly SemaphoreSlim _remoteGate = new(1);
    private ShoppingApiClient? _api;
    private PeriodicTimer? _timer;
    private sealed record UndoRemoval(string Code, ShoppingItem Item, int Index);
    private UndoRemoval? _undo;
    private bool _changingRemoval;
    private bool _disposed;

    [Inject] private IJSRuntime Browser { get; set; } = default!;
    [Parameter] public string? ApiAddress { get; set; }
    [Parameter] public bool DurableQueue { get; set; }

    private ShoppingBoard CurrentList => _lists.Entries.First(list => list.Code == _lists.ActiveCode);
    private IEnumerable<ShoppingItem> VisibleItems => CurrentList.Items.Where(item => !IsRemoved(item));
    private int DoneCount => VisibleItems.Count(IsPurchased);
    private string ActiveStorageKey => ApiAddress is null ? StorageKey : "sepet.shared.v1";
    private string PreviewStatus => ApiAddress is not null
        ? "Shared list · Local server"
        : _storageAvailable ? "Local preview · Saved on this device" : "Local preview · Changes last for this session";

    private static string? UnitLabel(string? unit, decimal? amount = null) => unit switch
    {
        "adet" => amount == 1 ? "piece" : "pieces",
        "paket" => amount == 1 ? "pack" : "packs",
        _ => unit
    };

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        if (ApiAddress is not null)
        {
            CurrentList.Items.Clear();
        }

        try
        {
            var json = await Browser.InvokeAsync<string?>("localStorage.getItem", ActiveStorageKey);
            if (json is not null && JsonSerializer.Deserialize<ListCollection>(json) is { } stored &&
                stored.Entries.Any(list => list.Code == stored.ActiveCode))
            {
                _lists = stored;
            }
        }
        catch (JsonException)
        {
            // A damaged saved value can be replaced by the next successful edit.
        }
        catch (JSException)
        {
            _storageAvailable = false;
        }

        if (ApiAddress is not null)
        {
            _api = new ShoppingApiClient(ApiAddress);
            await LoadQueueAsync();
            await RunRemoteAsync(async api =>
            {
                var board = await api.ReadAsync(_lists.ActiveCode) ?? await api.ReadAsync("EV2026");
                if (board is not null)
                {
                    Remember(board);
                    _lists.ActiveCode = board.Code;
                    await SaveAsync();
                }
                if (_pendingChanges.Count > 0)
                {
                    await SyncAndRefreshAsync(api);
                }
            });
            _timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            _ = PollAsync(_timer);
        }

        _ready = true;
        StateHasChanged();
    }

    private async Task AddItemAsync()
    {
        var name = _productName.Trim();
        if (name.Length == 0 || _adding)
        {
            return;
        }

        _amountError = false;
        var amountText = _productAmount.Trim().Replace(',', '.');
        decimal? amount = null;
        if (amountText.Length > 0)
        {
            if (!decimal.TryParse(amountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ||
                !ProductDetails.IsValidAmount(value))
            {
                _showProductDetails = true;
                _amountError = true;
                return;
            }
            amount = value;
        }

        var draft = new ProductDetails(amount, amount is null ? null : _productUnit, _productBrand, _productNote);
        if (!draft.TryNormalize(out var details))
        {
            return;
        }
        var product = new AddProduct(name, details);
        _adding = true;
        try
        {
            if (_api is not null)
            {
                if (!await QueueChangeAsync(new PendingChange(CurrentList.Code, Guid.NewGuid(), ChangeKind.Add, Product: product)))
                {
                    return;
                }
            }
            else
            {
                CurrentList.Items.Add(new ShoppingItem(Guid.NewGuid(), name, false, details));
            }
            ClearProductFields();
            _announcement = _pendingChanges.Count > 0 ? $"{name} is waiting to sync." : $"{name} was added.";
            await SaveAsync();
        }
        finally
        {
            _adding = false;
        }
    }

    private void ClearProductFields()
    {
        _productName = "";
        _productAmount = "";
        _productUnit = "g";
        _productBrand = "";
        _productNote = "";
        _amountError = false;
    }

    private async Task SetPurchasedAsync(Guid id, bool isPurchased)
    {
        var item = CurrentList.Items.FirstOrDefault(item => item.Id == id);
        if (item is null)
        {
            return;
        }

        if (_api is not null)
        {
            if (!await QueueChangeAsync(new PendingChange(CurrentList.Code, id, ChangeKind.Purchased, isPurchased)))
            {
                return;
            }
        }
        else
        {
            item.IsPurchased = isPurchased;
        }
        _announcement = _pendingChanges.Count > 0 ? "The item status is waiting to sync."
            : isPurchased ? $"{item.Name} was marked as purchased." : $"{item.Name} was moved back to To buy.";
        await SaveAsync();
    }

    private void ToggleListSettings()
    {
        _showLists = !_showLists;
        _joinError = false;
    }

    private async Task RemoveItemAsync(ShoppingItem item)
    {
        if (_changingRemoval || !CurrentList.Items.Any(entry => entry.Id == item.Id))
        {
            return;
        }

        var index = CurrentList.Items.FindIndex(entry => entry.Id == item.Id);
        var removal = new UndoRemoval(CurrentList.Code, CurrentList.Items[index], index);
        if (await ChangeRemovalAsync(removal, true))
        {
            _undo = removal;
            _ = ExpireUndoAsync(removal);
        }
    }

    private async Task UndoRemovalAsync()
    {
        if (_undo is { } removal && await ChangeRemovalAsync(removal, false))
        {
            _undo = null;
            _announcement = $"{removal.Item.Name} was restored.";
        }
    }

    private async Task<bool> ChangeRemovalAsync(UndoRemoval removal, bool removed)
    {
        if (_changingRemoval)
        {
            return false;
        }
        _changingRemoval = true;
        try
        {
            if (_api is not null)
            {
                return await QueueChangeAsync(new PendingChange(removal.Code, removal.Item.Id, ChangeKind.Removed, removed));
            }

            var items = _lists.Entries.First(list => list.Code == removal.Code).Items;
            if (removed)
            {
                items.RemoveAll(item => item.Id == removal.Item.Id);
            }
            else if (!items.Any(item => item.Id == removal.Item.Id))
            {
                items.Insert(Math.Min(removal.Index, items.Count), removal.Item);
            }
            await SaveAsync();
            return true;
        }
        finally
        {
            _changingRemoval = false;
        }
    }

    private async Task ExpireUndoAsync(UndoRemoval removal)
    {
        await Task.Delay(TimeSpan.FromSeconds(10));
        if (!_disposed && ReferenceEquals(_undo, removal))
        {
            _undo = null;
            StateHasChanged();
        }
    }

    private async Task CreateListAsync()
    {
        var name = _newListName.Trim();
        if (name.Length == 0)
        {
            return;
        }

        if (_api is not null)
        {
            await RunRemoteAsync(async api =>
            {
                var created = await api.CreateAsync(name);
                Remember(created);
                _newListName = "";
                await OpenListAsync(created);
            });
            return;
        }

        string code;
        do
        {
            code = RandomNumberGenerator.GetString(CodeAlphabet, 6);
        } while (_lists.Entries.Any(list => list.Code == code));

        var list = new ShoppingBoard(code, name, []);
        _lists.Entries.Add(list);
        _newListName = "";
        await OpenListAsync(list);
    }

    private async Task JoinListAsync()
    {
        var code = _joinCode.Trim().ToUpperInvariant();
        if (_api is not null)
        {
            await RunRemoteAsync(async api =>
            {
                _joinError = false;
                if (await api.ReadAsync(code) is not { } shared)
                {
                    _joinError = true;
                    return;
                }
                Remember(shared);
                _joinCode = "";
                await OpenListAsync(shared);
            });
            return;
        }
        var list = _lists.Entries.FirstOrDefault(list => list.Code == code);
        _joinError = list is null;
        if (list is not null)
        {
            _joinCode = "";
            await OpenListAsync(list);
        }
    }

    private Task SwitchListAsync(ChangeEventArgs args)
    {
        var list = _lists.Entries.FirstOrDefault(list => list.Code == args.Value as string);
        if (list is null)
        {
            return Task.CompletedTask;
        }
        return _api is null ? OpenListAsync(list) : RunRemoteAsync(async api =>
        {
            if (await api.ReadAsync(list.Code) is { } shared)
            {
                Remember(shared);
                await OpenListAsync(shared);
            }
        });
    }

    private async Task OpenListAsync(ShoppingBoard list)
    {
        _lists.ActiveCode = list.Code;
        _showLists = false;
        _joinError = false;
        ClearProductFields();
        _copied = false;
        _announcement = $"Opened {list.Name}.";
        await SaveAsync();
    }

    private async Task CopyCodeAsync()
    {
        try
        {
            await Browser.InvokeVoidAsync("navigator.clipboard.writeText", CurrentList.Code);
            _copied = true;
            _announcement = "Invite code copied.";
        }
        catch (JSException)
        {
            _announcement = "Could not copy the invite code. You can select it manually.";
            _copied = false;
        }
    }

    private async Task SaveAsync()
    {
        if (!_storageAvailable)
        {
            return;
        }

        try
        {
            await Browser.InvokeVoidAsync("localStorage.setItem", ActiveStorageKey, JsonSerializer.Serialize(_lists));
        }
        catch (JSException)
        {
            _storageAvailable = false;
        }
    }

    private async Task<bool> RunRemoteAsync(Func<ShoppingApiClient, Task> action)
    {
        await _remoteGate.WaitAsync();
        try
        {
            if (_api is not { } api)
            {
                return false;
            }
            await action(api);
            _networkError = false;
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException ||
                                   (_disposed && ex is ObjectDisposedException))
        {
            _networkError = true;
            return false;
        }
        finally
        {
            _remoteGate.Release();
        }
    }

    private async Task RefreshAsync(ShoppingApiClient api)
    {
        if (await api.ReadAsync(_lists.ActiveCode) is { } list)
        {
            Remember(list);
        }
    }

    private void Remember(ShoppingBoard list)
    {
        var index = _lists.Entries.FindIndex(entry => entry.Code == list.Code);
        if (index >= 0)
        {
            _lists.Entries[index] = list;
        }
        else
        {
            _lists.Entries.Add(list);
        }
    }

    private async Task PollAsync(PeriodicTimer timer)
    {
        while (await timer.WaitForNextTickAsync())
        {
            await InvokeAsync(async () =>
            {
                await RunRemoteAsync(SyncAndRefreshAsync);
                StateHasChanged();
            });
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
        _api?.Dispose();
        _api = null;
    }
}
