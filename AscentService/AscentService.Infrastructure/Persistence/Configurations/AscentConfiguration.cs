using AscentService.Domain.Ascents;
using Common.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AscentService.Infrastructure.Persistence.Configurations;

internal sealed class AscentConfiguration : EntityConfiguration<Ascent>
{
    private const int VisibilityLength = 20;
    private const string AscentIdColumn = "ascent_id";
    private const string RowVersionProperty = "RowVersion";
    private const string ModerationStatusColumn = "moderation_status";

    public override void Configure(EntityTypeBuilder<Ascent> builder)
    {
        base.Configure(builder);

        builder.ToTable("ascents");

        ConfigureColumns(builder);
        ConfigureIndexes(builder);
        ConfigurePeakSnapshot(builder);
        ConfigureConditions(builder);
        ConfigurePhotos(builder);
        ConfigureCompanions(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<Ascent> builder)
    {
        builder.Property<uint>(RowVersionProperty)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.Property(ascent => ascent.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(ascent => ascent.ClientAscentId).HasColumnName("client_ascent_id");
        builder.Property(ascent => ascent.AscentDate).HasColumnName("ascent_date").IsRequired();

        builder.Property(ascent => ascent.Companions)
            .HasColumnName("companions").HasMaxLength(Ascent.MaxCompanionsLength);

        builder.Property(ascent => ascent.RouteNotes).HasColumnName("route_notes");

        builder.Property(ascent => ascent.Visibility)
            .HasColumnName("visibility")
            .HasMaxLength(VisibilityLength)
            .HasConversion<string>()
            .HasDefaultValue(AscentVisibility.Public)
            .IsRequired();

        builder.Property(ascent => ascent.ModerationStatus)
            .HasColumnName(ModerationStatusColumn)
            .HasMaxLength(VisibilityLength)
            .HasConversion<string>()
            .HasDefaultValue(ModerationStatus.Visible)
            .IsRequired();
    }

    private static void ConfigureIndexes(EntityTypeBuilder<Ascent> builder)
    {
        builder.HasIndex(ascent => new { ascent.UserId, ascent.AscentDate })
            .IsDescending(false, true)
            .HasDatabaseName("ix_ascents_user_date");

        builder.HasIndex(ascent => new { ascent.UserId, ascent.ClientAscentId })
            .IsUnique()
            .HasFilter("client_ascent_id IS NOT NULL")
            .HasDatabaseName(AscentPhotoConcurrencyInterceptor.ClientAscentIdIndex);
    }

    private static void ConfigurePeakSnapshot(EntityTypeBuilder<Ascent> builder)
    {
        builder.OwnsOne(ascent => ascent.Peak, peak =>
        {
            peak.Property(snapshot => snapshot.PeakId).HasColumnName("peak_id").IsRequired();
            peak.Property(snapshot => snapshot.Name)
                .HasColumnName("peak_name").HasMaxLength(PeakSnapshot.MaxNameLength).IsRequired();
            peak.Property(snapshot => snapshot.AltitudeMeters).HasColumnName("peak_altitude_m").IsRequired();

            peak.HasIndex(snapshot => snapshot.PeakId).HasDatabaseName("ix_ascents_peak");
        });

        builder.Navigation(ascent => ascent.Peak).IsRequired();
    }

    private static void ConfigureConditions(EntityTypeBuilder<Ascent> builder)
    {
        builder.OwnsOne(ascent => ascent.Conditions, conditions => conditions.ToJson("conditions"));

        builder.Navigation(ascent => ascent.Conditions).IsRequired();
    }

    private static void ConfigurePhotos(EntityTypeBuilder<Ascent> builder)
    {
        builder.OwnsMany(ascent => ascent.Photos, photo =>
        {
            photo.ToTable("ascent_photos", table => table.HasCheckConstraint(
                "ck_ascent_photo_position",
                $"position BETWEEN 0 AND {Ascent.MaxPhotos - 1}"));

            photo.WithOwner().HasForeignKey(AscentIdColumn);
            photo.HasKey(entity => entity.Id);

            photo.Property(entity => entity.Id).HasColumnName("id").ValueGeneratedNever();
            photo.Property<Guid>(AscentIdColumn).HasColumnName(AscentIdColumn);
            photo.Property(entity => entity.CloudinaryPublicId)
                .HasColumnName("cloudinary_public_id").HasMaxLength(PhotoUpload.MaxPublicIdLength).IsRequired();
            photo.Property(entity => entity.Width).HasColumnName("width").IsRequired();
            photo.Property(entity => entity.Height).HasColumnName("height").IsRequired();
            photo.Property(entity => entity.Position).HasColumnName("position").IsRequired();
            photo.Property(entity => entity.UploadedAtUtc).HasColumnName("uploaded_at_utc").IsRequired();
            photo.Property(entity => entity.ModerationStatus)
                .HasColumnName(ModerationStatusColumn)
                .HasMaxLength(VisibilityLength)
                .HasConversion<string>()
                .HasDefaultValue(ModerationStatus.Visible)
                .IsRequired();

            photo.HasIndex(AscentIdColumn, nameof(AscentPhoto.Position))
                .IsUnique().HasDatabaseName("ux_ascent_photo_position");
        });

        builder.Navigation(ascent => ascent.Photos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureCompanions(EntityTypeBuilder<Ascent> builder)
    {
        builder.OwnsMany(ascent => ascent.TaggedCompanions, companion =>
        {
            companion.ToTable("ascent_companions");
            companion.WithOwner().HasForeignKey(AscentIdColumn);
            companion.Property<Guid>(AscentIdColumn).HasColumnName(AscentIdColumn);
            companion.Property(entity => entity.UserId).HasColumnName("user_id").ValueGeneratedNever();
            companion.HasKey(AscentIdColumn, nameof(AscentCompanion.UserId));

            companion.HasIndex(nameof(AscentCompanion.UserId), AscentIdColumn)
                .HasDatabaseName("ix_ascent_companions_user");
        });

        builder.Navigation(ascent => ascent.TaggedCompanions)
            .HasField("_companions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
