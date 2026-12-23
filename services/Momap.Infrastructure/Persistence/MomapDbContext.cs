using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Momap.Infrastructure.Persistence.Entities;

namespace Momap.Infrastructure.Persistence;

public sealed class MomapDbContext(DbContextOptions<MomapDbContext> options)
    : IdentityDbContext<MomapUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<County> Counties => Set<County>();
    public DbSet<AdministrativeImportRun> AdministrativeImportRuns => Set<AdministrativeImportRun>();
    public DbSet<Settlement> Settlements => Set<Settlement>();
    public DbSet<Poi> Pois => Set<Poi>();
    public DbSet<PoiSource> PoiSources => Set<PoiSource>();
    public DbSet<MomapEvent> Events => Set<MomapEvent>();
    public DbSet<EventOccurrence> EventOccurrences => Set<EventOccurrence>();
    public DbSet<EventSource> EventSources => Set<EventSource>();
    public DbSet<DataSource> DataSources => Set<DataSource>();
    public DbSet<ScrapeRun> ScrapeRuns => Set<ScrapeRun>();
    public DbSet<RawImport> RawImports => Set<RawImport>();
    public DbSet<StagingRecord> StagingRecords => Set<StagingRecord>();
    public DbSet<ReviewQueueItem> ReviewQueue => Set<ReviewQueueItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SnapshotVersion> SnapshotVersions => Set<SnapshotVersion>();
    public DbSet<SnapshotItem> SnapshotItems => Set<SnapshotItem>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<AdminSession> AdminSessions => Set<AdminSession>();
    public DbSet<Guide> Guides => Set<Guide>();
    public DbSet<GuidePlace> GuidePlaces => Set<GuidePlace>();
    public DbSet<AdPlacement> AdPlacements => Set<AdPlacement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ConfigureModel(modelBuilder);
    }

    internal static void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder.Entity<County>(entity =>
        {
            entity.ToTable("counties", table =>
                table.HasCheckConstraint("ck_counties_geometry_valid", "ST_IsValid(geometry)"));
            entity.HasKey(x => x.Id).HasName("pk_counties");
            entity.Property(x => x.Id).HasMaxLength(32);
            entity.Property(x => x.AdminCode).IsRequired();
            entity.Property(x => x.Geometry).HasColumnType("geometry(MultiPolygon,4326)").IsRequired();
            entity.Property(x => x.DisplayGeometry).HasColumnType("geometry(MultiPolygon,4326)");
            entity.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
            entity.HasIndex(x => x.AdminCode).IsUnique().HasDatabaseName("ux_counties_admin_code");
            entity.HasIndex(x => x.Geometry).HasMethod("gist").HasDatabaseName("ix_counties_geometry_gist");
        });

        modelBuilder.Entity<AdministrativeImportRun>(entity =>
        {
            entity.ToTable("administrative_import_runs", table =>
            {
                table.HasCheckConstraint("ck_administrative_import_runs_sha256", "source_sha256 ~ '^[0-9a-f]{64}$'");
                table.HasCheckConstraint(
                    "ck_administrative_import_runs_counts",
                    "insert_count >= 0 AND update_count >= 0 AND unchanged_count >= 0 AND delete_count >= 0");
            });
            entity.HasKey(x => x.Id).HasName("pk_administrative_import_runs");
            entity.HasOne<DataSource>().WithMany().HasForeignKey(x => x.DataSourceId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_administrative_import_runs_data_sources_data_source_id");
            entity.HasIndex(x => new { x.DataSourceId, x.ImportedAt })
                .HasDatabaseName("ix_administrative_import_runs_source_imported");
            entity.HasIndex(x => x.SourceSha256).HasDatabaseName("ix_administrative_import_runs_sha256");
        });

        modelBuilder.Entity<Settlement>(entity =>
        {
            entity.ToTable("settlements");
            entity.HasKey(x => x.Id).HasName("pk_settlements");
            entity.Property(x => x.Centroid).HasColumnType("geometry(Point,4326)").IsRequired();
            entity.HasOne<County>().WithMany().HasForeignKey(x => x.CountyId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_settlements_counties_county_id");
            entity.HasIndex(x => x.Centroid).HasMethod("gist").HasDatabaseName("ix_settlements_centroid_gist");
            entity.HasIndex(x => new { x.CountyId, x.Code }).IsUnique()
                .HasFilter("code IS NOT NULL").HasDatabaseName("ux_settlements_county_code");
        });

        modelBuilder.Entity<Poi>(entity =>
        {
            entity.ToTable("pois", table =>
            {
                table.HasCheckConstraint("ck_pois_source_quality", "source_quality BETWEEN 0 AND 1");
                table.HasCheckConstraint("ck_pois_version_positive", "version > 0");
                table.HasCheckConstraint("ck_pois_location_valid",
                    "ST_IsValid(location) AND ST_X(location) BETWEEN -180 AND 180 AND ST_Y(location) BETWEEN -90 AND 90");
            });
            entity.HasKey(x => x.Id).HasName("pk_pois");
            entity.Property(x => x.Location).HasColumnType("geometry(Point,4326)").IsRequired();
            entity.Property(x => x.SourceQuality).HasPrecision(5, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<County>().WithMany().HasForeignKey(x => x.CountyId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_pois_counties_county_id");
            entity.HasOne<Settlement>().WithMany().HasForeignKey(x => x.SettlementId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_pois_settlements_settlement_id");
            entity.HasIndex(x => x.Location).HasMethod("gist").HasDatabaseName("ix_pois_location_gist");
            entity.HasIndex(x => new { x.CountyId, x.Category, x.LifecycleStatus })
                .HasDatabaseName("ix_pois_county_category_status");
        });

        modelBuilder.Entity<PoiSource>(entity =>
        {
            entity.ToTable("poi_sources");
            entity.HasKey(x => x.Id).HasName("pk_poi_sources");
            entity.HasOne<Poi>().WithMany().HasForeignKey(x => x.PoiId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_poi_sources_pois_poi_id");
            entity.HasOne<DataSource>().WithMany().HasForeignKey(x => x.SourceId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_poi_sources_data_sources_source_id");
            entity.HasIndex(x => new { x.SourceId, x.ExternalId }).IsUnique()
                .HasFilter("external_id IS NOT NULL").HasDatabaseName("ux_poi_sources_source_external");
            entity.HasIndex(x => x.ContentHash).HasDatabaseName("ix_poi_sources_content_hash");
        });

        modelBuilder.Entity<MomapEvent>(entity =>
        {
            entity.ToTable("events", table =>
            {
                table.HasCheckConstraint("ck_events_version_positive", "version > 0");
                table.HasCheckConstraint(
                    "ck_events_canonical_status",
                    "canonical_status IN ('active', 'cancelled', 'postponed', 'expired', 'quarantined')");
                table.HasCheckConstraint(
                    "ck_events_moderation_status",
                    "moderation_status IN ('pending', 'approved', 'rejected', 'quarantined')");
            });
            entity.HasKey(x => x.Id).HasName("pk_events");
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasIndex(x => x.NormalizedTitle).HasDatabaseName("ix_events_normalized_title");
        });

        modelBuilder.Entity<EventOccurrence>(entity =>
        {
            entity.ToTable("event_occurrences", table =>
            {
                table.HasCheckConstraint("ck_event_occurrences_end_after_start",
                    "end_at IS NULL OR end_at >= start_at");
                table.HasCheckConstraint("ck_event_occurrences_location_valid",
                    "ST_IsValid(location) AND ST_X(location) BETWEEN -180 AND 180 AND ST_Y(location) BETWEEN -90 AND 90");
                table.HasCheckConstraint(
                    "ck_event_occurrences_status",
                    "status IN ('scheduled', 'cancelled', 'postponed', 'expired', 'invalid', 'stale')");
            });
            entity.HasKey(x => x.Id).HasName("pk_event_occurrences");
            entity.Property(x => x.Location).HasColumnType("geometry(Point,4326)").IsRequired();
            entity.HasOne<MomapEvent>().WithMany().HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_occurrences_events_event_id");
            entity.HasOne<Poi>().WithMany().HasForeignKey(x => x.VenuePoiId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_occurrences_pois_venue_poi_id");
            entity.HasOne<County>().WithMany().HasForeignKey(x => x.CountyId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_occurrences_counties_county_id");
            entity.HasOne<Settlement>().WithMany().HasForeignKey(x => x.SettlementId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_occurrences_settlements_settlement_id");
            entity.HasIndex(x => x.Location).HasMethod("gist").HasDatabaseName("ix_event_occurrences_location_gist");
            entity.HasIndex(x => new { x.StartAt, x.Status, x.CountyId })
                .HasDatabaseName("ix_event_occurrences_start_status_county");
        });

        modelBuilder.Entity<EventSource>(entity =>
        {
            entity.ToTable("event_sources", table =>
                table.HasCheckConstraint("ck_event_sources_confidence", "confidence BETWEEN 0 AND 1"));
            entity.HasKey(x => x.Id).HasName("pk_event_sources");
            entity.HasOne<MomapEvent>().WithMany().HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_sources_events_event_id");
            entity.HasOne<EventOccurrence>().WithMany().HasForeignKey(x => x.OccurrenceId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_sources_occurrences_occurrence_id");
            entity.HasOne<DataSource>().WithMany().HasForeignKey(x => x.SourceId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_event_sources_data_sources_source_id");
            entity.HasIndex(x => new { x.SourceId, x.ExternalId }).IsUnique()
                .HasFilter("external_id IS NOT NULL").HasDatabaseName("ux_event_sources_source_external");
            entity.HasIndex(x => new { x.EventId, x.SourceId, x.OccurrenceId })
                .IsUnique()
                .HasFilter("occurrence_id IS NOT NULL")
                .HasDatabaseName("ux_event_sources_event_source_occurrence");
            entity.HasIndex(x => new { x.EventId, x.SourceId })
                .IsUnique()
                .HasFilter("occurrence_id IS NULL")
                .HasDatabaseName("ux_event_sources_event_source");
        });

        modelBuilder.Entity<DataSource>(entity =>
        {
            entity.ToTable("data_sources", table =>
            {
                table.HasCheckConstraint("ck_data_sources_request_budget", "request_budget >= 0");
                table.HasCheckConstraint("ck_data_sources_monthly_cost_cap", "monthly_cost_cap >= 0");
                table.HasCheckConstraint(
                    "ck_data_sources_approval_required",
                    "NOT enabled OR approval_status = 'approved'");
            });
            entity.HasKey(x => x.Id).HasName("pk_data_sources");
            entity.Property(x => x.Enabled).HasDefaultValue(false);
            entity.Property(x => x.MonthlyCostCap).HasPrecision(12, 2);
            entity.HasIndex(x => new { x.ApprovalStatus, x.Enabled }).HasDatabaseName("ix_data_sources_approval_enabled");
        });

        modelBuilder.Entity<ScrapeRun>(entity =>
        {
            entity.ToTable("scrape_runs", table =>
                table.HasCheckConstraint("ck_scrape_runs_counts_nonnegative",
                    "fetched >= 0 AND parsed >= 0 AND accepted >= 0 AND quarantined >= 0 AND deduped >= 0 AND cost_estimate >= 0"));
            entity.HasKey(x => x.Id).HasName("pk_scrape_runs");
            entity.Property(x => x.CostEstimate).HasPrecision(12, 2);
            entity.HasOne<DataSource>().WithMany().HasForeignKey(x => x.SourceId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_scrape_runs_data_sources_source_id");
            entity.HasIndex(x => new { x.SourceId, x.StartedAt }).HasDatabaseName("ix_scrape_runs_source_started");
            entity.Property(x => x.IdempotencyKey).HasMaxLength(64);
            entity.HasIndex(x => new { x.SourceId, x.IdempotencyKey })
                .IsUnique()
                .HasFilter("idempotency_key IS NOT NULL")
                .HasDatabaseName("ux_scrape_runs_source_idempotency");
        });

        modelBuilder.Entity<RawImport>(entity =>
        {
            entity.ToTable("raw_imports");
            entity.HasKey(x => x.Id).HasName("pk_raw_imports");
            entity.HasOne<ScrapeRun>().WithMany().HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_raw_imports_scrape_runs_run_id");
            entity.HasOne<DataSource>().WithMany().HasForeignKey(x => x.SourceId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_raw_imports_data_sources_source_id");
            entity.HasIndex(x => new { x.SourceId, x.ExternalKey }).IsUnique()
                .HasFilter("external_key IS NOT NULL").HasDatabaseName("ux_raw_imports_source_external");
            entity.HasIndex(x => x.Sha256).HasDatabaseName("ix_raw_imports_sha256");
        });

        modelBuilder.Entity<StagingRecord>(entity =>
        {
            entity.ToTable("staging_records", table =>
                table.HasCheckConstraint("ck_staging_records_quality", "quality_score BETWEEN 0 AND 1"));
            entity.HasKey(x => x.Id).HasName("pk_staging_records");
            entity.Property(x => x.NormalizedJson).HasColumnType("jsonb");
            entity.Property(x => x.ReasonCodes).HasColumnType("jsonb");
            entity.Property(x => x.QualityScore).HasPrecision(5, 4);
            entity.HasOne<ScrapeRun>().WithMany().HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_staging_records_scrape_runs_run_id");
            entity.HasIndex(x => new { x.RunId, x.Fingerprint }).HasDatabaseName("ix_staging_records_run_fingerprint");
            entity.HasIndex(x => x.Fingerprint)
                .IsUnique()
                .HasFilter("status = 'pending'")
                .HasDatabaseName("ux_staging_records_pending_fingerprint");
        });

        modelBuilder.Entity<ReviewQueueItem>(entity =>
        {
            entity.ToTable("review_queue");
            entity.HasKey(x => x.Id).HasName("pk_review_queue");
            entity.Property(x => x.ReasonCodes).HasColumnType("jsonb");
            entity.HasOne<MomapUser>().WithMany().HasForeignKey(x => x.ReviewerId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_review_queue_users_reviewer_id");
            entity.HasIndex(x => new { x.DecidedAt, x.Priority, x.CreatedAt }).HasDatabaseName("ix_review_queue_status_priority");
            entity.HasIndex(x => new { x.EntityKind, x.EntityId })
                .IsUnique()
                .HasFilter("decided_at IS NULL")
                .HasDatabaseName("ux_review_queue_open_entity");
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(x => x.Id).HasName("pk_audit_logs");
            entity.HasOne<MomapUser>().WithMany().HasForeignKey(x => x.ActorId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_audit_logs_users_actor_id");
            entity.HasIndex(x => new { x.EntityKind, x.EntityId, x.OccurredAt })
                .HasDatabaseName("ix_audit_logs_entity_occurred");
        });

        modelBuilder.Entity<SnapshotVersion>(entity =>
        {
            entity.ToTable("snapshot_versions", table =>
            {
                table.HasCheckConstraint("ck_snapshot_versions_state",
                    "state IN ('building', 'verified', 'published', 'failed', 'retired')");
                table.HasCheckConstraint("ck_snapshot_versions_record_count", "record_count >= 0");
            });
            entity.HasKey(x => x.Id).HasName("pk_snapshot_versions");
            entity.HasIndex(x => x.Version).IsUnique().HasDatabaseName("ux_snapshot_versions_version");
            entity.HasIndex(x => x.State).HasDatabaseName("ix_snapshot_versions_state");
            entity.HasIndex(x => x.State)
                .IsUnique()
                .HasFilter("state = 'published'")
                .HasDatabaseName("ux_snapshot_versions_single_published");
        });

        modelBuilder.Entity<SnapshotItem>(entity =>
        {
            entity.ToTable("snapshot_items");
            entity.HasKey(x => new { x.SnapshotId, x.EntityKind, x.EntityId }).HasName("pk_snapshot_items");
            entity.HasOne<SnapshotVersion>().WithMany().HasForeignKey(x => x.SnapshotId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_snapshot_items_versions_snapshot_id");
        });

        modelBuilder.Entity<MomapUser>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(x => x.Id).HasName("pk_users");
            entity.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("ux_users_normalized_email");
            entity.HasIndex(x => x.IdentitySubject).IsUnique().HasFilter("identity_subject IS NOT NULL")
                .HasDatabaseName("ux_users_identity_subject");
            entity.Property(x => x.NormalizedEmail).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        });

        modelBuilder.Entity<IdentityRole<Guid>>(entity =>
        {
            entity.ToTable("asp_net_roles");
        });

        modelBuilder.Entity<IdentityUserRole<Guid>>(entity =>
        {
            entity.ToTable("asp_net_user_roles");
        });

        modelBuilder.Entity<IdentityUserClaim<Guid>>(entity =>
        {
            entity.ToTable("asp_net_user_claims");
        });

        modelBuilder.Entity<IdentityUserLogin<Guid>>(entity =>
        {
            entity.ToTable("asp_net_user_logins");
        });

        modelBuilder.Entity<IdentityUserToken<Guid>>(entity =>
        {
            entity.ToTable("asp_net_user_tokens");
        });

        modelBuilder.Entity<IdentityRoleClaim<Guid>>(entity =>
        {
            entity.ToTable("asp_net_role_claims");
        });

        modelBuilder.Entity<AdminSession>(entity =>
        {
            entity.ToTable("admin_sessions");
            entity.HasKey(x => x.Id).HasName("pk_admin_sessions");
            entity.HasOne<MomapUser>().WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("fk_admin_sessions_users_user_id");
            entity.HasIndex(x => new { x.UserId, x.ExpiresAt }).HasDatabaseName("ix_admin_sessions_user_expiry");
        });

        modelBuilder.Entity<Organization>(entity =>
        {
            entity.ToTable("organizations");
            entity.HasKey(x => x.Id).HasName("pk_organizations");
            entity.HasIndex(x => new { x.Kind, x.Status }).HasDatabaseName("ix_organizations_kind_status");
        });

        modelBuilder.Entity<Membership>(entity =>
        {
            entity.ToTable("memberships");
            entity.HasKey(x => new { x.UserId, x.OrganizationId, x.Role }).HasName("pk_memberships");
            entity.HasOne<MomapUser>().WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_memberships_users_user_id");
            entity.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_memberships_organizations_organization_id");
            entity.HasIndex(x => new { x.OrganizationId, x.Status, x.Role })
                .HasDatabaseName("ix_memberships_org_status_role");
        });

        modelBuilder.Entity<Guide>(entity =>
        {
            entity.ToTable("guides", table =>
                table.HasCheckConstraint("ck_guides_version_positive", "version > 0"));
            entity.HasKey(x => x.Id).HasName("pk_guides");
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_guides_organizations_organization_id");
            entity.HasIndex(x => x.Slug).IsUnique().HasDatabaseName("ux_guides_slug");
        });

        modelBuilder.Entity<GuidePlace>(entity =>
        {
            entity.ToTable("guide_places", table =>
                table.HasCheckConstraint("ck_guide_places_position", "position >= 0"));
            entity.HasKey(x => new { x.GuideId, x.PoiId }).HasName("pk_guide_places");
            entity.HasOne<Guide>().WithMany().HasForeignKey(x => x.GuideId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_guide_places_guides_guide_id");
            entity.HasOne<Poi>().WithMany().HasForeignKey(x => x.PoiId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_guide_places_pois_poi_id");
            entity.HasIndex(x => new { x.GuideId, x.Position }).HasDatabaseName("ix_guide_places_order");
        });

        modelBuilder.Entity<AdPlacement>(entity =>
        {
            entity.ToTable("ad_placements", table =>
                table.HasCheckConstraint("ck_ad_placements_dates",
                    "ends_at IS NULL OR starts_at IS NULL OR ends_at >= starts_at"));
            entity.HasKey(x => x.Id).HasName("pk_ad_placements");
            entity.HasOne<Organization>().WithMany().HasForeignKey(x => x.AdvertiserOrganizationId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_ad_placements_organizations_advertiser_id");
            entity.HasIndex(x => x.PlacementKey).IsUnique().HasDatabaseName("ux_ad_placements_key");
        });

        ApplySnakeCaseColumns(modelBuilder);
    }

    private static void ApplySnakeCaseColumns(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    private static string ToSnakeCase(string value)
    {
        var result = new System.Text.StringBuilder(value.Length + 4);
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (char.IsUpper(character) && index > 0)
            {
                result.Append('_');
            }

            result.Append(char.ToLowerInvariant(character));
        }

        return result.ToString();
    }
}
