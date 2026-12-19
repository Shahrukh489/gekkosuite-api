using Dapper;
using Npgsql;

namespace GekkoSuite.Api.Repositories;

/// <summary>
/// Base for all repositories. Most calls open one transaction that first stamps the tenant onto the DB
/// session so Row-Level Security scopes the query, then runs the raw SQL.
///  Two levels (see auth.md):
///   - org actions   → set app.current_org (prevent different orgs from leaking data)
///   - store actions → set app.current_org AND app.current_store (prevent different stores in same org from leaking data)
/// The pre-tenant lookups (e.g. login, where the tenant isn't known yet) instead use
/// QuerySingleOrDefaultUnscopedAsync — see its own doc comment for when that's safe to use.
/// </summary>
public abstract class BaseRepository
{
    private readonly NpgsqlDataSource _dataSource;

    protected BaseRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    /// <summary>
    /// Runs a SELECT and returns every matching row, org-scoped by RLS.
    /// </summary>
    protected Task<IEnumerable<T>> QueryAsync<T>(Guid organizationId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, null, c => c.QueryAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT expected to return exactly one row, org-scoped by RLS. 
    /// </summary>
    protected Task<T> QuerySingleAsync<T>(Guid organizationId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, null, c => c.QuerySingleAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT expected to return one row or none, org-scoped by RLS.
    /// </summary>
    protected Task<T?> QuerySingleOrDefaultAsync<T>(Guid organizationId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, null, c => c.QuerySingleOrDefaultAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs an INSERT/UPDATE/DELETE, org-scoped by RLS.
    /// </summary>
    protected Task<int> ExecuteAsync(Guid organizationId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, null, c => c.ExecuteAsync(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT and returns every matching row, scoped by RLS to one org and one store.
    /// </summary>
    protected Task<IEnumerable<T>> QueryAsync<T>(Guid organizationId, Guid storeId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, storeId, c => c.QueryAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT expected to return exactly one row, scoped by RLS to one org and one store. 
    /// </summary>
    protected Task<T> QuerySingleAsync<T>(Guid organizationId, Guid storeId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, storeId, c => c.QuerySingleAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT expected to return one row or none, scoped by RLS to one org and one store. 
    /// </summary>
    protected Task<T?> QuerySingleOrDefaultAsync<T>(Guid organizationId, Guid storeId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, storeId, c => c.QuerySingleOrDefaultAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs an INSERT/UPDATE/DELETE, scoped by RLS to one org and one store.
    /// </summary>
    protected Task<int> ExecuteAsync(Guid organizationId, Guid storeId, string sql, object? parameters = null)
    {
        return RunAsync(organizationId, storeId, c => c.ExecuteAsync(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT expected to return one row or none, before the tenant is known (login, set-password
    /// token, public logo). RLS then allows reads only, and only on the tables 1_0_20.sql opens to
    /// app.unscoped — never use it for anything a tenant-scoped call can do.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="sql">The SELECT to run.</param>
    /// <param name="parameters">The query parameters.</param>
    /// <returns>The row, or default when there is none.</returns>
    protected Task<T?> QuerySingleOrDefaultUnscopedAsync<T>(string sql, object? parameters = null)
    {
        return RunUnscopedAsync(c => c.QuerySingleOrDefaultAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT and returns every matching row, before the tenant is known (e.g. a dealer email that
    /// has logins at several orgs) or on global, tenant-less catalog tables. Read-only, as above.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="sql">The SELECT to run.</param>
    /// <param name="parameters">The query parameters.</param>
    /// <returns>Every matching row.</returns>
    protected Task<IEnumerable<T>> QueryUnscopedAsync<T>(string sql, object? parameters = null)
    {
        return RunUnscopedAsync(c => c.QueryAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT returning one row or none on a platform table (platform_admin, platform_audit_log: no
    /// tenant, no RLS). No tenant is stamped, so any tenant table it touched would show no rows — fails closed.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="sql">The SELECT to run.</param>
    /// <param name="parameters">The query parameters.</param>
    /// <returns>The row, or default when there is none.</returns>
    protected Task<T?> QuerySingleOrDefaultPlatformAsync<T>(string sql, object? parameters = null)
    {
        return RunPlatformAsync(c => c.QuerySingleOrDefaultAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs a SELECT returning every matching row on a platform table (see QuerySingleOrDefaultPlatformAsync).
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="sql">The SELECT to run.</param>
    /// <param name="parameters">The query parameters.</param>
    /// <returns>Every matching row.</returns>
    protected Task<IEnumerable<T>> QueryPlatformAsync<T>(string sql, object? parameters = null)
    {
        return RunPlatformAsync(c => c.QueryAsync<T>(sql, parameters));
    }

    /// <summary>
    /// Runs an INSERT/UPDATE on a platform table (see QuerySingleOrDefaultPlatformAsync). A write to a tenant
    /// table here is rejected by its RLS WITH CHECK, since no tenant is set.
    /// </summary>
    /// <param name="sql">The statement to run.</param>
    /// <param name="parameters">The query parameters.</param>
    /// <returns>The number of rows affected.</returns>
    protected Task<int> ExecutePlatformAsync(string sql, object? parameters = null)
    {
        return RunPlatformAsync(c => c.ExecuteAsync(sql, parameters));
    }

    /// <summary>
    /// Runs several statements in one org-scoped transaction, for writes that must land together but
    /// can't be one SQL statement (e.g. moving a partial unique flag from one row to another).
    /// </summary>
    /// <param name="organizationId">The tenant stamped onto the session for RLS.</param>
    /// <param name="work">The statements to run on the open connection; the transaction commits when it returns.</param>
    /// <returns>Whatever <paramref name="work"/> returns.</returns>
    protected Task<TResult> RunInTransactionAsync<TResult>(Guid organizationId, Func<NpgsqlConnection, Task<TResult>> work)
    {
        return RunAsync(organizationId, null, work);
    }

    /// <summary>
    /// The single place that opens a connection + transaction, stamps the tenant onto the DB session for RLS
    /// </summary>
    private async Task<TResult> RunAsync<TResult>(Guid organizationId, Guid? storeId, Func<NpgsqlConnection, Task<TResult>> query)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        // for RLS set the organization_id, any rows not in this organization are invisible to query
        await connection.ExecuteAsync("SELECT set_config('app.current_org', @org, true)", new { org = organizationId.ToString() });

        // for RLS set the store_id, any rows not in this store are invisible to query
        if (storeId is not null)
        {
            await connection.ExecuteAsync("SELECT set_config('app.current_store', @store, true)", new { store = storeId.Value.ToString() });
        }

        var result = await query(connection);

        await transaction.CommitAsync();
        return result;
    }

    /// <summary>
    /// Opens a connection + transaction with no tenant and no unscoped flag, for the platform tables.
    /// </summary>
    /// <typeparam name="TResult">What the query returns.</typeparam>
    /// <param name="query">The query to run on the open connection.</param>
    /// <returns>Whatever <paramref name="query"/> returns.</returns>
    private async Task<TResult> RunPlatformAsync<TResult>(Func<NpgsqlConnection, Task<TResult>> query)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var result = await query(connection);

        await transaction.CommitAsync();
        return result;
    }

    /// <summary>
    /// Opens a connection + read-only transaction with app.unscoped set, for the pre-tenant lookups.
    /// </summary>
    /// <typeparam name="TResult">What the query returns.</typeparam>
    /// <param name="query">The query to run on the open connection.</param>
    /// <returns>Whatever <paramref name="query"/> returns.</returns>
    private async Task<TResult> RunUnscopedAsync<TResult>(Func<NpgsqlConnection, Task<TResult>> query)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        // read-only so the unscoped RLS policies can never be paired with a write; SET LOCAL so it ends with the transaction
        await connection.ExecuteAsync("SET TRANSACTION READ ONLY");
        await connection.ExecuteAsync("SELECT set_config('app.unscoped', 'on', true)");

        var result = await query(connection);

        await transaction.CommitAsync();
        return result;
    }
}
