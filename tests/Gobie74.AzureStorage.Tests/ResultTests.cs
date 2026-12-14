// ResultTests.cs

namespace Gobie74.AzureStorage.Tests;

public sealed class ResultTests
{
    [Test]
    public async Task When_the_result_holds_success_it_is_a_success()
    {
        Result sut = new Success();

        var isSuccess = sut.IsSuccess;

        await Assert.That(isSuccess).IsTrue();
    }

    [Test]
    public async Task When_the_result_is_default_it_holds_no_case_and_is_not_a_success()
    {
        Result sut = default;

        var isSuccess = sut.IsSuccess;

        await Assert.That(isSuccess).IsFalse();
    }

    [Test]
    public async Task When_the_result_holds_not_found_it_is_not_a_success()
    {
        Result sut = new NotFound("partition", "row");

        var isSuccess = sut.IsSuccess;

        await Assert.That(isSuccess).IsFalse();
    }

    [Test]
    public async Task When_the_result_holds_a_storage_failure_it_is_not_a_success()
    {
        Result sut = new StorageFailure(500, "boom");

        var isSuccess = sut.IsSuccess;

        await Assert.That(isSuccess).IsFalse();
    }

    [Test]
    public async Task When_matching_the_function_for_the_held_case_is_called()
    {
        // Arrange
        Result success = new Success();
        Result notFound = new NotFound("partition", "row");
        Result failure = new StorageFailure(500, "boom");

        // Act
        (string, string, string) described = (Describe(success), Describe(notFound), Describe(failure));

        // Assert
        await Assert.That(described).IsEqualTo(("success", "not found partition/row", "failure 500"));
    }

    [Test]
    public async Task When_matching_a_default_result_an_invalid_operation_exception_is_thrown()
    {
        Result sut = default;

        string Act() => Describe(sut);

        await Assert.That((Func<string>)Act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task When_switching_on_the_result_the_held_case_is_selected()
    {
        // Arrange
        Result sut = new Success();

        // Act
        var status = sut switch
        {
            Success => 204,
            NotFound => 404,
            StorageFailure failure => failure.Status,
        };

        // Assert
        await Assert.That(status).IsEqualTo(204);
    }

    private static string Describe(Result result) => result.Match(
        _ => "success",
        notFound => $"not found {notFound.PartitionKey}/{notFound.RowKey}",
        failure => $"failure {failure.Status}");
}
