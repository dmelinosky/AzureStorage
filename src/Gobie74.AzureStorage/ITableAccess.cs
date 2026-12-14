// ITableAccess.cs

namespace Gobie74.AzureStorage;

using Azure.Data.Tables;

/// <summary>
/// Interface to interact with Azure Table storage. Errors returned by table storage are reported as a
/// <see cref="StorageFailure"/> case of the returned result rather than thrown.
/// </summary>
/// <typeparam name="T">The type stored in the table.</typeparam>
public interface ITableAccess<T>
    where T : class, ITableEntity
{
    /// <summary>
    /// Add an entity.
    /// </summary>
    /// <param name="entity">The entity to add.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the entity was added, or
    /// <see cref="StorageFailure"/> if table storage returned an error, such as 409 when the entity already exists.
    /// </returns>
    Task<Result> AddAsync(T? entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete an entity. Deleting an entity that does not exist succeeds.
    /// </summary>
    /// <param name="entity">The entity to delete.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the entity was deleted or didn't exist, or
    /// <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    Task<Result> DeleteAsync(T? entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get a single entity given the partition and row keys.
    /// </summary>
    /// <param name="partitionKey">The partition key.</param>
    /// <param name="rowKey">The row key.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding the entity, <see cref="NotFound"/> if there is no entity with those keys,
    /// or <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    Task<Result<T>> GetSingleAsync(string partitionKey, string rowKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Insert or replace an entity.
    /// </summary>
    /// <param name="entity">The entity to insert or replace.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result"/> holding <see cref="Success"/> if the entity was stored, or
    /// <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    Task<Result> InsertOrReplaceAsync(T? entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Find the first row that has a given property value.
    /// </summary>
    /// <param name="rowKey">The row key.</param>
    /// <param name="propertyName">The property to search on.</param>
    /// <param name="propertyValue">The value of the property.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding the first matching entity, <see cref="NotFound"/> if no row matches, or
    /// <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    Task<Result<T>> FindFirstRowWithPropertyAsync(
        string rowKey,
        string propertyName,
        string propertyValue,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Find all the items with a given partition key.
    /// </summary>
    /// <param name="partitionKey">The partition key.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding a readonly collection of all the items in the partition, which is empty
    /// if there are none, or <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    Task<Result<IReadOnlyCollection<T>>> FindAllByPartitionKeyAsync(
        string partitionKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Find all the items with a given row key.
    /// </summary>
    /// <param name="rowKey">The row key.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> holding a readonly collection of all the items with the given row key, which is
    /// empty if there are none, or <see cref="StorageFailure"/> if table storage returned an error.
    /// </returns>
    Task<Result<IReadOnlyCollection<T>>> FindAllByRowKeyAsync(
        string rowKey,
        CancellationToken cancellationToken = default);
}
