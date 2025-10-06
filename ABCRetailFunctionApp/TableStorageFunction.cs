using System.Net;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using ABCRetail_st10439427.Models;

namespace ABCRetailFunctionApp;

public class TableStorageFunction
{
    private readonly TableServiceClient _tableService;
    private readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };
    private readonly ILogger<TableStorageFunction> _logger;

    public TableStorageFunction(TableServiceClient tableService, ILogger<TableStorageFunction> logger)
    {
        _tableService = tableService;
        _logger = logger;
    }

    [Function("TableStorageFunction")]
    public async Task<HttpResponseData> RunAsync(
         [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", "put", "delete",
        Route = "table/{entityType}/{partitionKey?}/{rowKey?}")]
        HttpRequestData req, string entityType, string? partitionKey, string? rowKey)
    {
        _logger.LogInformation("Processing {Method} request for entityType: {EntityType}, partitionKey: {PartitionKey}, rowKey: {RowKey}",
            req.Method, entityType, partitionKey ?? "null", rowKey ?? "null");

        var table = _tableService.GetTableClient(entityType);
        await table.CreateIfNotExistsAsync();

        switch (req.Method.ToUpperInvariant())
        {
            // get entities (index and details)
            case "GET":
                if (partitionKey != null && rowKey != null)
                {
                    try
                    {
                        if (entityType == "Customer")
                        {
                            var entity = await table.GetEntityAsync<Customer>(partitionKey, rowKey);
                            return await CreateJsonResponse(req, entity.Value);
                        }
                        else
                        {
                            var entity = await table.GetEntityAsync<TableEntity>(partitionKey, rowKey);
                            return await CreateJsonResponse(req, entity.Value);
                        }
                    }
                    catch (RequestFailedException ex)
                    {
                        _logger.LogError(ex, "Failed to get entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, partitionKey, rowKey);
                        return await CreateJsonResponse(req, new { error = "Entity not found." }, HttpStatusCode.NotFound);
                    }
                }
                else
                {
                    var list = table.Query<TableEntity>().ToList();
                    return await CreateJsonResponse(req, list);
                }

            // adding a new entity (create)
            case "POST":
                var createJson = await new StreamReader(req.Body).ReadToEndAsync();
                _logger.LogInformation("POST request body: {RequestBody}", createJson);

                if (string.IsNullOrEmpty(createJson))
                {
                    _logger.LogWarning("Empty request body for POST {EntityType}", entityType);
                    return await CreateJsonResponse(req, new { error = "Request body is empty." }, HttpStatusCode.BadRequest);
                }

                ITableEntity newEntity;
                try
                {
                    if (entityType == "Customer")
                    {
                        var customer = JsonSerializer.Deserialize<Customer>(createJson, _json);
                        if (customer == null)
                        {
                            _logger.LogWarning("Deserialized Customer entity is null for POST {EntityType}", entityType);
                            return await CreateJsonResponse(req, new { error = "Failed to deserialize Customer entity." }, HttpStatusCode.BadRequest);
                        }
                        _logger.LogInformation("Deserialized Customer: PartitionKey={PartitionKey}, RowKey={RowKey}, CustomerName={CustomerName}",
                            customer.PartitionKey, customer.RowKey, customer.CustomerName ?? "null");
                        if (string.IsNullOrEmpty(customer.PartitionKey))
                            customer.PartitionKey = "CustomerPartition";
                        if (string.IsNullOrEmpty(customer.RowKey))
                            customer.RowKey = Guid.NewGuid().ToString();
                        newEntity = customer;
                    }
                    else
                    {
                        newEntity = JsonSerializer.Deserialize<TableEntity>(createJson, _json);
                        if (newEntity == null)
                        {
                            _logger.LogWarning("Deserialized TableEntity is null for POST {EntityType}", entityType);
                            return await CreateJsonResponse(req, new { error = "Failed to deserialize entity." }, HttpStatusCode.BadRequest);
                        }
                        if (string.IsNullOrEmpty(newEntity.PartitionKey))
                            newEntity.PartitionKey = "DefaultPartition";
                        if (string.IsNullOrEmpty(newEntity.RowKey))
                            newEntity.RowKey = Guid.NewGuid().ToString();
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Failed to deserialize request body for POST {EntityType}", entityType);
                    return await CreateJsonResponse(req, new { error = "Invalid request body format: " + ex.Message }, HttpStatusCode.BadRequest);
                }

                if (string.IsNullOrEmpty(newEntity.PartitionKey) || string.IsNullOrEmpty(newEntity.RowKey))
                {
                    _logger.LogWarning("Missing PartitionKey or RowKey for POST {EntityType}. PartitionKey: {PartitionKey}, RowKey: {RowKey}",
                        entityType, newEntity.PartitionKey ?? "null", newEntity.RowKey ?? "null");
                    return await CreateJsonResponse(req, new { error = "PartitionKey and RowKey are required and cannot be null." }, HttpStatusCode.BadRequest);
                }

                try
                {
                    await table.AddEntityAsync(newEntity);
                    _logger.LogInformation("Successfully created entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, newEntity.PartitionKey, newEntity.RowKey);
                    return await CreateJsonResponse(req, new { message = "Entity created." });
                }
                catch (RequestFailedException ex)
                {
                    _logger.LogError(ex, "Failed to add entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, newEntity.PartitionKey, newEntity.RowKey);
                    return await CreateJsonResponse(req, new { error = ex.Message }, HttpStatusCode.InternalServerError);
                }

            // update entity (edit)
            case "PUT":
                var updateJson = await new StreamReader(req.Body).ReadToEndAsync();
                _logger.LogInformation("PUT request body: {RequestBody}", updateJson);

                if (string.IsNullOrEmpty(updateJson))
                {
                    _logger.LogWarning("Empty request body for PUT {EntityType}", entityType);
                    return await CreateJsonResponse(req, new { error = "Request body is empty." }, HttpStatusCode.BadRequest);
                }

                ITableEntity updateEntity;
                try
                {
                    if (entityType == "Customer")
                    {
                        var customer = JsonSerializer.Deserialize<Customer>(updateJson, _json);
                        if (customer == null)
                        {
                            _logger.LogWarning("Deserialized Customer entity is null for PUT {EntityType}", entityType);
                            return await CreateJsonResponse(req, new { error = "Failed to deserialize Customer entity." }, HttpStatusCode.BadRequest);
                        }
                        _logger.LogInformation("Deserialized Customer: PartitionKey={PartitionKey}, RowKey={RowKey}, CustomerName={CustomerName}",
                            customer.PartitionKey, customer.RowKey, customer.CustomerName ?? "null");
                        if (string.IsNullOrEmpty(customer.PartitionKey))
                            customer.PartitionKey = "CustomerPartition";
                        if (string.IsNullOrEmpty(customer.RowKey))
                            customer.RowKey = Guid.NewGuid().ToString();
                        updateEntity = customer;
                    }
                    else
                    {
                        updateEntity = JsonSerializer.Deserialize<TableEntity>(updateJson, _json);
                        if (updateEntity == null)
                        {
                            _logger.LogWarning("Deserialized TableEntity is null for PUT {EntityType}", entityType);
                            return await CreateJsonResponse(req, new { error = "Failed to deserialize entity." }, HttpStatusCode.BadRequest);
                        }
                        if (string.IsNullOrEmpty(updateEntity.PartitionKey))
                            updateEntity.PartitionKey = "DefaultPartition";
                        if (string.IsNullOrEmpty(updateEntity.RowKey))
                            updateEntity.RowKey = Guid.NewGuid().ToString();
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Failed to deserialize request body for PUT {EntityType}", entityType);
                    return await CreateJsonResponse(req, new { error = "Invalid request body format: " + ex.Message }, HttpStatusCode.BadRequest);
                }

                if (string.IsNullOrEmpty(updateEntity.PartitionKey) || string.IsNullOrEmpty(updateEntity.RowKey))
                {
                    _logger.LogWarning("Missing PartitionKey or RowKey for PUT {EntityType}. PartitionKey: {PartitionKey}, RowKey: {RowKey}",
                        entityType, updateEntity.PartitionKey ?? "null", updateEntity.RowKey ?? "null");
                    return await CreateJsonResponse(req, new { error = "PartitionKey and RowKey are required and cannot be null." }, HttpStatusCode.BadRequest);
                }

                try
                {
                    await table.UpsertEntityAsync(updateEntity);
                    _logger.LogInformation("Successfully updated entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, updateEntity.PartitionKey, updateEntity.RowKey);
                    return await CreateJsonResponse(req, new { message = "Entity updated." });
                }
                catch (RequestFailedException ex)
                {
                    _logger.LogError(ex, "Failed to update entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, updateEntity.PartitionKey, updateEntity.RowKey);
                    return await CreateJsonResponse(req, new { error = ex.Message }, HttpStatusCode.InternalServerError);
                }

            // delete entity (delete)
            case "DELETE":
                if (partitionKey == null || rowKey == null)
                {
                    _logger.LogWarning("Missing PartitionKey or RowKey for DELETE {EntityType}", entityType);
                    return await CreateJsonResponse(req, new { error = "PartitionKey and RowKey are required and cannot be null." }, HttpStatusCode.BadRequest);
                }

                try
                {
                    await table.DeleteEntityAsync(partitionKey, rowKey);
                    _logger.LogInformation("Successfully deleted entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, partitionKey, rowKey);
                    return await CreateJsonResponse(req, new { message = "Entity deleted." });
                }
                catch (RequestFailedException ex)
                {
                    _logger.LogError(ex, "Failed to delete entity for {EntityType}/{PartitionKey}/{RowKey}", entityType, partitionKey, rowKey);
                    return await CreateJsonResponse(req, new { error = ex.Message }, HttpStatusCode.NotFound);
                }

            default:
                _logger.LogWarning("Unsupported method {Method} for {EntityType}", req.Method, entityType);
                return await CreateJsonResponse(req, new { error = "Unsupported method." }, HttpStatusCode.MethodNotAllowed);
        }
    }

    private async Task<HttpResponseData> CreateJsonResponse(HttpRequestData req, object data, HttpStatusCode status = HttpStatusCode.OK)
    {
        var res = req.CreateResponse(status);
        await res.WriteStringAsync(JsonSerializer.Serialize(data, _json));
        return res;
    }
}