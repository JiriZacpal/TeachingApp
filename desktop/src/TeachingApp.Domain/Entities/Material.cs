namespace TeachingApp.Domain.Entities;

public sealed class Material
{
    public static readonly IReadOnlySet<string> Kinds = new HashSet<string>(StringComparer.Ordinal) { "notebook", "slides_html", "slides_pdf", "handout_pdf", "example", "assignment", "other" };
    public Material(Guid id, Guid editionId, Guid lessonId, string kind, string title, Guid? sourceMaterialId, bool isMain)
    {
        if (id == Guid.Empty || editionId == Guid.Empty || lessonId == Guid.Empty) throw new ArgumentException("Identifikátory materiálu, verze a lekce jsou povinné.");
        if (!Kinds.Contains(kind)) throw new ArgumentException("Neznámý typ materiálu.", nameof(kind));
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (title.Contains('\0')) throw new ArgumentException("Název nesmí obsahovat nulový znak.");
        if (sourceMaterialId == id || sourceMaterialId == Guid.Empty) throw new ArgumentException("Neplatný zdrojový materiál.");
        if (isMain && kind != "notebook") throw new ArgumentException("Hlavním materiálem může být pouze notebook.");
        Id = id; EditionId = editionId; LessonId = lessonId; Kind = kind; Title = title.Trim(); SourceMaterialId = sourceMaterialId; IsMain = isMain;
    }
    public Guid Id { get; }
    public Guid EditionId { get; }
    public Guid LessonId { get; }
    public string Kind { get; }
    public string Title { get; }
    public Guid? SourceMaterialId { get; }
    public bool IsMain { get; }
}
