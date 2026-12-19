using Npgsql;

using GekkoSuite.Api.Entities;
using GekkoSuite.Api.Enums;

namespace GekkoSuite.Api.Repositories;

public class BrandingRepository : BaseRepository, IBrandingRepository
{
    public BrandingRepository(NpgsqlDataSource db) : base(db)
    {
    }

    /// <inheritdoc />
    public Task<OrganizationLogoEntity?> GetLogoAsync(Guid organizationId, LogoVariant variant)
    {
        const string sql = """
            SELECT
                l.organization_id AS OrganizationId,
                l.image AS Image,
                l.content_type AS ContentType,
                l.width AS Width,
                l.height AS Height,
                l.updated_at AS UpdatedAt
            FROM organization_logo l
            JOIN organization o ON o.organization_id = l.organization_id AND NOT o.is_deleted
            WHERE l.organization_id = @organizationId
              AND l.variant = @variant
            """;

        // Unscoped on purpose: the logo is served to browsers without a token (an <img> can't send one),
        // and the org id in the URL is the only key. Only the logo table is read.
        return QuerySingleOrDefaultUnscopedAsync<OrganizationLogoEntity>(sql, new { organizationId, variant = variant.ToString() });
    }

    /// <inheritdoc />
    public Task<IEnumerable<OrganizationLogoInfoEntity>> GetLogoInfoAsync(Guid organizationId)
    {
        const string sql = """
            SELECT
                l.variant AS Variant,
                l.width AS Width,
                l.height AS Height,
                l.updated_at AS UpdatedAt
            FROM organization_logo l
            WHERE l.organization_id = @organizationId
            """;

        return QueryAsync<OrganizationLogoInfoEntity>(organizationId, sql, new { organizationId });
    }

    /// <inheritdoc />
    public async Task<DateTimeOffset> SaveLogoAsync(Guid organizationId, Guid userId, LogoVariant variant, byte[] image, string contentType, int width, int height)
    {
        const string sql = """
            INSERT INTO organization_logo (organization_id, variant, image, content_type, width, height, updated_at, updated_by_user_id)
            VALUES (@organizationId, @variant, @image, @contentType, @width, @height, clock_timestamp(), @userId)
            ON CONFLICT (organization_id, variant) DO UPDATE
               SET image = EXCLUDED.image,
                   content_type = EXCLUDED.content_type,
                   width = EXCLUDED.width,
                   height = EXCLUDED.height,
                   updated_at = EXCLUDED.updated_at,
                   updated_by_user_id = EXCLUDED.updated_by_user_id
            RETURNING updated_at
            """;

        // Npgsql reads a lone timestamptz as a UTC DateTime, which Dapper won't convert to DateTimeOffset itself.
        DateTime updatedAt = await QuerySingleAsync<DateTime>(organizationId, sql, new { organizationId, variant = variant.ToString(), userId, image, contentType, width, height });

        return new DateTimeOffset(DateTime.SpecifyKind(updatedAt, DateTimeKind.Utc));
    }

    /// <inheritdoc />
    public Task<int> DeleteLogoAsync(Guid organizationId, LogoVariant variant)
    {
        const string sql = """
            DELETE FROM organization_logo
            WHERE organization_id = @organizationId
              AND variant = @variant
            """;

        return ExecuteAsync(organizationId, sql, new { organizationId, variant = variant.ToString() });
    }
}
