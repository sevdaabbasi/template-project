using BuildingBlocks.Domain;

namespace Modules.Identity.Domain.Entities;

public class UserBlock : Entity<Guid>
{
    public Guid BlockerId { get; private set; }
    public Guid BlockedId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private UserBlock() { }

    public UserBlock(Guid blockerId, Guid blockedId)
    {
        Id = Guid.NewGuid();
        BlockerId = blockerId;
        BlockedId = blockedId;
        CreatedAt = DateTime.UtcNow;
    }
}
