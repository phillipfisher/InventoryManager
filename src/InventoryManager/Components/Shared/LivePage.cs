using InventoryManager.Services;
using Microsoft.AspNetCore.Components;

namespace InventoryManager.Components.Shared;

/// <summary>
/// Base for pages that show inventory data. Loads on init and reloads whenever
/// any user on any device changes data (the "auto update to other screens" requirement).
/// </summary>
public abstract class LivePage : ComponentBase, IDisposable
{
    [Inject] protected InventoryNotifier Notifier { get; set; } = null!;
    [Inject] protected InventoryService Inventory { get; set; } = null!;

    protected abstract Task LoadAsync();

    protected override async Task OnInitializedAsync()
    {
        Notifier.Changed += OnChangedAsync;
        await LoadAsync();
    }

    private Task OnChangedAsync() => InvokeAsync(async () =>
    {
        await LoadAsync();
        StateHasChanged();
    });

    public virtual void Dispose()
    {
        Notifier.Changed -= OnChangedAsync;
        GC.SuppressFinalize(this);
    }
}
