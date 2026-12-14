// Result.cs

namespace Gobie74.AzureStorage;

/// <summary>
/// The outcome of a table storage operation that returns no value: <see cref="Success"/> when it succeeded,
/// <see cref="NotFound"/> when the entity doesn't exist, or <see cref="StorageFailure"/> when table storage
/// returned an error.
/// </summary>
/// <remarks>
/// Each case type converts implicitly to a <see cref="Result"/>, and a <c>switch</c> over the three cases
/// is checked for exhaustiveness by the compiler.
/// </remarks>
public readonly union Result(Success, NotFound, StorageFailure)
{
    /// <summary>
    /// Gets a value indicating whether the operation succeeded.
    /// </summary>
    public bool IsSuccess => this.Value is Success;

    /// <summary>
    /// Maps each case to a result.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="onSuccess">Called when the operation succeeded.</param>
    /// <param name="onNotFound">Called when the entity wasn't found.</param>
    /// <param name="onFailure">Called when table storage returned an error.</param>
    /// <returns>The result of the function for the case this instance holds.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown if this instance is <see langword="default"/> and holds no case.
    /// </exception>
    public TResult Match<TResult>(
        Func<Success, TResult> onSuccess,
        Func<NotFound, TResult> onNotFound,
        Func<StorageFailure, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onNotFound);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this.Value switch
        {
            Success success => onSuccess(success),
            NotFound notFound => onNotFound(notFound),
            StorageFailure failure => onFailure(failure),
            _ => throw new InvalidOperationException("The result holds no value."),
        };
    }
}
