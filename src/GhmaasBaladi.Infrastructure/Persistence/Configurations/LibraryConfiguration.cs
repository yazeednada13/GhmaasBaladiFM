using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Playlists;
using GhmaasBaladi.Domain.Tracks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GhmaasBaladi.Infrastructure.Persistence.Configurations;

internal sealed class TrackConfiguration : IEntityTypeConfiguration<Track>
{
    public void Configure(EntityTypeBuilder<Track> builder)
    {
        builder.ToTable("tracks");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Title).HasMaxLength(Track.TitleMaxLength);
        builder.Property(t => t.Artist).HasMaxLength(Track.ArtistMaxLength);
        builder.Property(t => t.StorageKey).HasMaxLength(300);
        builder.HasIndex(t => t.StorageKey).IsUnique();
        builder.Property(t => t.ContentType).HasMaxLength(64);
        builder.Property(t => t.UploadedBy).HasMaxLength(256);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(t => t.Status);

        builder.OwnsOne(t => t.License, license =>
        {
            license.Property(l => l.Source).HasColumnName("license_source").HasMaxLength(TrackLicense.SourceMaxLength);
            license.Property(l => l.Url).HasColumnName("license_url").HasMaxLength(TrackLicense.UrlMaxLength);
        });
        builder.Navigation(t => t.License).IsRequired();

        builder.Property<uint>("Version").IsRowVersion();
        builder.Ignore(t => t.IsActive);
    }
}

internal sealed class PlaylistConfiguration : IEntityTypeConfiguration<Playlist>
{
    public void Configure(EntityTypeBuilder<Playlist> builder)
    {
        builder.ToTable("playlists");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.Name).HasMaxLength(Playlist.NameMaxLength);
        builder.Property(p => p.Description).HasMaxLength(Playlist.DescriptionMaxLength);
        builder.Property<uint>("Version").IsRowVersion();

        builder.OwnsMany(p => p.Items, items =>
        {
            items.ToTable("playlist_items");
            items.WithOwner().HasForeignKey("PlaylistId");
            // A surrogate key lets a reorder delete and re-insert rows without key clashes.
            items.Property<long>("Id").UseIdentityAlwaysColumn();
            items.HasKey("Id");
            items.HasIndex("PlaylistId", nameof(PlaylistItem.Position));
            items.HasIndex(i => i.TrackId);
        });
        builder.Navigation(p => p.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branches");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Name).HasMaxLength(Branch.NameMaxLength);
        builder.Property(b => b.City).HasMaxLength(Branch.CityMaxLength);
        builder.Property(b => b.OpeningHours).HasMaxLength(Branch.OpeningHoursMaxLength);
        builder.Property(b => b.Code).HasMaxLength(24);
        builder.HasIndex(b => b.Code).IsUnique();
    }
}

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Actor).HasMaxLength(256);
        builder.Property(a => a.Action).HasMaxLength(AuditEntry.ActionMaxLength);
        builder.Property(a => a.EntityType).HasMaxLength(AuditEntry.EntityTypeMaxLength);
        builder.Property(a => a.Details).HasMaxLength(1000);
        builder.HasIndex(a => a.OccurredAt).IsDescending();
    }
}
