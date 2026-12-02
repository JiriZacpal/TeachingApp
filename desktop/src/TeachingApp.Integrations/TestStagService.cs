using System.Text.Json;
using TeachingApp.Application.DTOs;
using TeachingApp.Application.Interfaces;

namespace TeachingApp.Integrations;

// Explicitly synthetic fixture, never a production STAG response parser.
public sealed class TestStagService(string fixturePath) : IStagService
{
    public async Task<IReadOnlyList<StagCourseDto>> GetCoursesAsync(CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(fixturePath);
        return await JsonSerializer.DeserializeAsync<List<StagCourseDto>>(stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, cancellationToken)
            ?? throw new InvalidDataException("Testovací soubor neobsahuje seznam předmětů.");
    }
}
