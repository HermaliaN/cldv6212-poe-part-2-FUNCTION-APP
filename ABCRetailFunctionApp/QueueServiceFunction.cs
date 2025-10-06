using System.Net;
using System.Text.Json;
using Azure.Data.Tables;
using Azure.Storage.Queues;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace ABCRetailFunctionApp;

public class QueueServiceFunction
{
    private readonly QueueServiceClient _queueService;
    private readonly TableServiceClient _tableService;
    private readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public QueueServiceFunction(QueueServiceClient queueService, TableServiceClient tableService)
    {
        _queueService = queueService;
        _tableService = tableService;
    }

    [Function("AddOrderToQueue")]
    public async Task<HttpResponseData> AddOrderToQueue(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "queue/order")] HttpRequestData req)
    {
        var body = await new StreamReader(req.Body).ReadToEndAsync();
        var queue = _queueService.GetQueueClient("orders-queue");
        await queue.CreateIfNotExistsAsync();
        await queue.SendMessageAsync(body);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteStringAsync("Order queued successfully.");
        return response;
    }

    [Function("ProcessOrderQueue")]
    public async Task ProcessOrderQueue(
        [QueueTrigger("orders-queue")] string message,
        FunctionContext context)
    {
        var log = context.GetLogger("ProcessOrderQueue");

        try
        {
            var order = JsonSerializer.Deserialize<TableEntity>(message, _json);

            var table = _tableService.GetTableClient("Order");
            await table.CreateIfNotExistsAsync();
            await table.AddEntityAsync(order!);

            log.LogInformation($"Order processed for: {order?["CustomerId"]}");
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Error processing queue message");
            throw;
        }
    }
}