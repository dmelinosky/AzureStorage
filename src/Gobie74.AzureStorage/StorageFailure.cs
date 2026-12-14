// StorageFailure.cs

namespace Gobie74.AzureStorage;

/// <summary>
/// A <see cref="Result"/> and <see cref="Result{T}"/> case for a table storage call that returned a
/// non-success status.
/// </summary>
/// <param name="Status">The HTTP status code returned by table storage.</param>
/// <param name="Message">A message describing the failure.</param>
public sealed record StorageFailure(int Status, string Message);
