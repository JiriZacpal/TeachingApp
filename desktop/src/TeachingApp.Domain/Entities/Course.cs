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

    public void Update(string department, string code, string name, string? stagId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(department);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Department = department.Trim();
        Code = code.Trim();
        Name = name.Trim();
        StagId = string.IsNullOrWhiteSpace(stagId) ? null : stagId.Trim();
    }
}
