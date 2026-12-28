using Kododo.CultureWay.Core.Model;
using Kododo.CultureWay.Core.Store;
using Npgsql;

namespace Kododo.CultureWay.PostgreSQL;

internal sealed class Store(string connectionString) : IStore
{
    private const string Schema = "cultureway";
    private const string Table = "translations";
    private const string CulturesTable = "cultures";
    private const string RemovedCulturesTable = "removed_cultures";
    private const string SettingsTable = "settings";
    private const string DefaultCultureSettingKey = "default_culture";

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);
        await EnsureSchemaAsync(conn, cancellationToken);
        await EnsureTableAsync(conn, cancellationToken);
        await EnsureCulturesTableAsync(conn, cancellationToken);
        await EnsureRemovedCulturesTableAsync(conn, cancellationToken);
        await EnsureSettingsTableAsync(conn, cancellationToken);
    }

    public async Task<IReadOnlyList<Translation>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);

        await using var cmd = new NpgsqlCommand(
            $"SELECT key, culture, value FROM {Schema}.{Table}", conn);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

        var results = new List<Translation>();

        while (await reader.ReadAsync(cancellationToken))
            results.Add(new Translation(reader.GetString(0), reader.GetString(1), reader.GetString(2)));

        return results;
    }

    public Task SetAsync(IReadOnlyCollection<Translation> translations, CancellationToken cancellationToken = default)
        => SaveAsync(translations, [], cancellationToken);

    public async Task DeleteAsync(IReadOnlyCollection<(string Key, string Culture)> keys, CancellationToken cancellationToken = default)
    {
        if (keys.Count == 0)
            return;

        await using var conn = await OpenAsync(cancellationToken);
        await DeleteAsync(conn, null, keys, cancellationToken);
    }

    public async Task SaveAsync(
        IReadOnlyCollection<Translation> translations,
        IReadOnlyCollection<(string Key, string Culture)> keysToDelete,
        CancellationToken cancellationToken = default)
    {
        if (translations.Count == 0 && keysToDelete.Count == 0)
            return;

        await using var conn = await OpenAsync(cancellationToken);
        await using var tx = await conn.BeginTransactionAsync(cancellationToken);
        if (keysToDelete.Count > 0)
            await DeleteAsync(conn, tx, keysToDelete, cancellationToken);
        if (translations.Count > 0)
            await UpsertAsync(conn, tx, translations, cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    private static async Task UpsertAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, IReadOnlyCollection<Translation> translations, CancellationToken ct)
    {
        // Last write wins per (key, culture). Duplicates would fail with Postgres'
        // "ON CONFLICT DO UPDATE command cannot affect row a second time".
        var deduplicated = translations
            .GroupBy(t => (t.Key, Culture: t.Culture.ToLowerInvariant()))
            .Select(g => g.Last())
            .ToArray();

        // Culture codes are case-insensitive, but the primary key is not: a row saved earlier as "pl-pl" is replaced
        // by "pl-PL" instead of living next to it.
        var sql = $"""
                   DELETE FROM {Schema}.{Table} t
                   USING UNNEST(@keys::text[], @cultures::text[]) AS d(key, culture)
                   WHERE t.key = d.key AND lower(t.culture) = lower(d.culture) AND t.culture <> d.culture;

                   INSERT INTO {Schema}.{Table} (key, culture, value)
                   SELECT * FROM UNNEST(@keys::text[], @cultures::text[], @values::text[])
                   ON CONFLICT (key, culture) DO UPDATE
                       SET value = EXCLUDED.value;
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("keys",     deduplicated.Select(t => t.Key).ToArray());
        cmd.Parameters.AddWithValue("cultures", deduplicated.Select(t => t.Culture).ToArray());
        cmd.Parameters.AddWithValue("values",   deduplicated.Select(t => t.Value).ToArray());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task DeleteAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, IReadOnlyCollection<(string Key, string Culture)> keys, CancellationToken ct)
    {
        var sql = $"""
                   DELETE FROM {Schema}.{Table} t
                   USING UNNEST(@keys::text[], @cultures::text[]) AS d(key, culture)
                   WHERE t.key = d.key AND lower(t.culture) = lower(d.culture)
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("keys",     keys.Select(k => k.Key).ToArray());
        cmd.Parameters.AddWithValue("cultures", keys.Select(k => k.Culture).ToArray());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetSupportedCulturesAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);

        await using var cmd = new NpgsqlCommand(
            $"SELECT code FROM {Schema}.{CulturesTable}", conn);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

        var results = new List<string>();

        while (await reader.ReadAsync(cancellationToken))
            results.Add(reader.GetString(0));

        return results;
    }

    public async Task AddSupportedCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);

        var sql = $"""
                   INSERT INTO {Schema}.{CulturesTable} (code)
                   VALUES (@code)
                   ON CONFLICT (code) DO NOTHING;

                   DELETE FROM {Schema}.{RemovedCulturesTable} WHERE lower(code) = lower(@code);
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("code", culture);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);
        await using var tx = await conn.BeginTransactionAsync(cancellationToken);
        await using var cmd = new NpgsqlCommand(
            $"DELETE FROM {Schema}.{Table} WHERE lower(culture) = lower(@code)", conn, tx);
        cmd.Parameters.AddWithValue("code", culture);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
        await RemoveSupportedCultureAsync(conn, tx, culture, cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task RemoveSupportedCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);
        await RemoveSupportedCultureAsync(conn, null, culture, cancellationToken);
    }

    private static async Task RemoveSupportedCultureAsync(
        NpgsqlConnection conn, NpgsqlTransaction? tx, string culture, CancellationToken cancellationToken)
    {

        var sql = $"""
                   DELETE FROM {Schema}.{CulturesTable} WHERE lower(code) = lower(@code);

                   INSERT INTO {Schema}.{RemovedCulturesTable} (code)
                   VALUES (@code)
                   ON CONFLICT (code) DO NOTHING;
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("code", culture);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetRemovedCulturesAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);

        await using var cmd = new NpgsqlCommand(
            $"SELECT code FROM {Schema}.{RemovedCulturesTable}", conn);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

        var results = new List<string>();

        while (await reader.ReadAsync(cancellationToken))
            results.Add(reader.GetString(0));

        return results;
    }

    public async Task<string?> GetDefaultCultureAsync(CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);

        await using var cmd = new NpgsqlCommand(
            $"SELECT value FROM {Schema}.{SettingsTable} WHERE key = @key", conn);
        cmd.Parameters.AddWithValue("key", DefaultCultureSettingKey);

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        return result as string;
    }

    public async Task SetDefaultCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        await using var conn = await OpenAsync(cancellationToken);

        var sql = $"""
                   INSERT INTO {Schema}.{SettingsTable} (key, value)
                   VALUES (@key, @value)
                   ON CONFLICT (key) DO UPDATE
                       SET value = EXCLUDED.value;
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("key", DefaultCultureSettingKey);
        cmd.Parameters.AddWithValue("value", culture);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task EnsureSchemaAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand($"CREATE SCHEMA IF NOT EXISTS \"{Schema}\"", conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task EnsureTableAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var sql = $"""
                   CREATE TABLE IF NOT EXISTS {Schema}.{Table} (
                       key        TEXT NOT NULL,
                       culture    TEXT NOT NULL,
                       value      TEXT NOT NULL,
                       CONSTRAINT pk_{Table} PRIMARY KEY (key, culture)
                   );
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task EnsureCulturesTableAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var sql = $"""
                   CREATE TABLE IF NOT EXISTS {Schema}.{CulturesTable} (
                       code TEXT NOT NULL,
                       CONSTRAINT pk_{CulturesTable} PRIMARY KEY (code)
                   );
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // Cultures deleted in the editor, so a culture from the startup configuration stays deleted after a restart.
    private static async Task EnsureRemovedCulturesTableAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var sql = $"""
                   CREATE TABLE IF NOT EXISTS {Schema}.{RemovedCulturesTable} (
                       code TEXT NOT NULL,
                       CONSTRAINT pk_{RemovedCulturesTable} PRIMARY KEY (code)
                   );
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task EnsureSettingsTableAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var sql = $"""
                   CREATE TABLE IF NOT EXISTS {Schema}.{SettingsTable} (
                       key   TEXT NOT NULL,
                       value TEXT NOT NULL,
                       CONSTRAINT pk_{SettingsTable} PRIMARY KEY (key)
                   );
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken ct)
    {
        var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }
}
