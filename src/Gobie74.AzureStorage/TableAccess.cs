// TableAccess.cs

namespace Gobie74.AzureStorage;

using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Azure;
using Azure.Data.Tables;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Generic wrapper for Azure Table access.
/// </summary>
/// <remarks>
/// This class doesn't work in trimmed or native AOT apps, because Azure.Data.Tables uses reflection to map
/// entities and serialize requests. Its constructors are marked so those apps get a build warning.
/// </remarks>
/// <typeparam name="T">The type to access from the table.</typeparam>
public partial class TableAccess<T> : IDisposable, ITableAccess<T>
    where T : class, ITableEntity, new()
{
    /// <summary> The warning shown to apps that trim unused code. </summary>
    private const string TrimmingMessage =
        "Azure.Data.Tables uses reflection to map entities and serialize requests, which trimming can break.";

    /// <summary> The warning shown to apps compiled with native AOT. </summary>
    private const string AotMessage =
        "Azure.Data.Tables creates generic types at runtime to map entities, which native AOT doesn't support.";

    /// <summary> Logging provider. </summary>
    private readonly ILogger<TableAccess<T>> logger;

    /// <summary> The table name. </summary>
    private readonly string tableName;

    /// <summary> To detect redundant calls. </summary>
    private bool disposedValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="TableAccess{T}"/> class.
    /// </summary>
    /// <param name="table">The table to access.</param>
    /// <param name="logger">An optional logger.</param>
    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(AotMessage)]
    public TableAccess(TableClient table, ILogger<TableAccess<T>>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(table);

        this.logger = logger ?? NullLogger<TableAccess<T>>.Instance;

        this.LogTrace("Table access logging is available.");

        this.TableClient = table;
        this.tableName = table.Name;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TableAccess{T}"/> class.
    /// </summary>
    /// <param name="connectionString">The Azure table connection string.</param>
    /// <param name="tableName">The name of the table to use for storage.</param>
    /// <param name="logger">An optional logger.</param>
    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(AotMessage)]
    public TableAccess(string connectionString, string tableName, ILogger<TableAccess<T>>? logger = null)
        : this(new TableClient(connectionString, tableName), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TableAccess{T}"/> class from a
    /// <see cref="TableServiceClient"/>, such as one registered with <c>AddAzureClients</c> or created by
    /// <c>IAzureClientFactory&lt;TableServiceClient&gt;</c>.
    /// </summary>
    /// <param name="serviceClient">The table service client for the storage account.</param>
    /// <param name="tableName">The name of the table to use for storage.</param>
    /// <param name="logger">An optional logger.</param>
    [RequiresUnreferencedCode(TrimmingMessage)]
    [RequiresDynamicCode(AotMessage)]
    public TableAccess(
        TableServiceClient serviceClient,
        string tableName,
        ILogger<TableAccess<T>>? logger = null)
        : this(GetTableClient(serviceClient, tableName), logger)
    {
    }

    /// <summary> Gets or sets the table to read from. </summary>
    protected internal TableClient TableClient { get; set; }

    /// <summary>
    /// Dispose of managed and unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Add an entity. Adding a null entity is a no-op and returns <see cref="Success"/>.
    /// </summary>
    /// <param name="entity">The entity to add.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the entity was added, or
    /// <see cref="StorageFailure"/> if table storage returned an error, such as 409 when the entity already exists.
    /// </returns>
    public virtual async Task<Result> AddAsync(T? entity, CancellationToken cancellationToken = default)
    {
        if (entity is null)
        {
            this.LogNullEntity("insertion");
            return new Success();
        }

        Result created = await this.CreateIfNotExistsAsync(cancellationToken);

        if (created is StorageFailure createFailure)
        {
            return createFailure;
        }

        this.LogTrace("Inserting entity");

        return await this.ExecuteAsync(() => this.TableClient.AddEntityAsync(entity, cancellationToken));
    }

    /// <summary>
    /// Get a single entity based on its partition and row keys.
    /// </summary>
    /// <param name="partitionKey">The partition key.</param>
    /// <param name="rowKey">The row key.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding the entity, <see cref="NotFound"/> if there is no entity with those keys
    /// or either key is empty, or <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    public virtual async Task<Result<T>> GetSingleAsync(
        string partitionKey,
        string rowKey,
        CancellationToken cancellationToken = default)
    {
        this.LogKeys(partitionKey, rowKey);

        if (string.IsNullOrWhiteSpace(partitionKey) || string.IsNullOrWhiteSpace(rowKey))
        {
            return new NotFound(partitionKey, rowKey);
        }

        Result created = await this.CreateIfNotExistsAsync(cancellationToken);

        if (created is StorageFailure createFailure)
        {
            return createFailure;
        }

        try
        {
            NullableResponse<T> response = await this.TableClient.GetEntityIfExistsAsync<T>(
                partitionKey,
                rowKey,
                cancellationToken: cancellationToken);

            if (response.HasValue && response.Value is T entity)
            {
                return entity;
            }

            return new NotFound(partitionKey, rowKey);
        }
        catch (RequestFailedException ex)
        {
            return this.ToFailure(ex);
        }
    }

    /// <summary>
    /// Insert or Replace an entity. Passing a null entity is a no-op and returns <see cref="Success"/>.
    /// </summary>
    /// <param name="entity">The entity to insert or replace.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the entity was stored, or
    /// <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    public virtual async Task<Result> InsertOrReplaceAsync(T? entity, CancellationToken cancellationToken = default)
    {
        if (entity is null)
        {
            this.LogNullEntity("insert or update");
            return new Success();
        }

        Result created = await this.CreateIfNotExistsAsync(cancellationToken);

        if (created is StorageFailure createFailure)
        {
            return createFailure;
        }

        return await this.ExecuteAsync(
            () => this.TableClient.UpsertEntityAsync(entity, TableUpdateMode.Replace, cancellationToken));
    }

    /// <summary>
    /// Delete an entity. Deleting a null entity or an entity that does not exist is a no-op and returns
    /// <see cref="Success"/>.
    /// </summary>
    /// <param name="entity">The entity to delete.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the entity was deleted or didn't exist, or
    /// <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    public virtual async Task<Result> DeleteAsync(T? entity, CancellationToken cancellationToken = default)
    {
        if (entity is null)
        {
            this.LogNullEntity("delete");
            return new Success();
        }

        Result created = await this.CreateIfNotExistsAsync(cancellationToken);

        if (created is StorageFailure createFailure)
        {
            return createFailure;
        }

        Result deleted = await this.ExecuteAsync(
            () => this.TableClient.DeleteEntityAsync(entity.PartitionKey, entity.RowKey, ETag.All, cancellationToken));

        if (deleted is StorageFailure { Status: 404 })
        {
            return new Success();
        }

        return deleted;
    }

    /// <summary>
    /// Find the first row that has a given property value.
    /// </summary>
    /// <param name="rowKey">The row key.</param>
    /// <param name="propertyName">The property to search on.</param>
    /// <param name="propertyValue">The value of the property.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding the first matching entity, <see cref="NotFound"/> if no row matches or
    /// any argument is empty, or <see cref="StorageFailure"/> if table storage returned an error. The
    /// <see cref="NotFound.PartitionKey"/> is <see langword="null"/>, because the search spans all partitions.
    /// </returns>
    public virtual async Task<Result<T>> FindFirstRowWithPropertyAsync(
        string rowKey,
        string propertyName,
        string propertyValue,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rowKey)
            || string.IsNullOrWhiteSpace(propertyName)
            || string.IsNullOrWhiteSpace(propertyValue))
        {
            return new NotFound(null, rowKey);
        }

        Result created = await this.CreateIfNotExistsAsync(cancellationToken);

        if (created is StorageFailure createFailure)
        {
            return createFailure;
        }

        // Property names cannot be parameterized; values are escaped by CreateQueryFilter.
        var rowFilter = TableClient.CreateQueryFilter($"RowKey eq {rowKey}");
        var valueFilter = TableClient.CreateQueryFilter($"{propertyValue}");
        var filter = $"{rowFilter} and {propertyName} eq {valueFilter}";

        try
        {
            await foreach (T item in this.TableClient.QueryAsync<T>(
                filter,
                maxPerPage: 1,
                cancellationToken: cancellationToken))
            {
                return item;
            }

            return new NotFound(null, rowKey);
        }
        catch (RequestFailedException ex)
        {
            return this.ToFailure(ex);
        }
    }

    /// <summary>
    /// Find all the items with a given partition key.
    /// </summary>
    /// <param name="partitionKey">The partition key.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding a readonly collection of all the items in the partition, which is empty
    /// if there are none or the key is empty, or <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    public async Task<Result<IReadOnlyCollection<T>>> FindAllByPartitionKeyAsync(
        string partitionKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(partitionKey))
        {
            return ReadOnlyCollection<T>.Empty;
        }

        return await this.QueryAllAsync(
            TableClient.CreateQueryFilter($"PartitionKey eq {partitionKey}"),
            cancellationToken);
    }

    /// <summary>
    /// Find all the items with a given row key.
    /// </summary>
    /// <param name="rowKey">The row key.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding a readonly collection of all the items with the given row key, which is
    /// empty if there are none or the key is empty, or <see cref="StorageFailure"/> if table storage returned an
    /// error.
    /// </returns>
    public async Task<Result<IReadOnlyCollection<T>>> FindAllByRowKeyAsync(
        string rowKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rowKey))
        {
            return ReadOnlyCollection<T>.Empty;
        }

        return await this.QueryAllAsync(TableClient.CreateQueryFilter($"RowKey eq {rowKey}"), cancellationToken);
    }

    /// <summary>
    /// Dispose of managed and unmanaged resources.
    /// </summary>
    /// <param name="disposing">True if called from Dispose, false during finalizer.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (!this.disposedValue)
        {
            this.disposedValue = true;
        }
    }

    /// <summary>
    /// Create the table if it doesn't already exist.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the table exists, or <see cref="StorageFailure"/> if
    /// table storage returned an error.
    /// </returns>
    protected virtual async Task<Result> CreateIfNotExistsAsync(CancellationToken cancellationToken)
    {
        this.LogEnsureTable(this.tableName);

        try
        {
            await this.TableClient.CreateIfNotExistsAsync(cancellationToken);
            return new Success();
        }
        catch (RequestFailedException ex)
        {
            return this.ToFailure(ex);
        }
    }

    private static TableClient GetTableClient(TableServiceClient serviceClient, string tableName)
    {
        ArgumentNullException.ThrowIfNull(serviceClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);

        return serviceClient.GetTableClient(tableName);
    }

    private async Task<Result<IReadOnlyCollection<T>>> QueryAllAsync(
        string filter,
        CancellationToken cancellationToken)
    {
        Result created = await this.CreateIfNotExistsAsync(cancellationToken);

        if (created is StorageFailure createFailure)
        {
            return createFailure;
        }

        List<T> results = [];

        try
        {
            await foreach (T item in this.TableClient.QueryAsync<T>(filter, cancellationToken: cancellationToken))
            {
                results.Add(item);
            }
        }
        catch (RequestFailedException ex)
        {
            return this.ToFailure(ex);
        }

        return results.AsReadOnly();
    }

    private async Task<Result> ExecuteAsync(Func<Task<Response>> operation)
    {
        try
        {
            Response response = await operation();
            return this.ToResult(response.Status);
        }
        catch (RequestFailedException ex)
        {
            return this.ToFailure(ex);
        }
    }

    private Result ToResult(int status)
    {
        if (status >= 200 && status < 300)
        {
            this.LogStatus(status);
            return new Success();
        }

        this.LogStatusError(status);
        return new StorageFailure(status, $"HttpStatusCode returned is {status}");
    }

    private StorageFailure ToFailure(RequestFailedException exception)
    {
        this.LogStatusError(exception.Status);
        return new StorageFailure(exception.Status, exception.Message);
    }

    [LoggerMessage(Level = LogLevel.Trace, Message = "{Message}")]
    private partial void LogTrace(string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Null value passed as {Operation} parameter, returning early.")]
    private partial void LogNullEntity(string operation);

    [LoggerMessage(
        Level = LogLevel.Trace,
        Message = "Supplied partition key {PartitionKey}, supplied row key {RowKey}.")]
    private partial void LogKeys(string partitionKey, string rowKey);

    [LoggerMessage(Level = LogLevel.Trace, Message = "Ensuring table {TableName} exists.")]
    private partial void LogEnsureTable(string tableName);

    [LoggerMessage(Level = LogLevel.Trace, Message = "Return code is {StatusCode}")]
    private partial void LogStatus(int statusCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "HttpStatusCode returned is {StatusCode}")]
    private partial void LogStatusError(int statusCode);
}
