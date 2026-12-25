using SaveLink.Core.Services;

namespace SaveLink.App.Services;

public sealed class TrashManagerFactory(AppSettings settings)
{
    public ITrashManager Create()
    {
        Directory.CreateDirectory(settings.SyncRootPath);
        return new LocalTrashManager(settings.SyncRootPath);
    }
}
