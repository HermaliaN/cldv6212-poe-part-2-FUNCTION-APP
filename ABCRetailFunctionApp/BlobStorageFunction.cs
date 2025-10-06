using System.Net;
using System.Text.Json;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace ABCRetailFunctionApp;

public class BlobStorageFunction
{
    private readonly BlobServiceClient _blobService;
    private readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public record BlobUploadRequest(string FileName, string Base64Data);

    public BlobStorageFunction(BlobServiceClient blobService)
    {
        _blobService = blobService;
    }

    [Function("UploadProductImage")]
    public async Task<HttpResponseData> UploadProductImage(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "blob/product/upload")] HttpRequestData req)
    {
        var json = await new StreamReader(req.Body).ReadToEndAsync();
        var data = JsonSerializer.Deserialize<BlobUploadRequest>(json, _json);

        var container = _blobService.GetBlobContainerClient("product-images");
        await container.CreateIfNotExistsAsync();

        var blob = container.GetBlobClient(data!.FileName);
        var bytes = Convert.FromBase64String(data.Base64Data);
        using var stream = new MemoryStream(bytes);

        await blob.UploadAsync(stream, overwrite: true);

        return await CreateJsonResponse(req, new { message = "Image uploaded.", blobUrl = blob.Uri });
    }

    private async Task<HttpResponseData> CreateJsonResponse(HttpRequestData req, object obj)
    {
        var res = req.CreateResponse(HttpStatusCode.OK);
        await res.WriteStringAsync(JsonSerializer.Serialize(obj, _json));
        return res;
    }
}
