namespace StreamCircle.App.Application.Abstractions;
public interface IAzureBlobStorageService
{
    public Task<bool> InsertFile(string container, string[] files);
    public Task<bool> DeleteFile(string container, string[] files);
}
