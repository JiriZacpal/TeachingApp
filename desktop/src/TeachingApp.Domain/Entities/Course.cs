namespace TeachingApp.Domain.Entities;

public sealed class Course
{
    private Course()
    {
        Department = string.Empty;
        Code = string.Empty;
        Name = string.Empty;
    }

    public Course(Guid id, string department, string code, string name, string? stagId = null)
    {
        Id = id;
        Update(department, code, name, stagId);
    }

    public Guid Id { get; private set; }

    public string Department { get; private set; } = string.Empty;

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? StagId { get; private set; }

    public bool Archived { get; private set; }

    public void SetArchived(bool archived) => Archived = archived;

    public void Update(string department, string code, string name, string? stagId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(department);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (department.Contains('\0') || code.Contains('\0') || name.Contains('\0') || stagId?.Contains('\0') == true)
            throw new ArgumentException("Údaje nesmějí obsahovat nulový znak.");
        department = department.Trim().ToUpperInvariant();
        code = code.Trim().ToUpperInvariant();
        if (department.Any(c => !(char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c is '_' or '-')) || code.Any(c => !(char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c is '_' or '-')))
            throw new ArgumentException("Katedra a zkratka smějí obsahovat pouze písmena A–Z, číslice, pomlčku a podtržítko.");
        Department = department;
        Code = code;
        Name = name.Trim();
        StagId = string.IsNullOrWhiteSpace(stagId) ? null : stagId.Trim();
    }
}
