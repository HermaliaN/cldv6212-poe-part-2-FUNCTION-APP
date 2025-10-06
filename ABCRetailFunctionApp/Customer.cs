using System.Text.Json.Serialization;
using Azure;
using Azure.Data.Tables;

namespace ABCRetail_st10439427.Models;

public class Customer : ITableEntity
{
    [JsonPropertyName("partitionKey")]
    public string PartitionKey { get; set; } = null!;

    [JsonPropertyName("rowKey")]
    public string RowKey { get; set; } = null!;

    [JsonPropertyName("customerName")]
    public string CustomerName { get; set; } = null!;

    [JsonPropertyName("customerSurname")]
    public string CustomerSurname { get; set; } = null!;

    [JsonPropertyName("customerPhone")]
    public string CustomerPhone { get; set; } = null!;

    [JsonPropertyName("timestamp")]
    public DateTimeOffset? Timestamp { get; set; }

    [JsonPropertyName("eTag")]
    public ETag ETag { get; set; }
}