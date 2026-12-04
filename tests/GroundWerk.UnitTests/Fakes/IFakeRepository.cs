namespace GroundWerk.UnitTests.Fakes;

/// <summary>A repository in memory, whose added entities FakeUnitOfWork saves.</summary>
internal interface IFakeRepository
{
    /// <summary>Saves what was added since the last save, and returns how many.</summary>
    int SaveAdded();
}
