using System.Globalization;
using NewWorld.Api.Models;
namespace NewWorld.Api.Inspections;
public sealed record InspectionListQuery(string? Vin, InspectionState? State, DateTimeOffset? From, DateTimeOffset? To,
    bool OldestFirst, int Page, int PageSize)
{
    public static (InspectionListQuery? Query, Dictionary<string, string[]> Errors) Parse(IQueryCollection values)
    {
        var errors = new Dictionary<string, string[]>();
        var allowed = new HashSet<string>(["vin", "state", "from", "to", "sort", "page", "pageSize"], StringComparer.OrdinalIgnoreCase);
        foreach (var key in values.Keys)
        {
            if (!allowed.Contains(key)) errors["query"] = ["Usá solo los filtros y opciones documentados."];
            if (values[key].Count != 1) errors[key] = ["Enviá un único valor para este campo."];
        }
        string Read(string field) => values[field].ToString().Trim(' ', '\t', '\r', '\n');
        var rawVin = Read("vin");
        var vin = rawVin.ToUpperInvariant();
        if (rawVin.Any(c => c > 127) || vin.Length > 17 || vin.Any(c => !"0123456789ABCDEFGHJKLMNPRSTUVWXYZ".Contains(c)))
            errors["vin"] = ["Buscá de 1 a 17 caracteres VIN permitidos (sin I, O ni Q), o dejalo vacío."];
        InspectionState? state = null;
        var rawState = Read("state");
        if (rawState.Length > 0)
        {
            var found = Enum.GetValues<InspectionState>().Where(x => x.ToString().Equals(rawState, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (found.Length == 1) state = found[0]; else errors["state"] = ["Elegí Pending, Approved o Rejected, o dejalo vacío."];
        }
        DateTimeOffset? Date(string field, bool end)
        {
            var raw = Read(field); if (raw.Length == 0) return null;
            if (!DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
            { errors[field] = ["Usá una fecha válida con formato yyyy-MM-dd (UTC)."]; return null; }
            return new DateTimeOffset(value.ToDateTime(end ? TimeOnly.MaxValue : TimeOnly.MinValue, DateTimeKind.Utc));
        }
        var from = Date("from", false); var to = Date("to", true);
        if (from > to) errors["to"] = ["Hasta debe ser igual o posterior a Desde."];
        var sort = Read("sort").ToLowerInvariant();
        if (sort.Length == 0) sort = "newest";
        if (sort is not ("newest" or "oldest")) errors["sort"] = ["Elegí newest u oldest."];
        int Number(string field, int fallback, int maximum)
        {
            if (!values.ContainsKey(field)) return fallback;
            if (!int.TryParse(Read(field), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed < 1 || parsed > maximum)
            { errors[field] = [$"Usá un entero entre 1 y {maximum}."]; return fallback; }
            return parsed;
        }
        var page = Number("page", 1, 100000); var size = Number("pageSize", 20, 50);
        return (errors.Count == 0 ? new(vin.Length == 0 ? null : vin, state, from, to, sort == "oldest", page, size) : null, errors);
    }
}
