using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveLink.App.Localization;
using SaveLink.App.Services;

namespace SaveLink.App.ViewModels;

public sealed partial class TrashViewModel : ObservableObject
{
    private readonly TrashManagerFactory _trashManagerFactory;
    private readonly ILogger<TrashViewModel> _logger;

    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public ObservableCollection<TrashEntryViewModel> Items { get; } = [];

    public TrashViewModel(TrashManagerFactory trashManagerFactory, ILogger<TrashViewModel> logger)
    {
        _trashManagerFactory = trashManagerFactory;
        _logger = logger;
    }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var items = await _trashManagerFactory.Create().GetItemsAsync(cancellationToken);
            Items.Clear();

            foreach (var item in items)
            {
                Items.Add(new TrashEntryViewModel(
                    item.Id,
                    item.RelativePath,
                    item.DeletedAtUtc.ToLocalTime().ToString("g")));
            }

            ErrorMessage = string.Empty;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to load the trash.");
            ErrorMessage = exception.Message;
        }
    }

    [RelayCommand]
    private async Task RestoreAsync(TrashEntryViewModel item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        try
        {
            await _trashManagerFactory.Create().RestoreFromTrashAsync(item.Id, cancellationToken);
            Items.Remove(item);
            StatusMessage = LocalizedStringExtension.ObterTexto("Trash_Restored");
            ErrorMessage = string.Empty;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to restore trash item {TrashItemId}.", item.Id);
            ErrorMessage = exception.Message;
        }
    }

    [RelayCommand]
    private async Task DeletePermanentlyAsync(TrashEntryViewModel item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        try
        {
            await _trashManagerFactory.Create().DeletePermanentlyAsync(item.Id, cancellationToken);
            Items.Remove(item);
            StatusMessage = LocalizedStringExtension.ObterTexto("Trash_DeletedPermanently");
            ErrorMessage = string.Empty;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to permanently delete trash item {TrashItemId}.", item.Id);
            ErrorMessage = exception.Message;
        }
    }
}

public sealed record TrashEntryViewModel(string Id, string RelativePath, string DeletedAt);
