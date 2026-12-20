using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Structural.Hosts.Desktop;

/// <summary>Runs one long operation at a time and holds the status line.</summary>
internal sealed class OperationViewModel : ObservableObject
{
    private CancellationTokenSource? running;
    private string status = "";

    public OperationViewModel() => CancelCommand = new RelayCommand(Cancel);

    /// <summary>An operation started or ended. Raised on the thread that called Run.</summary>
    public event Action? Changed;
    public bool IsBusy => running != null;
    public bool IsIdle => running == null;
    public IRelayCommand CancelCommand { get; }

    public string Status
    {
        get => status;
        set => SetProperty(ref status, value);
    }

    public void Cancel() => running?.Cancel();

    /// <summary>Does nothing when another operation runs. A failure ends in the status line.</summary>
    public async Task Run(Func<CancellationToken, Task> action)
    {
        if (running != null) return;
        using var source = new CancellationTokenSource();
        running = source;
        Announce();
        try
        {
            await action(source.Token);
        }
        catch (OperationCanceledException)
        {
            Status = "Cancelled";
        }
        catch (Exception error)
        {
            Status = error.Message;
        }
        finally
        {
            running = null;
            Announce();
        }
    }

    public void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            Status = error.Message;
        }
    }

    private void Announce()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsIdle));
        Changed?.Invoke();
    }
}
