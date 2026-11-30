using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Killua.DevKit.Gates;
using Killua.DevKit.Mvvm;
using Killua.DevKit.Network;
using Killua.DevKit.Results;
using Killua.DevKit.State;

namespace Killua.DevKit.Gallery.Features.StateLab;

public sealed record SampleWorkItem(string Id, string Title, string Status);

public sealed record StateLabState(
    DataState<IReadOnlyList<SampleWorkItem>> Items,
    int RefreshGeneration,
    int SelectSubscribeHits,
    int TotalStateUpdates,
    bool FeatureFlagOpen,
    bool MaintenanceActive,
    bool RequireOnline,
    bool IsGateOpen,
    string GateExecutionMessage,
    bool HasUnsavedChanges,
    string DraftText,
    string SavedText,
    int BlockedNavigationAttempts);

public sealed partial class StateLabViewModel : DevKitViewModelBase<StateLabState>
{
    private readonly INetworkMonitor _network;
    private readonly AppSettings _settings;
    private CancellationTokenSource? _requestCts;
    private IDisposable? _fieldSubscription;

    public StateLabViewModel(INetworkMonitor network, AppSettings settings)
        : base(new StateLabState(
            DataState<IReadOnlyList<SampleWorkItem>>.Idle,
            0,
            0,
            0,
            FeatureFlagOpen: settings.TelemetryGateEnabled,
            MaintenanceActive: false,
            RequireOnline: true,
            IsGateOpen: settings.TelemetryGateEnabled && network.Current.IsOnline,
            GateExecutionMessage: "Ready",
            HasUnsavedChanges: false,
            DraftText: "Initial specification v1",
            SavedText: "Initial specification v1",
            BlockedNavigationAttempts: 0))
    {
        _network = network;
        _settings = settings;
    }

    public override void OnNavigatedTo(object? parameter)
    {
        _fieldSubscription ??= this.SelectSubscribe(
            static state => state.RefreshGeneration,
            _ => UpdateState(state => state with { SelectSubscribeHits = state.SelectSubscribeHits + 1 }));
        RecomputeGate();
    }

    public override void OnNavigatedFrom()
    {
        CancelInFlight();
        _fieldSubscription?.Dispose();
        _fieldSubscription = null;
        base.OnNavigatedFrom();
    }

    public override bool CanNavigateFrom()
    {
        if (!UiState.HasUnsavedChanges)
        {
            return true;
        }

        UpdateState(state => state with
        {
            BlockedNavigationAttempts = state.BlockedNavigationAttempts + 1,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });
        return false;
    }

    [RelayCommand]
    private async Task LoadReadyAsync()
    {
        var token = ResetRequestToken();
        UpdateState(state => state with
        {
            Items = DataState<IReadOnlyList<SampleWorkItem>>.Loading(),
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

        await RunLoadPipelineAsync(simulateEmpty: false, simulateFault: false, token);
    }

    [RelayCommand]
    private async Task RefreshKeepingPreviousAsync()
    {
        var token = ResetRequestToken();
        var previous = UiState.Items.Value;
        UpdateState(state => state with
        {
            Items = DataState<IReadOnlyList<SampleWorkItem>>.Loading(previous),
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

        await RunLoadPipelineAsync(simulateEmpty: false, simulateFault: false, token);
    }

    [RelayCommand]
    private async Task SimulateEmptyAsync()
    {
        var token = ResetRequestToken();
        UpdateState(state => state with
        {
            Items = DataState<IReadOnlyList<SampleWorkItem>>.Loading(UiState.Items.Value),
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

        await RunLoadPipelineAsync(simulateEmpty: true, simulateFault: false, token);
    }

    [RelayCommand]
    private async Task SimulateFaultAsync()
    {
        var token = ResetRequestToken();
        UpdateState(state => state with
        {
            Items = DataState<IReadOnlyList<SampleWorkItem>>.Loading(UiState.Items.Value),
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

        await RunLoadPipelineAsync(simulateEmpty: false, simulateFault: true, token);
    }

    [RelayCommand]
    private void CancelInFlight()
    {
        _requestCts?.Cancel();
        _requestCts?.Dispose();
        _requestCts = null;

        if (UiState.Items.IsLoading)
        {
            UpdateState(state => state with
            {
                Items = state.Items.Value is { } prev
                    ? DataState<IReadOnlyList<SampleWorkItem>>.Ready(prev)
                    : DataState<IReadOnlyList<SampleWorkItem>>.Idle,
                TotalStateUpdates = state.TotalStateUpdates + 1
            });
        }
    }

    public void SetFeatureFlag(bool open)
    {
        _settings.TelemetryGateEnabled = open;
        UpdateState(state => state with
        {
            FeatureFlagOpen = open,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });
        RecomputeGate();
    }

    public void SetMaintenance(bool active)
    {
        UpdateState(state => state with
        {
            MaintenanceActive = active,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });
        RecomputeGate();
    }

    public void SetRequireOnline(bool requireOnline)
    {
        UpdateState(state => state with
        {
            RequireOnline = requireOnline,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });
        RecomputeGate();
    }

    [RelayCommand]
    private void ExecuteGatedAction()
    {
        RecomputeGate();
        if (!UiState.IsGateOpen)
        {
            UpdateState(state => state with
            {
                GateExecutionMessage = "Blocked by composite IGate policy.",
                TotalStateUpdates = state.TotalStateUpdates + 1
            });
            return;
        }

        UpdateState(state => state with
        {
            GateExecutionMessage = string.Create(
                CultureInfo.InvariantCulture,
                $"Executed at {DateTimeOffset.Now:HH:mm:ss.fff} (composite gate OPEN)"),
            TotalStateUpdates = state.TotalStateUpdates + 1
        });
    }

    public void SetHasUnsavedChanges(bool locked) =>
        UpdateState(state => state with
        {
            HasUnsavedChanges = locked,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

    public void SetDraftText(string text) =>
        UpdateState(state => state with
        {
            DraftText = text,
            HasUnsavedChanges = !string.Equals(text, state.SavedText, StringComparison.Ordinal),
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

    [RelayCommand]
    private void SaveDraft() =>
        UpdateState(state => state with
        {
            SavedText = state.DraftText,
            HasUnsavedChanges = false,
            BlockedNavigationAttempts = 0,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

    [RelayCommand]
    private void DiscardDraft() =>
        UpdateState(state => state with
        {
            DraftText = state.SavedText,
            HasUnsavedChanges = false,
            BlockedNavigationAttempts = 0,
            TotalStateUpdates = state.TotalStateUpdates + 1
        });

    private CancellationToken ResetRequestToken()
    {
        _requestCts?.Cancel();
        _requestCts?.Dispose();
        _requestCts = CancellationTokenSource.CreateLinkedTokenSource(Lifetime);
        return _requestCts.Token;
    }

    private async Task RunLoadPipelineAsync(bool simulateEmpty, bool simulateFault, CancellationToken token)
    {
        try
        {
            var outcome = await Outcome.TryAsync<IReadOnlyList<SampleWorkItem>>(async ct =>
            {
                await Task.Delay(450, ct);
                if (simulateFault)
                {
                    throw new InvalidOperationException("Simulated upstream timeout (HTTP 504)");
                }

                if (simulateEmpty)
                {
                    return [];
                }

                var generation = UiState.RefreshGeneration + 1;
                return
                [
                    new SampleWorkItem($"DK-{generation}01", $"Source-generated RouteCatalog (gen #{generation})", "Verified"),
                    new SampleWorkItem($"DK-{generation}02", "Single-instance protocol redirection", "Ready"),
                    new SampleWorkItem($"DK-{generation}03", "Write-through debounced SettingsStore", "Active")
                ];
            }, token);

            outcome.Match(
                items => UpdateState(state => state with
                {
                    RefreshGeneration = items.Count > 0 ? state.RefreshGeneration + 1 : state.RefreshGeneration,
                    Items = items.Count == 0
                        ? DataState<IReadOnlyList<SampleWorkItem>>.Empty()
                        : DataState<IReadOnlyList<SampleWorkItem>>.Ready(items),
                    TotalStateUpdates = state.TotalStateUpdates + 1
                }),
                error => UpdateState(state => state with
                {
                    Items = DataState<IReadOnlyList<SampleWorkItem>>.Faulted(error, state.Items.Value),
                    TotalStateUpdates = state.TotalStateUpdates + 1
                }));
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void RecomputeGate()
    {
        IGate featureGate = new DelegateGate(() => UiState.FeatureFlagOpen);
        IGate maintenanceClosed = new DelegateGate(() => UiState.MaintenanceActive).Not();
        IGate networkPolicy = new DelegateGate(() => !UiState.RequireOnline || _network.Current.IsOnline);
        var composite = featureGate.And(maintenanceClosed).And(networkPolicy);

        UpdateState(state => state with { IsGateOpen = composite.IsOpen });
    }
}
