using System.Data;
using System.Text.Json;
using System.Text.Json.Serialization;

using Dapper;
using NpgsqlTypes;

namespace GekkoSuite.Api.Repositories;

/// <summary>Dapper type handler that maps a Postgres json/jsonb column to T by (de)serializing JSON.</summary>
public class JsonTypeHandler<T> : SqlMapper.TypeHandler<T>
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        // json_build_object keys are camelCase (e.g. permissionId); entity properties are PascalCase
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Deserializes the JSON text from the DB column into T.</summary>
    public override T? Parse(object value)
    {
        return JsonSerializer.Deserialize<T>((string)value, Options);
    }

    /// <summary>Serializes T back to JSON text for a write parameter. Every write target for this
    /// handler is a jsonb column, so the parameter is typed explicitly — otherwise Npgsql sends it as a
    /// plain text parameter, which Postgres refuses to implicitly cast into a jsonb column.</summary>
    public override void SetValue(IDbDataParameter parameter, T? value)
    {
        if (parameter is Npgsql.NpgsqlParameter npgsqlParameter)
        {
            npgsqlParameter.NpgsqlDbType = NpgsqlDbType.Jsonb;
        }

        parameter.Value = JsonSerializer.Serialize(value, Options);
    }
}
