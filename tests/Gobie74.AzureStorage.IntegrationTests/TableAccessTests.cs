// TableAccessTests.cs

namespace Gobie74.AzureStorage.IntegrationTests;

using Azure.Data.Tables;

// Every test in this class reads or writes the one seeded table, so they run one at a time.
[ClassDataSource<SetupStorageFixture>(Shared = SharedType.PerClass)]
[NotInParallel(SetupStorageFixture.TableName)]
public sealed class TableAccessTests : IDisposable
{
    private readonly SetupStorageFixture fixture;
    private readonly TableAccess<TestEntity> sut;

    public TableAccessTests(SetupStorageFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        if (fixture.Table is null)
        {
            throw new InvalidOperationException("Fixture's Table property is null, have you set it up correctly?");
        }

        this.fixture = fixture;
        this.sut = new TableAccess<TestEntity>(fixture.Table);
    }

    [Test]
    public async Task When_the_entity_exists_getting_it_by_its_keys_returns_it(CancellationToken cancellationToken)
    {
        TestEntity entity = ValueOf(await this.sut.GetSingleAsync("test", "query1", cancellationToken));

        await Assert.That(entity.Name).IsEqualTo("Findable with get single");
    }

    [Test]
    public async Task When_the_entity_is_missing_getting_it_returns_not_found_with_the_keys(
        CancellationToken cancellationToken)
    {
        Result<TestEntity> result = await this.sut.GetSingleAsync("test", "missing", cancellationToken);

        await Assert.That(result.Value).IsEqualTo(new NotFound("test", "missing"));
    }

    [Test]
    public async Task When_a_key_is_blank_getting_an_entity_returns_not_found(CancellationToken cancellationToken)
    {
        Result<TestEntity> result = await this.sut.GetSingleAsync("test", " ", cancellationToken);

        await Assert.That(result.Value).IsEqualTo(new NotFound("test", " "));
    }

    [Test]
    public async Task When_an_entity_is_deleted_it_is_then_not_found(CancellationToken cancellationToken)
    {
        // Arrange
        TestEntity deletable = ValueOf(await this.sut.GetSingleAsync("test", "delete", cancellationToken));

        // Act
        Result deleted = await this.sut.DeleteAsync(deletable, cancellationToken);
        Result<TestEntity> afterDelete = await this.sut.GetSingleAsync("test", "delete", cancellationToken);

        // Assert
        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(afterDelete.Value).IsEqualTo(new NotFound("test", "delete"));
    }

    [Test]
    public async Task When_the_entity_is_missing_deleting_it_succeeds(CancellationToken cancellationToken)
    {
        var missing = new TestEntity { PartitionKey = "test", RowKey = "never-existed" };

        Result result = await this.sut.DeleteAsync(missing, cancellationToken);

        await Assert.That(result.IsSuccess).IsTrue();
    }

    [Test]
    public async Task When_an_entity_is_added_it_can_be_read_back(CancellationToken cancellationToken)
    {
        // Arrange
        var insertable = new TestEntity { PartitionKey = "test", RowKey = "inserted", Name = "This was inserted" };

        // Act
        Result result = await this.sut.AddAsync(insertable, cancellationToken);
        TestEntity verify = ValueOf(await this.sut.GetSingleAsync("test", "inserted", cancellationToken));

        // Assert
        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(verify.Name).IsEqualTo("This was inserted");
    }

    [Test]
    public async Task When_the_entity_already_exists_adding_it_returns_a_conflict_failure(
        CancellationToken cancellationToken)
    {
        var duplicate = new TestEntity { PartitionKey = "test", RowKey = "query1", Name = "Already exists" };

        Result result = await this.sut.AddAsync(duplicate, cancellationToken);

        await Assert.That(result.Value).IsTypeOf<StorageFailure>().And.Satisfies(
            value => ((StorageFailure)value!).Status,
            status => status.IsEqualTo(409));
    }

    [Test]
    public async Task When_the_entity_is_null_adding_it_succeeds_without_storing_anything(
        CancellationToken cancellationToken)
    {
        Result result = await this.sut.AddAsync(null, cancellationToken);

        await Assert.That(result.IsSuccess).IsTrue();
    }

    [Test]
    public async Task When_the_entity_exists_insert_or_replace_overwrites_it(CancellationToken cancellationToken)
    {
        // Arrange
        var original = new TestEntity { PartitionKey = "test", RowKey = "replace", Name = "Original" };
        var replacement = new TestEntity { PartitionKey = "test", RowKey = "replace", Name = "Replaced" };

        // Act
        Result inserted = await this.sut.InsertOrReplaceAsync(original, cancellationToken);
        Result replaced = await this.sut.InsertOrReplaceAsync(replacement, cancellationToken);
        TestEntity verify = ValueOf(await this.sut.GetSingleAsync("test", "replace", cancellationToken));

        // Assert
        await Assert.That(inserted.IsSuccess).IsTrue();
        await Assert.That(replaced.IsSuccess).IsTrue();
        await Assert.That(verify.Name).IsEqualTo("Replaced");
    }

    [Test]
    public async Task When_a_row_has_the_property_value_finding_by_it_returns_that_row(
        CancellationToken cancellationToken)
    {
        TestEntity found = ValueOf(await this.sut.FindFirstRowWithPropertyAsync(
            "query1",
            "Name",
            "Findable with get single",
            cancellationToken));

        await Assert.That(found.PartitionKey).IsEqualTo("test");
    }

    [Test]
    public async Task When_no_row_has_the_property_value_finding_by_it_returns_not_found_without_a_partition_key(
        CancellationToken cancellationToken)
    {
        Result<TestEntity> result = await this.sut.FindFirstRowWithPropertyAsync(
            "query1",
            "Name",
            "No such name",
            cancellationToken);

        await Assert.That(result.Value).IsEqualTo(new NotFound(null, "query1"));
    }

    [Test]
    public async Task When_finding_by_partition_key_every_entity_in_the_partition_is_returned(
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<TestEntity> results =
            ValueOf(await this.sut.FindAllByPartitionKeyAsync("list", cancellationToken));

        await Assert.That(results.Count).IsEqualTo(3);
    }

    [Test]
    public async Task When_finding_by_row_key_every_entity_with_that_row_key_is_returned(
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<TestEntity> results =
            ValueOf(await this.sut.FindAllByRowKeyAsync("row", cancellationToken));

        await Assert.That(results.Count).IsEqualTo(2);
    }

    [Test]
    public async Task When_table_storage_rejects_a_read_a_storage_failure_is_returned(
        CancellationToken cancellationToken)
    {
        // Arrange: table names must start with a letter, so table storage rejects this one.
        using var access = new TableAccess<TestEntity>(this.fixture.ServiceClient, "1invalid");

        // Act
        Result<IReadOnlyCollection<TestEntity>> result =
            await access.FindAllByPartitionKeyAsync("list", cancellationToken);

        // Assert
        await Assert.That(result.Value).IsTypeOf<StorageFailure>();
    }

    [Test]
    public async Task When_created_from_a_table_service_client_existing_entities_can_be_read(
        CancellationToken cancellationToken)
    {
        // Arrange
        using var access = new TableAccess<TestEntity>(this.fixture.ServiceClient, SetupStorageFixture.TableName);

        // Act
        TestEntity entity = ValueOf(await access.GetSingleAsync("test", "query1", cancellationToken));

        // Assert
        await Assert.That(entity.Name).IsEqualTo("Findable with get single");
    }

    [Test]
    public async Task When_created_from_a_table_service_client_the_named_table_is_created_and_used(
        CancellationToken cancellationToken)
    {
        // Arrange
        var tableName = $"ctor{Guid.NewGuid():N}";
        var entity = new TestEntity { PartitionKey = "ctor", RowKey = "one", Name = "From service client" };

        try
        {
            using var access = new TableAccess<TestEntity>(this.fixture.ServiceClient, tableName);

            // Act
            Result added = await access.AddAsync(entity, cancellationToken);
            TestEntity verify = ValueOf(await access.GetSingleAsync("ctor", "one", cancellationToken));

            // Assert
            await Assert.That(added.IsSuccess).IsTrue();
            await Assert.That(verify.Name).IsEqualTo("From service client");
        }
        finally
        {
            await this.fixture.ServiceClient.DeleteTableAsync(tableName, CancellationToken.None);
        }
    }

    [Test]
    public async Task When_the_table_service_client_is_null_construction_throws_an_argument_null_exception()
    {
        // null on purpose, to test the guard.
        static TableAccess<TestEntity> Act() => new((TableServiceClient)null!, "anytable");

        await Assert.That(Act).Throws<ArgumentNullException>();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task When_the_table_name_is_missing_construction_throws_an_argument_exception(string? tableName)
    {
        // tableName may be null on purpose, to test the guard.
        TableAccess<TestEntity> Act() => new(this.fixture.ServiceClient, tableName!);

        await Assert.That(Act).Throws<ArgumentException>();
    }

    public void Dispose()
    {
        this.sut.Dispose();
    }

    /// <summary>
    /// Gets the value of a successful result, or throws with the failure so the test fails with a clear message.
    /// </summary>
    private static TValue ValueOf<TValue>(Result<TValue> result) => result.Match(
        value => value,
        notFound => throw new InvalidOperationException($"Expected a value but got {notFound}."),
        failure => throw new InvalidOperationException($"Expected a value but got {failure}."));
}
