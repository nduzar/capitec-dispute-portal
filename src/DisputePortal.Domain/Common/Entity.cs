namespace DisputePortal.Domain.Common;

/// <summary>
/// Base type for anything with identity. Ids are time-ordered UUIDv7 values generated in the domain,
/// so an entity is fully formed before it ever touches the database.
/// </summary>
public abstract class Entity
{
    protected Entity() => Id = Guid.CreateVersion7();

    public Guid Id { get; private set; }
}
