namespace TeachingApp.Domain.Entities;
public sealed class MaterialRevision
{
    private MaterialRevision() { Sha256 = ""; }
    public Guid Id { get; private set; }
    public Guid MaterialId { get; private set; }
    public string Sha256 { get; private set; }
    public string? StorageKey { get; private set; }
    public string CreatedAt { get; private set; } = "";
}
