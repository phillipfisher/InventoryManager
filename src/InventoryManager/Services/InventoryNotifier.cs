namespace InventoryManager.Services;

/// <summary>
/// App-wide change signal. Every open screen (any device) subscribes and reloads
/// when data changes, so updates show up everywhere without a refresh.
/// </summary>
public sealed class InventoryNotifier
{
    public event Func<Task>? Changed;

    public async Task NotifyAsync()
    {
        var handlers = Changed?.GetInvocationList().Cast<Func<Task>>().ToArray() ?? [];
        foreach (var h in handlers)
        {
            try { await h(); }
            catch { /* a disconnected circuit must not break other screens */ }
        }
    }
}
