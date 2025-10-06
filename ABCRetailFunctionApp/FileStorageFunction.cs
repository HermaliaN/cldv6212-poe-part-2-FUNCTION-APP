using System.Net;
using System.Text.Json;
using Azure;
using Azure.Storage.Files.Shares;
using Azure.Storage.Files.Shares.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace ABCRetail.Functions;

public class FileStorageFunction
{
    private readonly ShareServiceClient _shareServiceClient;
    private readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public record FileUploadRequest(string FileName, string Base64Data);

    public FileStorageFunction(ShareServiceClient shareServiceClient)
    {
        _shareServiceClient = shareServiceClient;
    }

    //upload
    [Function("UploadContract")]
    public async Task<HttpResponseData> UploadContract(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "fileshare/upload")] HttpRequestData req)
    {
        var json = await new StreamReader(req.Body).ReadToEndAsync();
        var data = JsonSerializer.Deserialize<FileUploadRequest>(json, _json);

        if (data == null || string.IsNullOrEmpty(data.FileName) || string.IsNullOrEmpty(data.Base64Data))
        {
            return await CreateJsonResponse(req, new { error = "Invalid request body" }, HttpStatusCode.BadRequest);
        }

        var share = _shareServiceClient.GetShareClient("customer-contracts");
        await share.CreateIfNotExistsAsync();
        var rootDir = share.GetRootDirectoryClient();

        var fileClient = rootDir.GetFileClient(data.FileName);
        var bytes = Convert.FromBase64String(data.Base64Data);

        using var stream = new MemoryStream(bytes);
        await fileClient.CreateAsync(stream.Length);
        await fileClient.UploadRangeAsync(
            new HttpRange(0, stream.Length),
            stream);

        return await CreateJsonResponse(req, new { message = $"File '{data.FileName}' uploaded successfully." });
    }

    //download
    [Function("DownloadContract")]
    public async Task<HttpResponseData> DownloadContract(
       [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "fileshare/download/{fileName}")] HttpRequestData req,
        string fileName)
    {
        var share = _shareServiceClient.GetShareClient("customercontracts");
        var rootDir = share.GetRootDirectoryClient();
        var fileClient = rootDir.GetFileClient(fileName);

        if (!await fileClient.ExistsAsync())
        {
            return await CreateJsonResponse(req, new { error = "File not found" }, HttpStatusCode.NotFound);
        }

        var download = await fileClient.DownloadAsync();
        using var ms = new MemoryStream();
        await download.Value.Content.CopyToAsync(ms);

        var base64 = Convert.ToBase64String(ms.ToArray());

        return await CreateJsonResponse(req, new
        {
            fileName,
            base64Data = base64
        });
    }

    //list
    [Function("ListContracts")]
    public async Task<HttpResponseData> ListContracts(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "fileshare/list")] HttpRequestData req)
    {
        var share = _shareServiceClient.GetShareClient("customer-contracts");
        await share.CreateIfNotExistsAsync();

        var rootDir = share.GetRootDirectoryClient();
        var files = new List<object>();

        await foreach (ShareFileItem item in rootDir.GetFilesAndDirectoriesAsync())
        {
            if (!item.IsDirectory)
            {
                var fileClient = rootDir.GetFileClient(item.Name);
                var properties = await fileClient.GetPropertiesAsync();

                files.Add(new
                {
                    name = item.Name,
                    size = properties.Value.ContentLength,
                    lastModified = properties.Value.LastModified
                });
            }
        }

        return await CreateJsonResponse(req, files);
    }

    //delete
    [Function("DeleteContract")]
    public async Task<HttpResponseData> DeleteContract(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "fileshare/delete/{fileName}")] HttpRequestData req,
        string fileName)
    {
        var share = _shareServiceClient.GetShareClient("customercontracts");
        var rootDir = share.GetRootDirectoryClient();
        var fileClient = rootDir.GetFileClient(fileName);

        if (!await fileClient.ExistsAsync())
        {
            return await CreateJsonResponse(req, new { error = "File not found" }, HttpStatusCode.NotFound);
        }

        await fileClient.DeleteAsync();

        return await CreateJsonResponse(req, new { message = $"File '{fileName}' deleted successfully." });
    }

    //helper
    private async Task<HttpResponseData> CreateJsonResponse(HttpRequestData req, object obj, HttpStatusCode code = HttpStatusCode.OK)
    {
        var res = req.CreateResponse(code);
        await res.WriteStringAsync(JsonSerializer.Serialize(obj, _json));
        return res;
    }
}
