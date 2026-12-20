using ProdDoc.Web.Models.Forms;

namespace ProdDoc.Web.Services.Photos;

public sealed class FormPhotoService : IFormPhotoService
{
    private readonly IPhotoStorage _storage;

    public FormPhotoService(IPhotoStorage storage) => _storage = storage;

    public int MaxUploadBytes => _storage.MaxUploadBytes;

    public async Task<ServiceResult<StoredPhoto>> AttachAsync(FormItem item, Stream upload, CancellationToken ct = default)
    {
        var saved = await _storage.SaveAsync(upload, ct);
        if (!saved.Success) return saved;   // błąd: stare zdjęcie zostaje nietknięte

        var oldFile = item.PhotoFileName;
        item.PhotoFileName = saved.Value!.FileName;
        item.PhotoSizeBytes = saved.Value.SizeBytes;

        // Stary plik kasujemy dopiero po przypięciu nowego.
        if (!string.IsNullOrWhiteSpace(oldFile)) _storage.Delete(oldFile);
        return saved;
    }

    public void Remove(FormItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.PhotoFileName)) _storage.Delete(item.PhotoFileName);
        item.PhotoFileName = null;
        item.PhotoSizeBytes = null;
    }

    public int ClearMissingPhotos(DocumentationForm form)
    {
        var cleared = 0;
        foreach (var item in AllItems(form))
        {
            if (item.HasPhoto && !_storage.Exists(item.PhotoFileName))
            {
                item.PhotoFileName = null;
                item.PhotoSizeBytes = null;
                cleared++;
            }
        }
        return cleared;
    }

    private static IEnumerable<FormItem> AllItems(DocumentationForm form) =>
        new[] { form.Injector, form.Robot, form.Mold, form.InjectorParameters }
            .Concat(form.Grippers).Concat(form.Peripherals);
}
