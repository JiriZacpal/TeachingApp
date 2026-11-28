namespace TeachingApp.Domain.Entities;

public sealed class AcademicYear
{
    private AcademicYear()
    {
        Name = string.Empty;
    }

    public AcademicYear(Guid id, string name, DateOnly startsOn, DateOnly endsOn)
    {
        Id = id;
        Update(name, startsOn, endsOn);
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public bool Archived { get; private set; }

    public void SetArchived(bool archived) => Archived = archived;

    public void Update(string name, DateOnly startsOn, DateOnly endsOn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (startsOn > endsOn)
        {
            throw new ArgumentException("Datum začátku musí předcházet datu konce.", nameof(startsOn));
        }

        Name = name.Trim();
        StartsOn = startsOn;
        EndsOn = endsOn;
    }
}
