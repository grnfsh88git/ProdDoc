using ProdDoc.Tests.TestSupport;
using ProdDoc.Web.Models.Forms;
using ProdDoc.Web.Services.Photos;

namespace ProdDoc.Tests.Services;

public class FormPhotoServiceTests
{
    private readonly FakePhotoStorage _storage = new();
    private readonly FormPhotoService _service;

    public FormPhotoServiceTests() => _service = new FormPhotoService(_storage);

    private static MemoryStream Upload() => new(new byte[10]);

    [Fact]
    public async Task Attach_SetsPhotoOnItem()
    {
        var item = new FormItem();

        var result = await _service.AttachAsync(item, Upload());

        Assert.True(result.Success);
        Assert.Equal(result.Value!.FileName, item.PhotoFileName);
        Assert.Equal(123, item.PhotoSizeBytes);
        Assert.True(_storage.Exists(item.PhotoFileName));
    }

    [Fact]
    public async Task Attach_ReplacesPhoto_AndDeletesOldFile()
    {
        var item = new FormItem();
        await _service.AttachAsync(item, Upload());
        var oldName = item.PhotoFileName!;

        await _service.AttachAsync(item, Upload());

        Assert.NotEqual(oldName, item.PhotoFileName);
        Assert.False(_storage.Exists(oldName));
        Assert.True(_storage.Exists(item.PhotoFileName));
    }

    [Fact]
    public async Task Attach_WhenSaveFails_KeepsOldPhoto()
    {
        var item = new FormItem();
        await _service.AttachAsync(item, Upload());
        var oldName = item.PhotoFileName!;

        _storage.FailNextSave = true;
        var result = await _service.AttachAsync(item, Upload());

        Assert.False(result.Success);
        Assert.Equal(oldName, item.PhotoFileName);
        Assert.True(_storage.Exists(oldName));
    }

    [Fact]
    public async Task Remove_ClearsItem_AndDeletesFile()
    {
        var item = new FormItem();
        await _service.AttachAsync(item, Upload());
        var name = item.PhotoFileName!;

        _service.Remove(item);

        Assert.Null(item.PhotoFileName);
        Assert.Null(item.PhotoSizeBytes);
        Assert.False(_storage.Exists(name));
    }

    [Fact]
    public void ClearMissingPhotos_ClearsOnlyReferencesToMissingFiles()
    {
        _storage.Files.Add("2026-12/exists.jpg");
        var form = TestForms.Valid();
        form.Injector.PhotoFileName = "2026-12/exists.jpg";
        var gripper = TestForms.Gripper("1", "chwytak");
        gripper.PhotoFileName = "2026-12/missing.jpg";
        form.Grippers.Add(gripper);

        var cleared = _service.ClearMissingPhotos(form);

        Assert.Equal(1, cleared);
        Assert.Equal("2026-12/exists.jpg", form.Injector.PhotoFileName);
        Assert.Null(gripper.PhotoFileName);
    }
}
