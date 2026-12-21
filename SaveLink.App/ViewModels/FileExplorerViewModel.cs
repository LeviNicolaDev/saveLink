using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SaveLink.App.Localization;
using SaveLink.App.Services;
using SaveLink.Core.Interfaces;

namespace SaveLink.App.ViewModels;

public sealed partial class FileExplorerViewModel : ObservableObject
{
    private readonly IFileMetadataRepository _fileMetadataRepository;
    private readonly AppSettings _settings;
    private readonly ILogger<FileExplorerViewModel> _logger;

    private string _errorMessage = string.Empty;

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public ObservableCollection<TrackedFileViewItem> Items { get; } = [];

    public FileExplorerViewModel(
        IFileMetadataRepository fileMetadataRepository,
        AppSettings settings,
        ILogger<FileExplorerViewModel> logger)
    {
        _fileMetadataRepository = fileMetadataRepository;
        _settings = settings;
        _logger = logger;
    }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            var files = await _fileMetadataRepository.GetAllAsync(cancellationToken);
            var rootPath = _settings.SyncRootPath;
            var items = files
                .Where(file => !file.IsDirectory)
                .Select(file =>
                {
                    var filePath = Path.Combine(
                        rootPath,
                        file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                    var status = file.IsDeleted
                        ? LocalizedStringExtension.ObterTexto("Explorer_StatusDeleted")
                        : File.Exists(filePath)
                            ? LocalizedStringExtension.ObterTexto("Explorer_StatusSynced")
                            : LocalizedStringExtension.ObterTexto("Explorer_StatusMissing");

                    return new TrackedFileViewItem(
                        file.RelativePath,
                        status,
                        file.FileSizeBytes,
                        file.LastModifiedUtc.ToLocalTime().ToString("g"));
                })
                .ToArray();

            Items.Clear();

            foreach (var item in items)
            {
                Items.Add(item);
            }

            ErrorMessage = string.Empty;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to load tracked files.");
            ErrorMessage = exception.Message;
        }
    }
}

public sealed record TrackedFileViewItem(
    string RelativePath,
    string Status,
    long FileSizeBytes,
    string LastModified);
