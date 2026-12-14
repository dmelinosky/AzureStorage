// Result{T}.cs

namespace Gobie74.AzureStorage;

using System.Diagnostics.CodeAnalysis;

/// <summary>
/// The outcome of a table storage operation: the value on success, <see cref="NotFound"/> when the entity
/// doesn't exist, or <see cref="StorageFailure"/> when table storage returned an error.
/// </summary>
/// <remarks>
/// Each case type converts implicitly to a <see cref="Result{T}"/>, and a <c>switch</c> over the three cases
/// is checked for exhaustiveness by the compiler.
/// </remarks>
/// <typeparam name="T">The type of the value returned on success.</typeparam>
public readonly union Result<T>(T, NotFound, StorageFailure)
{
    /// <summary>
    /// Gets a value indicating whether the operation succeeded and holds a value.
    /// </summary>
    public bool IsSuccess => this.Value is T;

    /// <summary>
    /// Gets the value when the operation succeeded.
    /// </summary>
    /// <param name="value">The value on success; otherwise the default value of <typeparamref name="T"/>.</param>
    /// <returns><see langword="true"/> if the operation succeeded; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// The compiler calls this method when it pattern matches a <see cref="Result{T}"/> against
    /// <typeparamref name="T"/>, so it must test <see cref="System.Runtime.CompilerServices.IUnion.Value"/>
    /// directly. Matching on <c>this</c> here would call this method again.
    /// </remarks>
    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (this.Value is T success)
        {
            value = success;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Maps each case to a result.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="onSuccess">Called with the value on success.</param>
    /// <param name="onNotFound">Called when the entity wasn't found.</param>
    /// <param name="onFailure">Called when table storage returned an error.</param>
    /// <returns>The result of the function for the case this instance holds.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown if this instance is <see langword="default"/> and holds no case.
    /// </exception>
    public TResult Match<TResult>(
        Func<T, TResult> onSuccess,
        Func<NotFound, TResult> onNotFound,
        Func<StorageFailure, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onNotFound);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this.Value switch
        {
            T success => onSuccess(success),
            NotFound notFound => onNotFound(notFound),
            StorageFailure failure => onFailure(failure),
            _ => throw new InvalidOperationException("The result holds no value."),
        };
    }
}
