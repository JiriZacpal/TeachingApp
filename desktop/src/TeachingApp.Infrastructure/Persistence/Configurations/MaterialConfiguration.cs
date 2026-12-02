using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TeachingApp.Domain.Entities;
namespace TeachingApp.Infrastructure.Persistence.Configurations;
public sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> builder)
    {
        builder.ToTable("materials"); builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").HasConversion<GuidToStringConverter>().ValueGeneratedNever();
        builder.Property(x => x.EditionId).HasColumnName("edition_id").HasConversion<GuidToStringConverter>();
        builder.Property(x => x.LessonId).HasColumnName("lesson_id").HasConversion<GuidToStringConverter>();
        builder.Property(x => x.Kind).HasColumnName("kind"); builder.Property(x => x.Title).HasColumnName("title");
        builder.Property(x => x.SourceMaterialId).HasColumnName("source_material_id").HasConversion<GuidToStringConverter>();
        builder.Property(x => x.IsMain).HasColumnName("is_main");
        builder.HasAlternateKey(x => new { x.Id, x.EditionId });
        builder.HasOne<Lesson>().WithMany().HasForeignKey(x => new { x.LessonId, x.EditionId }).HasPrincipalKey(x => new { x.Id, x.EditionId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Material>().WithMany().HasForeignKey(x => new { x.SourceMaterialId, x.EditionId }).HasPrincipalKey(x => new { x.Id, x.EditionId }).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class MaterialRevisionConfiguration : IEntityTypeConfiguration<MaterialRevision>
{
    public void Configure(EntityTypeBuilder<MaterialRevision> builder)
    {
        builder.ToTable("material_revisions"); builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").HasConversion<GuidToStringConverter>().ValueGeneratedNever();
        builder.Property(x => x.MaterialId).HasColumnName("material_id").HasConversion<GuidToStringConverter>();
        builder.Property(x => x.Sha256).HasColumnName("sha256"); builder.Property(x => x.StorageKey).HasColumnName("storage_key"); builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.HasOne<Material>().WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.MaterialId, x.Sha256 }).IsUnique();
    }
}
