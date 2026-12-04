using System.Text.Json;
using System.Text.Json.Serialization;

namespace Novolis.Workspaces.Ledger;

/// <summary>Shared JSON options for ledger documents.</summary>
public static class WorkLedgerJson
{
    /// <summary>Camel-case, indented, case-insensitive property names.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
