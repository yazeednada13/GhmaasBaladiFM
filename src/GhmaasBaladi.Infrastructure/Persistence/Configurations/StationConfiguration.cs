using GhmaasBaladi.Domain.Broadcasting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GhmaasBaladi.Infrastructure.Persistence.Configurations;

internal sealed class StationConfiguration : IEntityTypeConfiguration<Station>
{
    public void Configure(EntityTypeBuilder<Station> builder)
    {
        builder.ToTable("stations");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(Station.NameMaxLength);
        builder.Property(s => s.Slug).HasMaxLength(64);
        builder.HasIndex(s => s.Slug).IsUnique();
        builder.Property(s => s.TimeZoneId).HasMaxLength(64);

        builder.Property(s => s.Schedule)
            .HasColumnType("jsonb")
            .HasConversion(
                JsonColumn.Converter<OperatingSchedule, WindowJson[]>(ToJson, FromJson),
                JsonColumn.Comparer<OperatingSchedule, WindowJson[]>(ToJson, FromJson));

        builder.Property<uint>("Version").IsRowVersion();

        // Programs are a field-only navigation: the domain exposes a sorted copy, EF fills the backing list.
        builder.Ignore(s => s.Programs);
        builder.HasMany<BroadcastProgram>("_programs")
            .WithOne()
            .HasForeignKey("StationId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation("_programs").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(s => s.IsPaused);
        builder.Ignore(s => s.TimeZone);
        builder.Ignore(s => s.Timeline);
    }

    private static WindowJson[] ToJson(OperatingSchedule schedule) =>
        [.. schedule.Windows.Select(w => new WindowJson((int)w.Day, w.Opens.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), w.Closes.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)))];

    private static OperatingSchedule FromJson(WindowJson[] windows) =>
        OperatingSchedule.Create(windows.Select(w =>
            new OperatingWindow((DayOfWeek)w.Day, TimeOnly.Parse(w.Opens, System.Globalization.CultureInfo.InvariantCulture), TimeOnly.Parse(w.Closes, System.Globalization.CultureInfo.InvariantCulture)))).Value;

    internal sealed record WindowJson(int Day, string Opens, string Closes);
}

internal sealed class BroadcastProgramConfiguration : IEntityTypeConfiguration<BroadcastProgram>
{
    public void Configure(EntityTypeBuilder<BroadcastProgram> builder)
    {
        builder.ToTable("broadcast_programs");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property<Guid>("StationId");
        builder.HasIndex("StationId", nameof(BroadcastProgram.Sequence)).IsUnique();
        builder.HasIndex("StationId", nameof(BroadcastProgram.AnchorUtc));

        builder.Property(p => p.Reason).HasConversion<string>().HasMaxLength(32);

        // The rotation is an immutable snapshot, read and written as a whole: one jsonb column.
        builder.Property<List<ProgramItem>>("_items")
            .HasColumnName("items")
            .HasColumnType("jsonb")
            .HasConversion(
                JsonColumn.Converter<List<ProgramItem>, ItemJson[]>(ToJson, FromJson),
                JsonColumn.Comparer<List<ProgramItem>, ItemJson[]>(ToJson, FromJson));

        builder.Ignore(p => p.Items);
        builder.Ignore(p => p.Start);
        builder.Ignore(p => p.CycleDuration);
    }

    private static ItemJson[] ToJson(List<ProgramItem> items) =>
        [.. items.Select(i => new ItemJson(i.TrackId, (long)i.Duration.TotalMilliseconds))];

    private static List<ProgramItem> FromJson(ItemJson[] items) =>
        [.. items.Select(i => new ProgramItem(i.TrackId, TimeSpan.FromMilliseconds(i.DurationMs)))];

    internal sealed record ItemJson(Guid TrackId, long DurationMs);
}
