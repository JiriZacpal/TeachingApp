namespace TeachingApp.Domain.Entities;

public sealed class Lesson
{
    private Lesson()
    {
        Title = string.Empty;
        Outline = string.Empty;
    }

    public Lesson(Guid id, Guid editionId, int position, string title, string outline = "", string summary = "")
    {
        Id = id;
        EditionId = editionId;
        Update(position, title, outline, summary);
    }

    public Guid Id { get; private set; }

    public Guid EditionId { get; private set; }

    public int Position { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Outline { get; private set; } = string.Empty;

    public string Summary { get; private set; } = string.Empty;

    public CourseEdition Edition { get; private set; } = null!;

    public void Update(int position, string title, string outline, string? summary = null)
    {
        if (position <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(position), "Pořadí lekce musí být kladné.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (summary?.Contains('\0') == true) throw new ArgumentException("Stručný obsah nesmí obsahovat nulový znak.");
        if (summary != null) Summary = summary;
        Position = position;
        Title = title.Trim();
        Outline = outline ?? string.Empty;
    }
}

