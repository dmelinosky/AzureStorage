// TestEntity.cs

namespace Gobie74.AzureStorage.IntegrationTests;

using Azure;
using Azure.Data.Tables;

/// <summary>
/// An entity to put into table storage to test with.
/// </summary>
public sealed class TestEntity : ITableEntity
{
    /// <inheritdoc/>
    public string PartitionKey { get; set; } = string.Empty;

    /// <inheritdoc/>
    public string RowKey { get; set; } = string.Empty;

    /// <inheritdoc/>
    public DateTimeOffset? Timestamp { get; set; }

    /// <inheritdoc/>
    public ETag ETag { get; set; }

    /// <summary>
    /// Gets or sets the name of the entity.
    /// </summary>
    public string Name { get; set; } = string.Empty;
}
