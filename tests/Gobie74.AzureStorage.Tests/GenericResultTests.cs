// GenericResultTests.cs

namespace Gobie74.AzureStorage.Tests;

public sealed class GenericResultTests
{
    [Test]
    public async Task When_the_result_holds_a_value_it_is_a_success_and_the_value_can_be_read()
    {
        // Arrange
        Result<string> sut = "entity";

        // Act
        var hasValue = sut.TryGetValue(out var value);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(hasValue).IsTrue();
            await Assert.That(sut.IsSuccess).IsTrue();
            await Assert.That(value).IsEqualTo("entity");
        }
    }

    [Test]
    public async Task When_the_result_holds_not_found_it_is_not_a_success_and_has_no_value()
    {
        // Arrange
        Result<string> sut = new NotFound("partition", "row");

        // Act
        var hasValue = sut.TryGetValue(out var value);

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(hasValue).IsFalse();
            await Assert.That(sut.IsSuccess).IsFalse();
            await Assert.That(value).IsNull();
        }
    }

    [Test]
    public async Task When_matching_the_function_for_the_held_case_is_called()
    {
        // Arrange
        Result<string> success = "entity";
        Result<string> notFound = new NotFound("partition", "row");
        Result<string> failure = new StorageFailure(500, "boom");

        // Act
        (string, string, string) described = (Describe(success), Describe(notFound), Describe(failure));

        // Assert
        await Assert.That(described).IsEqualTo(("success entity", "not found partition/row", "failure 500"));
    }

    [Test]
    public async Task When_matching_a_default_result_an_invalid_operation_exception_is_thrown()
    {
        Result<string> sut = default;

        string Act() => Describe(sut);

        await Assert.That((Func<string>)Act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task When_switching_on_the_result_the_held_case_is_selected()
    {
        // Arrange
        Result<int> sut = new StorageFailure(409, "conflict");

        // Act
        var status = sut switch
        {
            int => 200,
            NotFound => 404,
            StorageFailure failure => failure.Status,
        };

        // Assert
        await Assert.That(status).IsEqualTo(409);
    }

    private static string Describe(Result<string> result) => result.Match(
        value => $"success {value}",
        notFound => $"not found {notFound.PartitionKey}/{notFound.RowKey}",
        failure => $"failure {failure.Status}");
}
