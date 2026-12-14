// NotFound.cs

namespace Gobie74.AzureStorage;

/// <summary>
/// A <see cref="Result"/> and <see cref="Result{T}"/> case for an entity that isn't in the table.
/// </summary>
/// <param name="PartitionKey">
/// The partition key that was looked up, or <see langword="null"/> when the lookup spanned all partitions.
/// </param>
/// <param name="RowKey">The row key that was looked up.</param>
public sealed record NotFound(string? PartitionKey, string RowKey);
